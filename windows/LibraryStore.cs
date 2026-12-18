using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

// A bounded preference record next to each independent Rust index. Source paths
// are data only. Never use the contents of a preference file as a deletion path.
internal sealed class LibraryStore
{
    [DataContract]
    internal sealed class Entry
    {
        [DataMember] public string Folder;
        [DataMember] public string[] Recent = new string[0];
        [DataMember] public int Count;
        [DataMember] public DateTime Checked;
        // Ready documents by type: PDF, Word, Excel, Markdown and text. Older records omit it.
        [DataMember] public int[] Types;
        public string DirectoryPath;

        public void Remember(string words)
        {
            Recent = new[] { words }.Concat(Recent).Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToArray();
            Save();
        }

        public void Save()
        {
            string target = Path.Combine(DirectoryPath, "library.json");
            string temp = target + ".tmp";
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                new DataContractJsonSerializer(typeof(Entry)).WriteObject(file, this);
            if (File.Exists(target)) File.Replace(temp, target, null);
            else File.Move(temp, target);
        }
    }

    readonly string libraries;
    public bool Damaged { get; private set; }
    public LibraryStore(string home) { libraries = Path.Combine(home, "Libraries"); }

    static void CheckDirectory(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Linked storage directories are unsupported.");
    }

    public Entry Create(string folder)
    {
        Directory.CreateDirectory(libraries);
        CheckDirectory(libraries);
        string path = Path.Combine(libraries, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return new Entry { DirectoryPath = path, Folder = folder };
    }

    public Entry[] List()
    {
        Damaged = false;
        var items = new List<Entry>();
        if (!Directory.Exists(libraries)) return items.ToArray();
        try {
            CheckDirectory(libraries);
            foreach (var path in Directory.GetDirectories(libraries)) {
                if (!Guid.TryParseExact(Path.GetFileName(path), "N", out _)) continue;
                try {
                    CheckDirectory(path);
                    var file = new FileInfo(Path.Combine(path, "library.json"));
                    if (!file.Exists) continue;
                    if (file.Length > 131072 || (file.Attributes & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException();
                    using (var input = file.OpenRead()) {
                        var entry = (Entry)new DataContractJsonSerializer(typeof(Entry)).ReadObject(input);
                        if (entry == null || string.IsNullOrWhiteSpace(entry.Folder) || entry.Recent == null ||
                            entry.Recent.Length > 5 || entry.Recent.Any(q => q == null || q.Length > 512) ||
                            entry.Types != null && (entry.Types.Length != 5 || entry.Types.Any(n => n < 0)))
                            throw new InvalidDataException();
                        entry.DirectoryPath = path;
                        items.Add(entry);
                    }
                } catch (Exception) { Damaged = true; }
            }
        } catch (IOException) { Damaged = true; }
          catch (UnauthorizedAccessException) { Damaged = true; }
        return items.OrderByDescending(item => item.Checked).ToArray();
    }

    public FileStream Acquire(Entry entry)
    {
        string path = entry.DirectoryPath;
        if (Path.GetDirectoryName(path) != libraries || !Guid.TryParseExact(Path.GetFileName(path), "N", out _))
            throw new InvalidDataException();
        CheckDirectory(libraries);
        CheckDirectory(path);
        if (Directory.Exists(Path.Combine(path, "index"))) CheckDirectory(Path.Combine(path, "index"));
        var lease = new FileStream(Path.Combine(path, "active.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        try { File.Delete(Path.Combine(path, "library.json.tmp")); }
        catch { lease.Dispose(); throw; }
        return lease;
    }

    public static void RemoveIndex(string path)
    {
        string index = Path.Combine(path, "index");
        if (!Directory.Exists(index)) return;
        CheckDirectory(index);
        foreach (string suffix in new[] { "", "-shm", "-wal", "-journal" })
            File.Delete(Path.Combine(index, "personal.sqlite3" + suffix));
        Directory.Delete(index);
    }

    public void Forget(Entry entry)
    {
        using (Acquire(entry)) {
            RemoveIndex(entry.DirectoryPath);
            File.Delete(Path.Combine(entry.DirectoryPath, "library.json"));
        }
        Directory.Delete(entry.DirectoryPath);
    }
}
