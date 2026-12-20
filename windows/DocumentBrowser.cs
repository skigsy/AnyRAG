using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Browse indexed documents as cards. Rust lists each document with its first passage;
// Windows draws a text page or renders the first page of a verified PDF.
public sealed partial class FirstSearch
{
    public sealed class Listed { public string path; public int passages; public int? pages; public Hit first; }
    public sealed class Listing { public Listed[] documents; public int total, offset; }
    static readonly string[] KindOrder = { "pdf", "docx", "xlsx", "md", "txt" };
    static readonly string[] KindLabels = { "PDF", "Word", "Excel", "Markdown", "Text" };
    static readonly Color[] KindColors = {
        Color.FromRgb(255, 178, 150), Color.FromRgb(167, 206, 255), Color.FromRgb(132, 227, 189),
        Color.FromRgb(255, 212, 135), Color.FromRgb(223, 232, 222)
    };
    const int PageSize = 48, FolderPreview = 12, ThumbWidth = 264;
    bool browsing, openBrowse, settingFilter, scanChanged;
    int browseShown, browseTotal, browseGeneration;
    string shelfDirectory;
    WrapPanel shelf;
    IDataObject lastDrag;
    string lastDrop;
    readonly Dictionary<string, BitmapSource> thumbnails = new Dictionary<string, BitmapSource>();
    readonly System.Windows.Threading.DispatcherTimer filterTimer =
        new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
    StackPanel Shelves => Get<StackPanel>("Shelves");

    static int Kind(string path) => Array.IndexOf(KindOrder, Path.GetExtension(path).TrimStart('.').ToLowerInvariant());

    static int[] Kinds(IEnumerable<string> paths)
    {
        var counts = new int[KindOrder.Length];
        foreach (var path in paths) { int kind = Kind(path); if (kind >= 0) counts[kind]++; }
        return counts;
    }

    static SolidColorBrush Paint(byte r, byte g, byte b) => new SolidColorBrush(Color.FromRgb(r, g, b));

    void BindBrowser()
    {
        ActionButton("SearchMode").Click += (s,e) => {
            if (browsing) SetMode(false);
            Box("Question").Focus();
        };
        ActionButton("BrowseMode").Click += (s,e) => {
            if (browsing) return;
            SetMode(true);
            Browse(false);
        };
        ActionButton("More").Click += (s,e) => Browse(true);
        Box("NameFilter").TextChanged += (s,e) => {
            Show("FilterHint", Box("NameFilter").Text.Length == 0);
            if (settingFilter) return;
            filterTimer.Stop();
            filterTimer.Start();
        };
        Box("NameFilter").KeyDown += (s,e) => {
            if (e.Key != Key.Enter) return;
            filterTimer.Stop();
            Browse(false, true);
        };
        filterTimer.Tick += (s,e) => {
            if (busy) return;
            filterTimer.Stop();
            Browse(false, true);
        };
        BindDrop();
    }

    void SetMode(bool browse)
    {
        browsing = browse;
        browseGeneration++;
        filterTimer.Stop();
        CloseReader();
        selected = null;
        Shelves.Children.Clear();
        shelf = null;
        if (browse) {
            settingFilter = true;
            Box("NameFilter").Clear();
            settingFilter = false;
            Hits.Children.Clear();
            Show("Setup", false);
        }
        foreach (var id in new[] { "Tip", "QueryRow", "Hits", "ChatToggle" }) Show(id, !browse);
        Show("Browser", browse);
        Show("More", false);
        Show("Chat", !browse && Turns.Children.Count > 0);
        Show("History", !browse && current != null && current.Recent.Length > 0);
        Label("BrowseCount").Text = "";
        var gold = Paint(255, 212, 135);
        var dark = Paint(16, 30, 30);
        ActionButton("BrowseMode").Background = browse ? gold : Brushes.Transparent;
        ActionButton("BrowseMode").Foreground = browse ? dark : Paint(197, 244, 221);
        ActionButton("SearchMode").Background = browse ? Brushes.Transparent : gold;
        ActionButton("SearchMode").Foreground = browse ? Paint(197, 244, 221) : dark;
    }

    void Browse(bool more, bool quiet = false)
    {
        if (!browsing) return;
        Work(quiet ? "" : more ? "Loading more documents…" : "Opening your documents…",
            "Couldn’t list documents. Refresh and try again.", () => ListDocuments(more), quiet, quiet);
    }

    async Task<Listing> ListIn(LibraryStore.Entry entry, int offset, int limit)
    {
        var args = new List<string> { "documents", "--json", "--limit", limit.ToString(), "--offset", offset.ToString() };
        if (Extension.Length > 0) args.AddRange(new[] { "--file-type", Extension });
        string name = Box("NameFilter").Text.Trim();
        if (name.Length > 0) args.Add("--name=" + name);
        Listing result;
        if (entry == null) result = await Run<Listing>(args.ToArray());
        else {
            using (AcquireAvailable(entry))
                result = await RunIn<Listing>(entry.DirectoryPath, args.ToArray());
        }
        foreach (var item in result.documents) item.first.library = entry;
        return result;
    }

    string RelativeDirectory(string path)
    {
        string prefix = (folder ?? "").TrimEnd('\\') + "\\";
        string relative = path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? path.Substring(prefix.Length) : Path.GetFileName(path);
        return Path.GetDirectoryName(relative) ?? "";
    }

    async Task ListDocuments(bool more)
    {
        int generation = ++browseGeneration;
        if (!more) {
            CloseReader();
            Shelves.Children.Clear();
            shelf = null;
            shelfDirectory = null;
            browseShown = browseTotal = 0;
        }
        var thumbs = new List<Tuple<Hit, Image, FrameworkElement>>();
        if (allFolders) {
            int listed = 0, skipped = 0;
            foreach (var entry in store.List()) {
                if (unavailable.Contains(entry.DirectoryPath)) { skipped++; continue; }
                Listing page;
                try { page = await ListIn(entry, 0, FolderPreview); }
                catch (Exception) { skipped++; continue; }
                if (generation != browseGeneration) return;
                if (page.total == 0) continue;
                listed += page.total;
                Shelves.Children.Add(FolderHeader(entry, page.total));
                var wrap = new WrapPanel();
                Shelves.Children.Add(wrap);
                foreach (var item in page.documents) wrap.Children.Add(Card(item, thumbs));
            }
            Show("More", false);
            Label("BrowseCount").Text = listed + (listed == 1 ? " document" : " documents") + " across saved folders" +
                (skipped > 0 ? "   ·   " + skipped + " unavailable" : "");
        } else {
            var page = await ListIn(null, browseShown, PageSize);
            if (generation != browseGeneration) return;
            browseTotal = page.total;
            foreach (var item in page.documents) {
                string directory = RelativeDirectory(item.path);
                if (shelf == null || !String.Equals(directory, shelfDirectory, StringComparison.OrdinalIgnoreCase)) {
                    shelfDirectory = directory;
                    Shelves.Children.Add(new TextBlock {
                        Text = directory.Length == 0 ? "IN THIS FOLDER" : directory.Replace("\\", "   /   ").ToUpperInvariant(),
                        FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Paint(137, 225, 201),
                        Margin = new Thickness(0, 16, 0, 8), TextTrimming = TextTrimming.CharacterEllipsis
                    });
                    shelf = new WrapPanel();
                    Shelves.Children.Add(shelf);
                }
                shelf.Children.Add(Card(item, thumbs));
            }
            browseShown += page.documents.Length;
            Show("More", browseShown < browseTotal);
            ActionButton("More").Content = "Show more   ·   " + (browseTotal - browseShown) + " left";
            Label("BrowseCount").Text = browseTotal + (browseTotal == 1 ? " document" : " documents") +
                (browseShown < browseTotal ? "   ·   showing " + browseShown : "");
        }
        if (Shelves.Children.Count == 0)
            Label("Message").Text = Box("NameFilter").Text.Trim().Length > 0 || Extension.Length > 0 ?
                "No documents match this filter." : "No readable documents yet.";
        RenderThumbnails(generation, thumbs);
    }

    FrameworkElement FolderHeader(LibraryStore.Entry entry, int total)
    {
        var open = new Button { Content = IconLabel("Open folder", "IconNext"), Padding = new Thickness(10,5,10,5), FontSize = 13 };
        AutomationProperties.SetName(open, "Open " + entry.Folder);
        DockPanel.SetDock(open, Dock.Right);
        open.Click += (s,e) => {
            Home();
            openBrowse = true;
            Start(false, entry);
        };
        var title = new TextBlock { FontFamily = new FontFamily("Georgia"), FontSize = 21, VerticalAlignment = VerticalAlignment.Center };
        title.Inlines.Add(new Run(Path.GetFileName(entry.Folder)));
        title.Inlines.Add(new Run("    " + total + (total == 1 ? " document" : " documents")) {
            FontFamily = new FontFamily("Segoe UI"), FontSize = 13, Foreground = Paint(178, 206, 202)
        });
        var row = new DockPanel { Margin = new Thickness(0, 18, 0, 8) };
        row.Children.Add(open);
        row.Children.Add(title);
        return row;
    }

    static string Flat(string text, int size)
    {
        string flat = System.Text.RegularExpressions.Regex.Replace(text ?? "", @"\s+", " ").Trim();
        if (flat.Length <= size) return flat;
        if (Char.IsHighSurrogate(flat[size - 1])) size--;
        return flat.Substring(0, size) + "…";
    }

    static string Describe(Listed item, int kind)
    {
        string label = kind >= 0 ? KindLabels[kind] : "File";
        if (kind == 0 && item.pages.HasValue)
            return label + "   ·   " + item.pages + (item.pages == 1 ? " page" : " pages");
        return label + "   ·   " + item.passages + (item.passages == 1 ? " passage" : " passages");
    }

    Button Card(Listed item, List<Tuple<Hit, Image, FrameworkElement>> thumbs)
    {
        var hit = item.first;
        int kind = Kind(item.path);
        var color = kind >= 0 ? KindColors[kind] : KindColors[4];
        bool sheet = kind == 2;
        var lines = new TextBlock {
            Text = Flat(hit.text, 330), FontSize = sheet ? 7.5 : 8, LineHeight = 11, FontWeight = FontWeights.Normal,
            FontFamily = new FontFamily(sheet ? "Consolas" : "Georgia"), Foreground = Paint(58, 79, 78),
            Margin = new Thickness(11, 28, 11, 8), TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis
        };
        var image = new Image { Stretch = Stretch.UniformToFill, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };
        var badge = new Border {
            Background = new SolidColorBrush(color), CornerRadius = new CornerRadius(3), Padding = new Thickness(5,1,5,1),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8),
            Child = new TextBlock { Text = kind >= 0 ? KindOrder[kind].ToUpperInvariant() : "FILE", FontSize = 9.5,
                FontWeight = FontWeights.Bold, Foreground = Paint(16, 30, 30) }
        };
        var face = new Grid();
        face.Children.Add(lines);
        face.Children.Add(image);
        face.Children.Add(badge);
        BitmapSource cached;
        if (kind == 0 && thumbnails.TryGetValue(hit.source_hash ?? "", out cached)) {
            image.Source = cached;
            image.Visibility = Visibility.Visible;
            lines.Visibility = Visibility.Collapsed;
        } else if (kind == 0 && hit.page.HasValue) thumbs.Add(Tuple.Create(hit, image, (FrameworkElement)lines));
        var paper = new Border {
            Width = 132, Height = 170, CornerRadius = new CornerRadius(5), Background = Paint(255, 247, 228),
            BorderBrush = new SolidColorBrush(color), BorderThickness = new Thickness(0, 4, 0, 0), ClipToBounds = true, Child = face
        };
        var stack = new StackPanel { Width = 132 };
        stack.Children.Add(paper);
        stack.Children.Add(new TextBlock { Text = Path.GetFileName(item.path), FontSize = 13.5, Margin = new Thickness(0,9,0,1),
            TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis });
        stack.Children.Add(new TextBlock { Text = Describe(item, kind), FontSize = 11.5, FontWeight = FontWeights.Normal,
            Foreground = Paint(178, 206, 202), TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis });
        var card = new Button { Content = stack, Padding = new Thickness(9), Margin = new Thickness(0,0,8,8),
            Background = Brushes.Transparent, Tag = item, ToolTip = "" };
        AutomationProperties.SetName(card, "Preview " + Path.GetFileName(item.path) + ", " + Describe(item, kind));
        ToolTipService.SetInitialShowDelay(card, 350);
        card.ToolTipOpening += (s,e) => card.ToolTip = QuickLook(item, kind);
        card.Click += (s,e) => Open(hit, card);
        return card;
    }

    // An instant look at the opening page or passage before opening the reader.
    ToolTip QuickLook(Listed item, int kind)
    {
        var panel = new StackPanel { MaxWidth = 380 };
        panel.Children.Add(new TextBlock { Text = Path.GetFileName(item.path), FontFamily = new FontFamily("Georgia"),
            FontSize = 18, Foreground = Paint(19, 47, 50), TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = Describe(item, kind) + "   ·   Select to open beside your results",
            FontSize = 12, Margin = new Thickness(0,3,0,9), Foreground = Paint(21, 100, 93), TextWrapping = TextWrapping.Wrap });
        BitmapSource bitmap;
        if (thumbnails.TryGetValue(item.first.source_hash ?? "", out bitmap))
            panel.Children.Add(new Image { Source = bitmap, Width = ThumbWidth, HorizontalAlignment = HorizontalAlignment.Left });
        else panel.Children.Add(new TextBlock { Text = Flat(item.first.text, 720), FontFamily = new FontFamily("Georgia"),
            FontSize = 14, LineHeight = 20, Foreground = Paint(47, 71, 70), TextWrapping = TextWrapping.Wrap });
        return new ToolTip { Content = panel, Background = Paint(255, 247, 228), BorderBrush = Paint(204, 123, 21),
            Padding = new Thickness(14, 12, 14, 14) };
    }

    // Render the first page of each verified PDF, newest listing only. Placeholders stay
    // for cloud-only, changed or oversized files, so browsing never downloads anything.
    async void RenderThumbnails(int generation, List<Tuple<Hit, Image, FrameworkElement>> queue)
    {
        foreach (var job in queue) {
            if (generation != browseGeneration || closing) return;
            var hit = job.Item1;
            BitmapSource bitmap;
            if (!thumbnails.TryGetValue(hit.source_hash, out bitmap)) {
                try {
                    var bytes = await Task.Run(() => CheckedPdf(hit));
                    if (bytes == null) continue;
                    if (generation != browseGeneration || closing) return;
                    bitmap = (await PdfPageView.Render(bytes, 1, ThumbWidth)).Item1;
                } catch (Exception) { continue; }
                if (thumbnails.Count >= 240) thumbnails.Clear();
                thumbnails[hit.source_hash] = bitmap;
            }
            if (generation != browseGeneration) return;
            job.Item2.Source = bitmap;
            job.Item2.Visibility = Visibility.Visible;
            job.Item3.Visibility = Visibility.Collapsed;
        }
    }

    // True while a step runs, including quiet filter updates. Used by the packaged-window test.
    public bool Busy => busy;

    // Number of rendered PDF thumbnails in the current listing. Used by the packaged-window test.
    public int ThumbnailCount => Shelves.Children.OfType<WrapPanel>().SelectMany(w => w.Children.OfType<Button>())
        .Count(b => ((Grid)((Border)((StackPanel)b.Content).Children[0]).Child).Children.OfType<Image>().Any(i => i.Source != null));

    Button FirstCard() => Shelves.Children.OfType<WrapPanel>().SelectMany(w => w.Children.OfType<Button>()).FirstOrDefault();

    static FrameworkElement TypeBar(int[] types)
    {
        var bar = new Grid { Height = 6, Margin = new Thickness(0,8,0,6) };
        for (int i = 0; i < KindOrder.Length; i++) {
            if (types[i] == 0) continue;
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(types[i], GridUnitType.Star) });
            var piece = new Border { Background = new SolidColorBrush(KindColors[i]), CornerRadius = new CornerRadius(3), Margin = new Thickness(0,0,2,0) };
            Grid.SetColumn(piece, bar.ColumnDefinitions.Count - 1);
            bar.Children.Add(piece);
        }
        return bar;
    }

    static string TypeSummary(int[] types) => String.Join("   ·   ", Enumerable.Range(0, KindOrder.Length)
        .Where(i => types[i] > 0).Select(i => types[i] + " " + KindLabels[i]));

    void BindDrop()
    {
        window.AllowDrop = true;
        DragEventHandler over = (s,e) => {
            if (!ReferenceEquals(e.Data, lastDrag)) { lastDrag = e.Data; lastDrop = DropMessage(e.Data); }
            bool ok = lastDrop != null && !lastDrop.StartsWith("!") && !busy;
            e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            DropHint(lastDrop == null ? null : busy ? "!Wait for the current step to finish." : lastDrop);
        };
        window.PreviewDragEnter += over;
        window.PreviewDragOver += over;
        window.PreviewDragLeave += (s,e) => {
            var content = (FrameworkElement)window.Content;
            var at = e.GetPosition(content);
            if (at.X <= 2 || at.Y <= 2 || at.X >= content.ActualWidth - 2 || at.Y >= content.ActualHeight - 2) {
                DropHint(null);
                lastDrag = null;
            }
        };
        window.PreviewDrop += (s,e) => {
            e.Handled = true;
            DropHint(null);
            lastDrag = null;
            Accept(e.Data);
        };
    }

    static string[] DroppedPaths(IDataObject data) =>
        data != null && data.GetDataPresent(DataFormats.FileDrop) ? data.GetData(DataFormats.FileDrop) as string[] : null;

    // A folder path to accept, a message starting with ! to explain a refusal, or null for other content.
    static string DropMessage(IDataObject data)
    {
        var paths = DroppedPaths(data);
        if (paths == null || paths.Length == 0) return null;
        if (paths.Length > 1) return "!Drop one folder at a time.";
        return Directory.Exists(paths[0]) ? paths[0] : "!Drop a folder rather than a single file.";
    }

    void DropHint(string message)
    {
        Show("DropLayer", message != null);
        if (message == null) return;
        bool ok = !message.StartsWith("!");
        bool welcome = Get<StackPanel>("Welcome").Visibility == Visibility.Visible;
        Label("DropText").Text = ok ? "Release to read “" + Path.GetFileName(message.TrimEnd('\\')) + "”" : message.Substring(1);
        Label("DropNote").Text = !ok ? "AnyRAG reads every supported file inside one folder." :
            welcome && Get<CheckBox>("Keep").IsChecked == true ? "It will be saved to your library on this PC." :
            welcome ? "Temporary search. Tick Save to my library first to keep it." : "This closes the current folder.";
    }

    // Accept a dropped folder. Also used by the packaged-window test with a real Windows data object.
    public bool Accept(IDataObject data)
    {
        var paths = DroppedPaths(data);
        if (busy || paths == null || paths.Length == 0) return false;
        string message = DropMessage(data);
        if (message.StartsWith("!")) {
            Label("ErrorText").Text = "";
            Label("Message").Text = message.Substring(1);
            return false;
        }
        bool welcome = Get<StackPanel>("Welcome").Visibility == Visibility.Visible;
        bool keep = welcome && Get<CheckBox>("Keep").IsChecked == true;
        if (!welcome) Home();
        Box("Folder").Text = message;
        Get<CheckBox>("Keep").IsChecked = keep;
        Start(false);
        return true;
    }
}
