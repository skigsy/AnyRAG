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
    public sealed class Review { public Source[] source_review; public bool inventory_complete; }
    public sealed class Hit { public string chunk_id, revision, path, text; }
    public sealed class Matches { public Hit[] evidence; }
    public sealed class Citation { public Hit evidence; }
    readonly Window window;
    readonly string root, engine;
    string session, folder;
    bool busy, closing;
    Button selected;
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
        app.Run(Create(Path.Combine(home, "AnyRAG", "Sessions")));
    }

    // Also used by the packaged-window test with an isolated directory.
    public static Window Create(string home) => new FirstSearch(home).window;

    FirstSearch(string home)
    {
        root = home;
        var assembly = typeof(FirstSearch).Assembly;
        engine = Path.Combine(Path.GetDirectoryName(assembly.Location), "rust-rag.exe");
        using (var stream = assembly.GetManifestResourceStream("FirstSearch.xaml"))
            window = (Window)XamlReader.Load(stream);
        window.DataContext = this;
        window.ContentRendered += (s,e) => ActionButton("Sample").Focus();
        window.Width = Math.Min(window.Width, SystemParameters.WorkArea.Width);
        window.Height = Math.Min(window.Height, SystemParameters.WorkArea.Height);
        window.Closing += (s, e) => {
            if (busy) {
                closing = true;
                e.Cancel = true;
                Label("Message").Text = "Finishing the current step and clearing the search copy…";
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
        ActionButton("Change").Click += (s,e) => {
            Dispose();
            ClearMatches();
            Box("Question").Clear();
            Label("Skipped").Text = Label("Message").Text = Label("Summary").Text = "";
            Show("Library", false);
            Show("Welcome", true);
            Get<ScrollViewer>("Scroll").ScrollToTop();
            Box("Folder").Focus();
        };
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

    async void Work(string progress, string recovery, Func<Task> step)
    {
        if (busy) return;
        busy = true;
        Get<StackPanel>("Panel").IsEnabled = false;
        Label("ErrorText").Text = "";
        Label("Message").Text = progress;
        try {
            await step();
            if (Label("Message").Text == progress) Label("Message").Text = "";
        } catch (Exception) {
            Label("Message").Text = "";
            Label("ErrorText").Text = File.Exists(engine) ? recovery :
                "Extract the whole ZIP first. AnyRAG needs rust-rag.exe in this same folder.";
        } finally {
            busy = false;
            Get<StackPanel>("Panel").IsEnabled = true;
            if (closing) window.Close();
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

    void Start(bool sample)
    {
        Work("Reading the notes…", "Couldn’t read this folder. Try a smaller local folder you can open.", async () => {
            Dispose();
            var path = Box("Folder").Text.Trim().Trim('"');
            if (!sample) {
                if (!Regex.IsMatch(path, @"^[A-Za-z]:[\\/]") ||
                    new DriveInfo(path.Substring(0, 1)).DriveType == DriveType.Network ||
                    !Directory.Exists(path) || Directory.GetParent(Path.GetFullPath(path)) == null) {
                    Label("Message").Text = "Choose a local folder, such as a folder inside Documents.";
                    return;
                }
                path = Path.GetFullPath(path).TrimEnd('\\');
                if ((root + "\\").StartsWith(path + "\\", StringComparison.OrdinalIgnoreCase)) {
                    Label("Message").Text = "Choose a smaller folder outside the AnyRAG session area.";
                    return;
                }
            }
            session = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(session);
            folder = sample ? Path.Combine(session, "Sample notes") : path;
            if (sample) {
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "venue.md"),
                    "The venue will refund the deposit if we cancel by May 12.");
                File.WriteAllText(Path.Combine(folder, "catering.txt"),
                    "The caterer needs a final head count by May 20.");
            }
            await Run<object>("init");
            var review = await Run<Review>("ingest", folder, "--review", "--json");
            var skipped = review.source_review.Where(x => x.status != "indexed").ToArray();
            int count = review.source_review.Length - skipped.Length;
            if (count == 0) {
                Label("Message").Text = "No readable notes here. Choose a folder with .txt or .md files. PDFs and Office files need another build.";
                Dispose();
                return;
            }
            Label("Title").Text = Path.GetFileName(folder);
            Label("Summary").Text = count + (count == 1 ? " file ready" : " files ready") +
                "   ·   " + skipped.Length + " skipped" +
                (review.inventory_complete ? "" : "   ·   Partial scan. Try a smaller folder.");
            Label("Skipped").Text = String.Join("\n", skipped.Take(20).Select(x => x.path + "  ·  " + x.status)) +
                (skipped.Length > 20 ? "\nShowing the first 20." : "") +
                "\nOnly readable text and Markdown notes are included.";
            Show("Review", skipped.Length > 0);
            Get<Expander>("Review").IsExpanded = false;
            Label("Tip").Text = sample ? "Which deadline matters? Search for the words below." :
                "Type a few words you remember from a file.";
            Box("Question").Text = sample ? "refund deposit" : "";
            Show("Welcome", false);
            Show("Library", true);
            Get<ScrollViewer>("Scroll").ScrollToTop();
        });
    }

    void Search()
    {
        Work("Looking for matching passages…", "Try a few shorter words, or choose the folder again.", async () => {
            string words = Box("Question").Text.Trim();
            ClearMatches();
            if (words.Length == 0) { Label("Message").Text = "Enter a word or two to search."; return; }
            var matches = await Run<Matches>("query", "--json", "--", words);
            if (matches.evidence.Length == 0) {
                Label("Message").Text = "No matches. Try a name or a single word from the file.";
                return;
            }
            foreach (var hit in matches.evidence) {
                var card = new StackPanel();
                card.Children.Add(new TextBlock { Text = Path.GetFileName(hit.path) + "   ↗", Foreground = Brushes.Wheat });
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
                Path.GetFileName(source.path) + "   ·   Sample note" : source.path + "\nRead this folder again to include edits made since you opened it.";
            selected = button;
            Show("Hits", false);
            Show("Detail", true);
        });
    }

    // Only delete files owned by this unique session. Never recurse into a selected directory.
    public void Dispose()
    {
        if (session == null) return;
        try {
            var sample = Path.Combine(session, "Sample notes");
            var index = Path.Combine(session, "index");
            if (Directory.Exists(sample)) {
                File.Delete(Path.Combine(sample, "venue.md"));
                File.Delete(Path.Combine(sample, "catering.txt"));
                Directory.Delete(sample);
            }
            if (Directory.Exists(index)) {
                foreach (string suffix in new[] { "", "-shm", "-wal", "-journal" })
                    File.Delete(Path.Combine(index, "personal.sqlite3" + suffix));
                Directory.Delete(index);
            }
            if (Directory.Exists(session)) Directory.Delete(session);
        } catch (Exception) {
            MessageBox.Show("Couldn’t clear the temporary copy. Check this folder after closing AnyRAG:\n" + session);
        }
        session = null;
    }
}
