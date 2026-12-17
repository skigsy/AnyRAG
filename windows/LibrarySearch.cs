using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

public sealed partial class FirstSearch
{
    bool allFolders;
    string Extension => (Get<ComboBox>("FileType").SelectedItem as ComboBoxItem)?.Tag as string ?? "";
    readonly HashSet<string> unavailable = new HashSet<string>();
    const string SearchTip = "Enter words to find a passage, or set up local chat.";

    void AllFolders()
    {
        Work("Checking saved folders…", "Couldn’t open the library. Try opening one folder.", async () => {
            allFolders = true;
            ClearMatches();
            ClearConversation();
            Show("Welcome", false);
            Show("Library", true);
            Show("History", false);
            Show("Review", false);
            Show("Refresh", true);
            Label("Title").Text = "All saved folders";
            Label("Tip").Text = SearchTip;
            Label("Privacy").Text = "Searches across folders stay out of recent history.";
            Get<ScrollViewer>("Scroll").ScrollToTop();
            var entries = store.List();
            unavailable.Clear();
            int partial = 0;
            foreach (var item in entries) {
                try {
                    using (AcquireAvailable(item)) {
                        var review = await RunIn<Review>(item.DirectoryPath, "ingest", item.Folder,
                            "--review", "--sync", "--pdf", "--docx", "--xlsx", "--json");
                        if (!review.inventory_complete || review.sync_blocked || review.deferred_sources > 0 ||
                            review.source_review.Any(x => x.status == "failed")) partial++;
                        item.Count = review.updated_sources + review.unchanged_sources;
                        item.Checked = DateTime.UtcNow;
                        item.Save();
                    }
                } catch (Exception) { unavailable.Add(item.DirectoryPath); }
            }
            Summary(entries.Length, unavailable.Count);
            Label("Sync").Text = "Use Refresh to include new edits." +
                (partial == 0 ? "" : " Incomplete scans may include earlier copies. Review each folder before relying on a result.");
        });
    }

    FileStream AcquireAvailable(LibraryStore.Entry item)
    {
        if (!LocalFolder(item.Folder) || !File.Exists(Path.Combine(item.DirectoryPath, "index", "personal.sqlite3")))
            throw new IOException("Folder or index unavailable.");
        return store.Acquire(item);
    }

    void Summary(int total, int skipped)
    {
        Label("Summary").Text = (total - skipped) + " of " + total + " saved folders available" +
            (skipped > 0 ? "   ·   Skipped folders are offline, in use or unreadable. Try Refresh." : "") +
            (store.Damaged ? " Some library records couldn’t be read." : "");
    }

    async Task<Hit[]> Find(string words)
    {
        var args = new List<string> { "query", "--json", "--limit", "12" };
        if (Extension.Length > 0) args.AddRange(new[] { "--file-type", Extension });
        args.AddRange(new[] { "--", words });
        if (!allFolders) return (await Run<Matches>(args.ToArray())).evidence;
        var entries = store.List();
        var results = new List<Hit>();
        int skipped = 0;
        foreach (var item in entries) {
            if (unavailable.Contains(item.DirectoryPath)) { skipped++; continue; }
            try {
                using (AcquireAvailable(item)) {
                    var batch = await RunIn<Matches>(item.DirectoryPath, args.ToArray());
                    for (int i = 0; i < batch.evidence.Length; i++) {
                        var hit = batch.evidence[i];
                        hit.library = item;
                        hit.position = i;
                        results.Add(hit);
                    }
                }
            } catch (Exception) { skipped++; }
        }
        Summary(entries.Length, skipped);
        // BM25 scores from separate databases are not comparable. Prefer more matching
        // terms, then interleave equal-coverage results by their rank in each folder.
        return results.OrderByDescending(h => h.content_coverage?.matched_terms ?? 0)
            .ThenBy(h => h.position).Take(30).ToArray();
    }

    async Task<Hit> Reopen(Hit hit)
    {
        var args = new[] { "citation", hit.chunk_id, "--revision", hit.revision, "--json" };
        Citation result;
        if (hit.library == null) result = await Run<Citation>(args);
        else {
            using (AcquireAvailable(hit.library))
                result = await RunIn<Citation>(hit.library.DirectoryPath, args);
        }
        var source = result.evidence;
        if (source == null || source.chunk_id != hit.chunk_id || source.revision != hit.revision ||
            source.path != hit.path || source.text != hit.text) throw new InvalidDataException();
        return source;
    }

    static string Caption(Hit hit)
    {
        string prefix = hit.library == null ? "" : Path.GetFileName(hit.library.Folder) + "   /   ";
        string location = Location(hit);
        return prefix + Path.GetFileName(hit.path) + (location == "" ? "" : "   ·   " + location);
    }

    static TextBlock Snippet(string text, string query)
    {
        var words = new HashSet<string>(Regex.Matches(query, @"[\p{L}\p{Nd}]+").Cast<Match>()
            .Select(m => m.Value), StringComparer.OrdinalIgnoreCase);
        var spans = Regex.Matches(text, @"[\p{L}\p{Nd}]+").Cast<Match>().Where(m => words.Contains(m.Value)).ToArray();
        int start = spans.Length > 0 ? Math.Max(0, spans[0].Index - 70) : 0;
        int end = Math.Min(start + 245, text.Length);
        if (start > 0 && char.IsLowSurrogate(text[start])) start--;
        if (end < text.Length && char.IsLowSurrogate(text[end])) end--;
        var preview = new TextBlock { Margin = new Thickness(0,6,0,0), FontWeight = FontWeights.Normal };
        if (start > 0) preview.Inlines.Add("…");
        foreach (var span in spans) {
            if (span.Index + span.Length > end) break;
            preview.Inlines.Add(text.Substring(start, span.Index - start));
            preview.Inlines.Add(new Run(span.Value) {
                Foreground = Brushes.Black, Background = Brushes.Wheat, FontWeight = FontWeights.SemiBold
            });
            start = span.Index + span.Length;
        }
        preview.Inlines.Add(text.Substring(start, end - start) + (end < text.Length ? "…" : ""));
        return preview;
    }

    void Search()
    {
        Work("Looking for matching passages…", "Try a few shorter words, or choose the folder again.", async () => {
            string words = Box("Question").Text.Trim();
            ClearMatches();
            if (words.Length == 0) { Label("Message").Text = "Enter a word or two to search."; return; }
            var matches = await Find(words);
            if (current != null) {
                current.Remember(words);
                RecentSearches();
            }
            if (matches.Length == 0) {
                Label("Message").Text = "No matches. Try another file type or a word from the file.";
                return;
            }
            foreach (var hit in matches) {
                var card = new StackPanel();
                card.Children.Add(new TextBlock { Text = Caption(hit) + "   ↗", Foreground = Brushes.Wheat });
                card.Children.Add(Snippet(hit.text, words));
                var button = new Button { Content = card, ToolTip = hit.path, Margin = new Thickness(0,10,0,0),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch };
                System.Windows.Automation.AutomationProperties.SetName(button, "Read passage from " + Caption(hit));
                button.Click += (s,e) => Open(hit, button);
                Hits.Children.Add(button);
            }
            Label("Tip").Text = "Open a match to check the saved passage.";
        });
    }

    void Open(Hit hit, Button button)
    {
        Work("Checking the saved passage…", "This passage may have changed or moved. Refresh and search again.", async () => {
            var source = await Reopen(hit);
            Box("Passage").Text = source.text;
            Label("Origin").Text = !allFolders && folder == Path.Combine(session, "Sample notes") ?
                Path.GetFileName(source.path) + "   ·   Sample note" : (Location(source) == "" ? "" : Location(source) + "\n") + source.path;
            selected = button;
            Show("Hits", false);
            Show("Chat", false);
            Show("Detail", true);
        });
    }
}
