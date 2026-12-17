// Windows presentation layer. The bundled Rust engine owns all file reading and search.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Forms = System.Windows.Forms;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

public sealed class FirstSearch : IDisposable
{
    public sealed class Source { public string path, status; }
    public sealed class Review { public Source[] source_review; public bool inventory_complete, sync_blocked; public int updated_sources, unchanged_sources, removed_sources, deferred_sources; }
    public sealed class Hit { public string chunk_id, revision, path, text, anchor; public int? page; }
    public sealed class Matches { public Hit[] evidence; }
    public sealed class Citation { public Hit evidence; }
    readonly Window window;
    readonly string root, engine;
    string session, folder;
    bool busy, closing;
    Button selected;
    readonly LibraryStore store;
    readonly System.Windows.Threading.DispatcherTimer timer = new System.Windows.Threading.DispatcherTimer();
    LibraryStore.Entry current, pending;
    FileStream lease;
    FileSystemWatcher watcher;
    DateTime nextScan;
    volatile bool dirty, watcherFault;
    bool committed, wasPartial;
    T Get<T>(string id) where T : FrameworkElement => (T)window.FindName(id);
    TextBlock Label(string id) => Get<TextBlock>(id);
    TextBox Box(string id) => Get<TextBox>(id);
    Button ActionButton(string id) => Get<Button>(id);
    StackPanel Hits => Get<StackPanel>("Hits");
    void Show(string id, bool on) => Get<FrameworkElement>(id).Visibility = on ? Visibility.Visible : Visibility.Collapsed;

    [STAThread]
    public static void Main()
    {
        var app = new Application();
        var home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (String.IsNullOrEmpty(home)) { MessageBox.Show("AnyRAG needs a local Windows user folder."); return; }
        app.Run(Create(Path.Combine(home, "AnyRAG")));
    }

    // Also used by the packaged-window test with an isolated directory.
    public static Window Create(string home) => new FirstSearch(home).window;

    FirstSearch(string home)
    {
        root = Path.GetFullPath(home);
        store = new LibraryStore(root);
        timer.Interval = TimeSpan.FromMilliseconds(500);
        timer.Tick += Tick;
        var assembly = typeof(FirstSearch).Assembly;
        engine = Path.Combine(Path.GetDirectoryName(assembly.Location), "rust-rag.exe");
        using (var stream = assembly.GetManifestResourceStream("FirstSearch.xaml"))
            window = (Window)XamlReader.Load(stream);
        window.DataContext = this;
        window.ContentRendered += (s,e) => Box("Folder").Focus();
        window.Width = Math.Min(window.Width, SystemParameters.WorkArea.Width);
        window.Height = Math.Min(window.Height, SystemParameters.WorkArea.Height);
        window.Closing += (s, e) => {
            if (busy) {
                closing = true;
                e.Cancel = true;
                Label("Message").Text = "Finishing the current step…";
            }
        };
        window.Closed += (s, e) => Dispose();
        ActionButton("Browse").Click += (s, e) => {
            using (var picker = new Forms.FolderBrowserDialog {
                Description = "Choose a folder of text or Markdown files", ShowNewFolderButton = false
            }) {
                if (picker.ShowDialog() == Forms.DialogResult.OK) {
                    Box("Folder").Text = picker.SelectedPath;
                    ActionButton("Start").Focus();
                }
            }
        };
        ActionButton("Sample").Click += (s,e) => Start(true);
        ActionButton("Start").Click += (s,e) => Start(false);
        Box("Folder").KeyDown += (s,e) => { if (e.Key == Key.Enter) Start(false); };
        Box("Question").KeyDown += (s,e) => { if (e.Key == Key.Enter) Search(); };
        ActionButton("Search").Click += (s,e) => Search();
        ActionButton("Change").Click += (s,e) => { Home(); Box("Folder").Focus(); };
        ActionButton("Refresh").Click += (s,e) => Refresh(false);
        ActionButton("ClearRecent").Click += (s,e) => {
            if (current == null) return;
            try {
                current.Recent = new string[0];
                current.Save();
                Box("Question").Clear();
                ClearMatches();
                RecentSearches();
            } catch (Exception) { Label("ErrorText").Text = "Couldn’t clear search history. Check write access."; }
        };
        ActionButton("ConfirmForget").Click += (s,e) => {
            try { store.Forget(pending); Home(); }
            catch (Exception) { Label("ErrorText").Text = "Couldn’t forget this folder. Close other AnyRAG windows and try again."; }
        };
        ActionButton("CancelForget").Click += (s,e) => Show("ForgetBox", false);
        Home();
        ActionButton("Back").Click += (s,e) => {
            Show("Detail", false);
            Show("Hits", true);
            selected.Focus();
            selected.BringIntoView();
        };
    }

    void ClearMatches()
    {
        selected = null;
        Hits.Children.Clear();
        Box("Passage").Clear();
        Label("Origin").Text = "";
        Show("Detail", false);
        Show("Hits", true);
    }

    // Escape Windows argv syntax, including a trailing slash and quoted search phrases.
    static string Quote(string arg) => "\"" + Regex.Replace(arg, @"(\\*)(""|$)",
        m => new string('\\', 2 * m.Groups[1].Length) + (m.Groups[2].Length > 0 ? "\\\"" : "")) + "\"";

    async Task<T> Run<T>(params string[] args) where T : class
    {
        var all = new[] { "--state-dir", Path.Combine(session, "index") }.Concat(args);
        var info = new ProcessStartInfo(engine, String.Join(" ", all.Select(Quote))) {
            WorkingDirectory = session, CreateNoWindow = true, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8
        };
        using (var process = Process.Start(info)) {
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEndAsync();
            await Task.WhenAll(output, errors, Task.Run(() => process.WaitForExit())).ConfigureAwait(false);
            if (process.ExitCode != 0) throw new IOException("Search command failed.");
            if (typeof(T) == typeof(object)) return null;
            using (var data = new MemoryStream(Encoding.UTF8.GetBytes(output.Result)))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(data);
        }
    }

    async void Work(string progress, string recovery, Func<Task> step, bool automatic = false)
    {
        if (busy) return;
        var previous = Keyboard.FocusedElement;
        busy = true;
        Get<StackPanel>("Panel").IsEnabled = false;
        Label("ErrorText").Text = "";
        Label("Message").Text = progress;
        try {
            await step();
            if (Label("Message").Text == progress) Label("Message").Text = "";
        } catch (Exception) {
            Label("Message").Text = "";
            if (Get<StackPanel>("Welcome").Visibility == Visibility.Visible) Dispose();
            else if (Label("Sync").Text == "Checking folder…")
                Label("Sync").Text = "Refresh failed. Results may be out of date.";
            Label("ErrorText").Text = File.Exists(engine) ? recovery :
                "Extract the whole ZIP first. AnyRAG needs rust-rag.exe in this same folder.";
        } finally {
            busy = false;
            Get<StackPanel>("Panel").IsEnabled = true;
            if (closing) window.Close();
            else if (automatic) previous?.Focus();
            else if (Label("ErrorText").Text.Length + Label("Message").Text.Length > 0) {
                Box(Get<StackPanel>("Library").Visibility == Visibility.Visible ? "Question" : "Folder").Focus();
                Label("ErrorText").BringIntoView();
            }
            else if (Get<Border>("Detail").Visibility == Visibility.Visible) {
                Box("Passage").Focus();
                Box("Passage").BringIntoView();
            } else if (Hits.Children.Count > 0) {
                Hits.Children[0].Focus();
                ((Button)Hits.Children[0]).BringIntoView();
            } else if (Get<StackPanel>("Library").Visibility == Visibility.Visible)
                Box("Question").Focus();
        }
    }

    void Home()
    {
        Dispose();
        ClearMatches();
        Box("Question").Clear();
        Box("Folder").Clear();
        Get<CheckBox>("Keep").IsChecked = false;
        Label("Skipped").Text = Label("Message").Text = Label("Summary").Text = Label("ErrorText").Text = "";
        Label("Privacy").Text = "Temporary by default. Your original files stay where they are.";
        Label("Title").Text = Label("Sync").Text = "";
        pending = null;
        Get<WrapPanel>("Recent").Children.Clear();
        Show("Library", false);
        Show("Welcome", true);
        Show("ForgetBox", false);
        var saved = Get<StackPanel>("Saved");
        saved.Children.Clear();
        var items = store.List();
        Show("Shelf", items.Length != 0);
        Label("Heading").Text = items.Length == 0 ? "Find it in your files." : "Your folders.";
        if (store.Damaged) Label("ErrorText").Text = "Some saved folders couldn’t be loaded. Check your local library.";
        foreach (var item in items) {
            var row = new DockPanel { Margin = new Thickness(0,4,0,5) };
            var forget = new Button { Content = "Forget…", Padding = new Thickness(12,9,12,9),
                Margin = new Thickness(10,0,0,0), Background = Brushes.Transparent };
            DockPanel.SetDock(forget, Dock.Right);
            forget.Click += (s,e) => {
                pending = item;
                Label("ForgetText").Text = "Forget “" + item.Folder +
                    "”? This deletes the local index and recent searches. Your files stay in place.";
                Show("ForgetBox", true);
                ActionButton("CancelForget").Focus();
                ActionButton("CancelForget").BringIntoView();
            };
            row.Children.Add(forget);
            var card = new StackPanel();
            card.Children.Add(new TextBlock { Text = Path.GetFileName(item.Folder) + "    →", Foreground = Brushes.Wheat });
            card.Children.Add(new TextBlock { Text = item.Folder, FontWeight = FontWeights.Normal,
                FontSize = 14, Margin = new Thickness(0,3,0,3) });
            card.Children.Add(new TextBlock { Text = item.Count + (item.Count == 1 ? " file" : " files") +
                "   ·   Last checked " + item.Checked.ToLocalTime().ToString("g"), FontSize = 13 });
            var open = new Button { Content = card, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            System.Windows.Automation.AutomationProperties.SetName(open, "Open " + item.Folder);
            open.Click += (s,e) => Start(false, item);
            row.Children.Add(open);
            saved.Children.Add(row);
        }
        Get<ScrollViewer>("Scroll").ScrollToTop();
    }

    void RecentSearches()
    {
        var panel = Get<WrapPanel>("Recent");
        panel.Children.Clear();
        Show("History", current != null && current.Recent.Length > 0);
        if (current == null) return;
        foreach (string words in current.Recent) {
            var chip = new Button { Content = new TextBlock { Text = words, TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap }, ToolTip = words, MaxWidth = 220,
                FontSize = 14, Padding = new Thickness(10,6,10,6), Margin = new Thickness(0,6,6,0) };
            chip.Click += (s,e) => { Box("Question").Text = words; Search(); };
            panel.Children.Add(chip);
        }
    }

    static bool LocalFolder(string path)
    {
        if (!Regex.IsMatch(path, @"^[A-Za-z]:[\\/]") ||
            new DriveInfo(path.Substring(0, 1)).DriveType == DriveType.Network ||
            Directory.GetParent(path) == null || !Directory.Exists(path)) return false;
        for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) return false;
        return true;
    }

    void Start(bool sample, LibraryStore.Entry saved = null)
    {
        Work("Reading your files…", "Couldn’t read this folder. Check that it’s local and isn’t open in another AnyRAG window.", async () => {
            Dispose();
            string path = saved?.Folder ?? Box("Folder").Text.Trim().Trim('"');
            if (!sample) {
                if (!LocalFolder(path)) {
                    Label("Message").Text = saved == null ? "Choose a local folder, such as a folder inside Documents." :
                        "Folder unavailable. Reconnect the drive or restore the folder, then try again.";
                    return;
                }
                path = Path.GetFullPath(path).TrimEnd('\\');
                if ((root + "\\").StartsWith(path + "\\", StringComparison.OrdinalIgnoreCase) ||
                    (path + "\\").StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) {
                    Label("Message").Text = "Choose a folder separate from AnyRAG’s own storage.";
                    return;
                }
            }
            bool keep = !sample && (saved != null || Get<CheckBox>("Keep").IsChecked == true);
            if (keep) {
                saved = saved ?? store.List().FirstOrDefault(i => String.Equals(i.Folder, path, StringComparison.OrdinalIgnoreCase));
                var entry = saved ?? store.Create(path);
                lease = store.Acquire(entry);
                current = entry;
                committed = saved != null;
                session = entry.DirectoryPath;
                if (saved != null) {
                    current = store.List().Single(i => i.DirectoryPath == session && i.Folder == path);
                }
            } else {
                session = Path.Combine(root, "Sessions", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(session);
            }
            folder = sample ? Path.Combine(session, "Sample notes") : path;
            if (sample) {
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "venue.md"), "The venue will refund the deposit if we cancel by May 12.");
                File.WriteAllText(Path.Combine(folder, "catering.txt"), "The caterer needs a final head count by May 20.");
            }
            await Run<object>("init", "--upgrade");
            if (keep) Watch();
            int count = await Scan();
            if (count == 0 && saved == null) {
                Label("Message").Text = "No readable files here. Try text, Markdown, a PDF with selectable text, .docx or .xlsx.";
                Dispose();
                return;
            }
            if (keep) {
                current.Save();
                committed = true;
                timer.Start();
            }
            Label("Title").Text = Path.GetFileName(folder);
            Label("Privacy").Text = keep ? "Saved on this PC. Updates run while this folder is open." :
                "Temporary search. Closing this folder clears the local search copy.";
            Get<Expander>("Review").IsExpanded = false;
            Label("Tip").Text = sample ? "Which deadline matters? Search for the words below." :
                "Type a few words you remember from a file.";
            Box("Question").Text = sample ? "refund deposit" : "";
            Show("Refresh", !sample);
            Show("Welcome", false);
            Show("Library", true);
            RecentSearches();
            Get<ScrollViewer>("Scroll").ScrollToTop();
        });
    }

    void Watch()
    {
        watcher?.Dispose();
        watcher = null;
        try {
            watcher = new FileSystemWatcher(folder) {
                IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size |
                    NotifyFilters.FileName | NotifyFilters.DirectoryName
            };
            watcher.Changed += Changed;
            watcher.Created += Changed;
            watcher.Deleted += Changed;
            watcher.Renamed += Changed;
            watcher.Error += (s,e) => { watcherFault = true; dirty = true; };
            watcher.EnableRaisingEvents = true;
            watcherFault = false;
        } catch (Exception) { watcherFault = true; }
    }

    void Changed(object sender, FileSystemEventArgs args) { dirty = true; }

    void Tick(object sender, EventArgs args)
    {
        if (busy || current == null) return;
        if (dirty) {
            dirty = false;
            nextScan = DateTime.UtcNow.AddSeconds(1);
        } else if (DateTime.UtcNow >= nextScan) Refresh(true);
    }

    async Task<int> Scan()
    {
        var review = await Run<Review>("ingest", folder, "--review", "--sync", "--pdf", "--docx", "--xlsx", "--json");
        var skipped = review.source_review.Where(x => x.status != "indexed" && x.status != "unchanged"
            && x.status != "removed").ToArray();
        int count = review.updated_sources + review.unchanged_sources;
        bool partial = !review.inventory_complete || review.sync_blocked || review.deferred_sources > 0 ||
            skipped.Any(x => x.status == "failed");
        Label("Summary").Text = count + (count == 1 ? " file ready" : " files ready") +
            "   ·   " + skipped.Length + " skipped" +
            (partial ? "   ·   Incomplete scan. Earlier copies of unreadable files may still appear." : "");
        Label("Skipped").Text = String.Join("\n", skipped.Take(20).Select(x => x.path + "  ·  " +
            (x.status == "failed" ? "Couldn’t read this file" : x.status))) +
            (skipped.Length > 20 ? "\nShowing the first 20." : "") +
            "\nScanned images, password-protected files and older Office formats may need conversion.";
        Show("Review", skipped.Length > 0);
        if (review.updated_sources + review.removed_sources > 0 || partial && !wasPartial) {
            ClearMatches();
            if (Box("Question").Text.Length > 0) Label("Tip").Text = "Your folder changed. Search again for the latest matches.";
        }
        wasPartial = partial;
        var now = DateTime.UtcNow;
        Label("Sync").Text = (current == null ? "Temporary" : watcherFault ? "Checking every two minutes" : "Auto-update on") +
            "   ·   Checked " + now.ToLocalTime().ToString("T");
        if (current != null) { current.Count = count; current.Checked = now; }
        nextScan = now.AddMinutes(2);
        return count;
    }

    void Refresh(bool automatic)
    {
        nextScan = DateTime.UtcNow.AddMinutes(2);
        Work("Checking for changes…", "Update failed. Your saved copy may be out of date. Try Refresh.", async () => {
            if (!LocalFolder(folder)) {
                Label("Sync").Text = "Folder unavailable. Showing the last saved copy.";
                watcherFault = true;
                return;
            }
            Label("Sync").Text = "Checking folder…";
            if (current != null && watcherFault) Watch();
            await Scan();
            current?.Save();
        }, automatic);
    }

    static string Location(Hit hit)
    {
        if (hit.page.HasValue) return "Page " + hit.page;
        if (hit.anchor == null) return "";
        if (hit.anchor.StartsWith("sheet:")) return hit.anchor.Substring(6);
        if (hit.anchor.StartsWith("p:")) return "Paragraph " + hit.anchor.Substring(2);
        return hit.anchor.Replace("table:", "Table ").Replace(":row:", " · Row ")
            .Replace(":cell:", " · Cell ").Replace(":p:", " · Paragraph ");
    }

    void Search()
    {
        Work("Looking for matching passages…", "Try a few shorter words, or choose the folder again.", async () => {
            string words = Box("Question").Text.Trim();
            ClearMatches();
            if (words.Length == 0) { Label("Message").Text = "Enter a word or two to search."; return; }
            var matches = await Run<Matches>("query", "--json", "--", words);
            if (current != null) {
                current.Remember(words);
                RecentSearches();
            }
            if (matches.evidence.Length == 0) {
                Label("Message").Text = "No matches. Try a name or a single word from the file.";
                return;
            }
            foreach (var hit in matches.evidence) {
                var card = new StackPanel();
                card.Children.Add(new TextBlock { Text = Path.GetFileName(hit.path) + (Location(hit) == "" ? "" : "   ·   " + Location(hit)) + "   ↗", Foreground = Brushes.Wheat });
                card.Children.Add(new TextBlock { Margin = new Thickness(0,6,0,0), FontWeight = FontWeights.Normal,
                    Text = hit.text.Length > 220 ? hit.text.Substring(0,220) + "…" : hit.text });
                var button = new Button { Content = card, Margin = new Thickness(0,10,0,0),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch };
                System.Windows.Automation.AutomationProperties.SetName(button, "Read passage from " + Path.GetFileName(hit.path));
                button.Click += (s,e) => Open(hit, button);
                Hits.Children.Add(button);
            }
            Label("Tip").Text = "Open a match to read its saved passage, or search again.";
        });
    }

    void Open(Hit hit, Button button)
    {
        Work("Checking the saved passage…", "Couldn’t reopen this passage. Read the folder again.", async () => {
            var citation = await Run<Citation>("citation", hit.chunk_id, "--revision", hit.revision, "--json");
            var source = citation.evidence;
            if (source == null || source.chunk_id != hit.chunk_id || source.revision != hit.revision)
                throw new InvalidDataException();
            Box("Passage").Text = source.text;
            Label("Origin").Text = folder == Path.Combine(session, "Sample notes") ?
                Path.GetFileName(source.path) + "   ·   Sample note" : (Location(source) == "" ? "" : Location(source) + "\n") + source.path;
            selected = button;
            Show("Hits", false);
            Show("Detail", true);
        });
    }

    public void Dispose()
    {
        timer.Stop();
        watcher?.Dispose();
        watcher = null;
        dirty = watcherFault = wasPartial = false;
        lease?.Dispose();
        lease = null;
        if (session == null) return;
        try {
            if (current != null) {
                if (!committed) store.Forget(current);
            } else {
                var sample = Path.Combine(session, "Sample notes");
                if (Directory.Exists(sample)) {
                    File.Delete(Path.Combine(sample, "venue.md"));
                    File.Delete(Path.Combine(sample, "catering.txt"));
                    Directory.Delete(sample);
                }
                LibraryStore.RemoveIndex(session);
                if (Directory.Exists(session)) Directory.Delete(session);
            }
        } catch (Exception) {
            MessageBox.Show("Couldn’t clear the temporary copy. Check this folder after closing AnyRAG:\n" + session);
        }
        session = null;
        current = null;
        committed = false;
    }
}
