using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public sealed partial class FirstSearch
{
    public sealed class Preview {
        public Hit evidence;
        public Hit[] items;
        public int section, sections, cited;
    }
    Hit reading;
    int number, citedNumber, totalPages;
    byte[] pdfBytes;

    void BindReader()
    {
        Get<Grid>("Workspace").SizeChanged += (s,e) => ArrangeReader();
        ActionButton("Next").Click += (s,e) => Page(number + 1);
        ActionButton("Prev").Click += (s,e) => Page(number - 1);
        ActionButton("Jump").Click += (s,e) => Page(citedNumber);
    }

    void ArrangeReader()
    {
        var pane = Get<Border>("Detail");
        var area = Get<Grid>("Workspace");
        bool split = reading != null && area.ActualWidth >= 745;
        area.ColumnDefinitions[1].Width = split ? new GridLength(1.1, GridUnitType.Star) : new GridLength(0);
        Grid.SetColumn(pane, split ? 1 : 0);
        Grid.SetRow(pane, split ? 0 : 1);
        pane.Margin = new Thickness(split ? 16 : 0, 12, 0, 0);
    }

    void CloseReader()
    {
        reading = null;
        pdfBytes = null;
        Get<Image>("Pdf").Source = null;
        Get<StackPanel>("Before").Children.Clear();
        Get<StackPanel>("After").Children.Clear();
        Box("Passage").Clear();
        Label("Origin").Text = Label("DocName").Text = "";
        Label("Origin").ToolTip = null;
        Show("Detail", false);
        ArrangeReader();
    }

    void Open(Hit hit, Button button)
    {
        Work("Checking the saved passage…", "This passage may have changed or moved. Refresh and search again.", async () => {
            CloseReader();
            selected = button;
            await Display(hit, 0);
        });
    }

    void Page(int page)
    {
        if (page < 1 || page > totalPages || reading == null) return;
        Work("Opening page…", "Couldn’t open this page. Refresh and search again.", async () => {
            try { await Display(reading, page); }
            catch { CloseReader(); throw; }
        });
    }

    async Task<Preview> Section(Hit hit, int page)
    {
        var args = new[] { "citation", hit.chunk_id, "--revision", hit.revision, "--preview-page", page.ToString(), "--json" };
        Preview result;
        if (hit.library == null) result = await Run<Preview>(args);
        else {
            using (AcquireAvailable(hit.library))
                result = await RunIn<Preview>(hit.library.DirectoryPath, args);
        }
        var source = result.evidence;
        if (source.chunk_id != hit.chunk_id || source.revision != hit.revision ||
            source.path != hit.path || source.text != hit.text || source.source_hash != hit.source_hash)
            throw new InvalidDataException();
        return result;
    }

    static byte[] CheckedPdf(Hit hit)
    {
        if (!hit.page.HasValue || !hit.path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ||
            !LocalFolder(Path.GetDirectoryName(hit.path)) || (File.GetAttributes(hit.path) &
            (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0) return null;
        using (var stream = File.OpenRead(hit.path))
        using (var hash = SHA256.Create()) {
            if (stream.Length > 32000000) return null;
            var bytes = new BinaryReader(stream).ReadBytes((int)stream.Length);
            string digest = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "");
            return String.Equals(digest, hit.source_hash, StringComparison.OrdinalIgnoreCase) ? bytes : null;
        }
    }

    void ContextLine(string panel, Hit item, int overlap)
    {
        var parent = Get<StackPanel>(panel);
        if (Location(item) != "") parent.Children.Add(new TextBlock {
            Text = Location(item), Foreground = Brushes.Teal, FontSize = 13, FontWeight = FontWeights.SemiBold
        });
        int start = 0;
        while (overlap-- > 0 && start < item.text.Length)
            start += Char.IsSurrogatePair(item.text, start) ? 2 : 1;
        parent.Children.Add(new TextBlock { Text = item.text.Substring(start), FontSize = 16, LineHeight = 23,
            FontFamily = new FontFamily("Georgia"), Foreground = Brushes.DarkSlateGray, Margin = new Thickness(0,5,0,10) });
    }

    async Task Display(Hit hit, int page)
    {
        var part = await Section(hit, pdfBytes == null ? page : 0);
        BitmapSource image = null;
        if (page == 0 && hit.page.HasValue) {
            try { pdfBytes = await Task.Run(() => CheckedPdf(hit)); }
            catch (Exception) { pdfBytes = null; }
        }
        if (pdfBytes != null) {
            try {
                var rendered = await PdfPageView.Render(pdfBytes, page == 0 ? hit.page.Value : page);
                image = rendered.Item1;
                totalPages = rendered.Item2;
                citedNumber = hit.page.Value;
                number = page == 0 ? citedNumber : page;
            } catch (Exception) { pdfBytes = null; }
        }
        Get<StackPanel>("Before").Children.Clear();
        Get<StackPanel>("After").Children.Clear();
        if (image == null) {
            number = part.section;
            citedNumber = part.cited;
            totalPages = part.sections;
            string panel = "Before";
            int end = 0;
            foreach (var item in part.items) {
                if (item.chunk_id == hit.chunk_id) panel = "After";
                else ContextLine(panel, item, Math.Max(0, end - item.start));
                end = item.end;
            }
        }
        reading = hit;
        Get<Image>("Pdf").Source = image;
        Show("Pdf", image != null);
        Label("DocName").Text = Path.GetFileName(hit.path);
        string location = Location(hit);
        Label("Origin").Text = !allFolders && folder == Path.Combine(session, "Sample notes") ?
            Path.GetFileName(hit.path) + "   ·   Sample note" : (location == "" ? "" : location + "\n") + hit.path;
        Label("Origin").ToolTip = Label("Origin").Text;
        Label("Locator").Text = (browsing ? "OPENING PASSAGE" : "CITED PASSAGE") + (location == "" ? "" : "   /   " + location);
        ActionButton("Jump").Content = browsing ? "Back to the start" : "Return to citation";
        Label("PageNumber").Text = (image != null ? "Page " : "Saved text   ·   ") + number + " of " + totalPages;
        Box("Passage").Text = hit.text;
        Show("Nav", totalPages > 1);
        Show("Highlight", number == citedNumber);
        Show("Jump", number != citedNumber);
        ActionButton("Prev").IsEnabled = number > 1;
        ActionButton("Next").IsEnabled = number < totalPages;
        Show("Detail", true);
        ArrangeReader();
        Get<ScrollViewer>("Paper").ScrollToTop();
        if (number == citedNumber) Get<Border>("Highlight").BringIntoView();
    }
}
