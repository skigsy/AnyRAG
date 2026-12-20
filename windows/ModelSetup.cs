using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

public sealed partial class FirstSearch
{
    const string ModelName = "Qwen3-4B-Q4_K_M.gguf";
    const string ModelUrl = "https://huggingface.co/Qwen/Qwen3-4B-GGUF/resolve/bc640142c66e1fdd12af0bd68f40445458f3869b/" + ModelName + "?download=true";
    const string ModelHash = "7485FE6F11AF29433BC51CAB58009521F205840F5B4AE3A32FA7F92E8534FDF5";
    const long ModelSize = 2497280256;
    const string RuntimeUrl = "https://github.com/ggml-org/llama.cpp/releases/download/b13075/";
    const string CpuHash = "F4F91398056D28D5259419F683599221972BB3CA5DC062109CCCB3E6B003D93B";
    const string GpuHash = "0718320B14F690A9C4EFC7AAE168EB72C3032860AC6B59B550A7A059C520B7BE";
    string Cache => Path.Combine(root, "Models");
    string ModelFile => Path.Combine(Cache, ModelName);
    string RuntimeFile => "llama-b13075-bin-win-" + (Gpu ? "vulkan" : "cpu") + "-x64.zip";
    bool Gpu => hasGpu && Get<CheckBox>("CpuOnly").IsChecked != true;
    bool hasGpu, needsRepair, allowDownload;
    long ram;
    CancellationTokenSource installing;
    Process owned;
    string ownedKey, runtime;
    int ownedPort;
    FileStream modelLease;

    void BindSetup()
    {
        ActionButton("Install").Click += (s,e) => {
            if (owned == null) Install();
            else { Disconnect(); DescribeSetup(); }
        };
        ActionButton("CancelInstall").Click += (s,e) => installing?.Cancel();
        Get<CheckBox>("CpuOnly").Checked += (s,e) => DescribeSetup();
        Get<CheckBox>("CpuOnly").Unchecked += (s,e) => DescribeSetup();
        Get<Expander>("Manual").Expanded += (s,e) => {
            if (owned != null) { Disconnect(); DescribeSetup(); }
        };
    }

    static bool DetectGpu()
    {
        try {
            using (var search = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
            using (var cards = search.Get())
                foreach (var card in cards) {
                    string name = (card["Name"] as string ?? "").ToUpperInvariant();
                    if (name.Contains("NVIDIA") || name.Contains("RADEON RX") || name.Contains("INTEL(R) ARC")) return true;
                }
        } catch (Exception) { }
        return false;
    }

    [DllImport("kernel32.dll")]
    static extern bool GetPhysicallyInstalledSystemMemory(out ulong kilobytes);

    void DescribeSetup()
    {
        if (ram == 0) {
            ulong kb;
            if (GetPhysicallyInstalledSystemMemory(out kb)) ram = (long)kb / 1048576;
            hasGpu = DetectGpu();
        }
        bool ready = !needsRepair && File.Exists(ModelFile) && File.Exists(Path.Combine(Cache, RuntimeFile));
        Show("CpuOnly", hasGpu && owned == null);
        Label("Machine").Text = (ram == 0 ? "" : ram + " GB RAM   ·   ") +
            Environment.ProcessorCount + " logical cores   ·   " + (Gpu ? "Vulkan graphics" : "CPU");
        Label("Package").Text = owned != null ? "Qwen3-4B is running locally. Going Home stops it." :
            (ready ? "Check the saved files and start Qwen3-4B offline." :
            "Qwen3-4B from Hugging Face and llama.cpp from GitHub. Up to 2.54 GB. Files stay on this PC.") +
            (ram > 0 && ram < 8 ? " Low memory. Close other apps first." : "");
        ActionButton("Install").Content = owned != null ? "Stop local model" : ready ? "Start local model" : needsRepair ? "Repair and start" : "Download and start";
        allowDownload = !ready;
    }

    void Report(string status, double percent = -1)
    {
        Label("InstallStatus").Text = status;
        var bar = Get<ProgressBar>("Progress");
        bar.IsIndeterminate = percent < 0;
        if (percent >= 0) bar.Value = percent;
    }

    static bool Valid(string path, long length, string expected, CancellationToken token)
    {
        if (!File.Exists(path)) return false;
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException();
        using (var file = File.OpenRead(path))
        using (var sha = SHA256.Create()) {
            if (file.Length != length) return false;
            var block = new byte[1024 * 1024];
            int read;
            while ((read = file.Read(block, 0, block.Length)) != 0) {
                token.ThrowIfCancellationRequested();
                sha.TransformBlock(block, 0, read, null, 0);
            }
            sha.TransformFinalBlock(block, 0, 0);
            return BitConverter.ToString(sha.Hash).Replace("-", "") == expected;
        }
    }

    async Task Fetch(string name, string path, string url, long size, string hash, CancellationToken token)
    {
        Report("Verifying " + name + "…");
        if (await Task.Run(() => Valid(path, size, hash, token))) return;
        if (!allowDownload) {
            needsRepair = true;
            throw new InvalidOperationException("Saved files failed verification. Choose Repair and start to download replacements.");
        }
        if (new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace < size + 250000000)
            throw new InvalidOperationException("Free up at least 3 GB of disk space, then try again.");
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
        try {
            using (var client = new HttpClient(new HttpClientHandler { UseCookies = false }) { Timeout = TimeSpan.FromSeconds(45) }) {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("AnyRAG/1.8");
                long done = 0;
                for (int attempt = 0; done < size; attempt++) {
                    token.ThrowIfCancellationRequested();
                    Report("Downloading " + name + "…", done * 100.0 / size);
                    try {
                        using (var call = new HttpRequestMessage(HttpMethod.Get, url)) {
                            if (done > 0) call.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(done, null);
                            using (var response = await client.SendAsync(call, HttpCompletionOption.ResponseHeadersRead, token)) {
                                response.EnsureSuccessStatusCode();
                                if (response.RequestMessage.RequestUri.Scheme != "https") throw new IOException();
                                if (response.StatusCode == HttpStatusCode.OK) done = 0;
                                else if (response.Content.Headers.ContentRange?.From != done) throw new IOException();
                                using (var stream = await response.Content.ReadAsStreamAsync())
                                using (var output = new FileStream(temp, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None, 65536, true))
                                using (token.Register(() => stream.Dispose())) {
                                    output.SetLength(done);
                                    output.Position = done;
                                    var buffer = new byte[131072];
                                    long shown = -1;
                                    while (done < size) {
                                        int read = await stream.ReadAsync(buffer, 0, buffer.Length, token);
                                        if (read == 0 || done + read > size) throw new IOException();
                                        await output.WriteAsync(buffer, 0, read, token);
                                        done += read;
                                        if (done / 1000000 != shown) {
                                            shown = done / 1000000;
                                            Report(name + "   ·   " + shown + " / " + (size / 1000000) + " MB", done * 100.0 / size);
                                        }
                                    }
                                }
                            }
                        }
                    } catch (Exception) when (attempt < 4 && !token.IsCancellationRequested) {
                        await Task.Delay((attempt + 1) * 900, token);
                    }
                }
            }
            Report("Checking the " + name + " download…");
            if (!await Task.Run(() => Valid(temp, size, hash, token)))
                throw new InvalidOperationException("The download failed its integrity check. Try again.");
            token.ThrowIfCancellationRequested();
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        } finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    void Install()
    {
        Work("", "Setup failed. Check your connection and free space, then try again.", async () => {
            Disconnect();
            Get<Expander>("Manual").IsExpanded = false;
            installing = new CancellationTokenSource();
            var token = installing.Token;
            Show("Installing", true);
            ActionButton("CancelInstall").BringIntoView();
            string failure = "Couldn’t download the files. Check your connection and write access, then try again.";
            try {
                Directory.CreateDirectory(Cache);
                if (!LocalFolder(Cache)) throw new IOException();
                string archive = Path.Combine(Cache, RuntimeFile);
                int archiveSize = Gpu ? 38723506 : 25641680;
                string archiveDigest = Gpu ? GpuHash : CpuHash;
                await Fetch("llama.cpp", archive, RuntimeUrl + RuntimeFile, archiveSize, archiveDigest, token);
                await Fetch("Qwen3-4B", ModelFile, ModelUrl, ModelSize, ModelHash, token);
                token.ThrowIfCancellationRequested();
                needsRepair = false;
                failure = "Couldn’t start the model. Close other apps and try again" + (Gpu ? " with Use CPU only." : ".");
                Report("Starting Qwen3-4B…");
                runtime = Path.Combine(Cache, "run-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(runtime);
                using (var input = File.OpenRead(archive))
                using (var zip = new ZipArchive(input, ZipArchiveMode.Read)) {
                    // Hold a read lease from the final digest check through extraction.
                    if (!await Task.Run(() => Valid(archive, archiveSize, archiveDigest, token))) throw new InvalidDataException();
                    foreach (var entry in zip.Entries) {
                        if (entry.Name != "llama-server.exe" && !entry.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
                        if (entry.Name != Path.GetFileName(entry.FullName) || entry.Name.Contains(":")) throw new InvalidDataException();
                        using (var source = entry.Open())
                        using (var dest = File.Open(Path.Combine(runtime, entry.Name), FileMode.CreateNew))
                            await source.CopyToAsync(dest, 81920, token);
                    }
                }
                modelLease = File.OpenRead(ModelFile);
                LaunchOwned();
                for (int retry = 0; ; retry++) {
                    await Task.Delay(500, token);
                    if (owned.HasExited || retry == 180) throw new IOException();
                    try {
                        var list = await LocalRequest<ModelList>();
                        if (list.data.Any(m => m.id == "Qwen3-4B")) break;
                    } catch (HttpRequestException) { }
                }
                Models.Items.Add("Qwen3-4B");
                Models.SelectedIndex = 0;
                ActionButton("ChatToggle").Content = IconLabel("Local model", "IconDot", true, "LiveDot");
                Show("Setup", false);
            } catch (Exception error) {
                StopOwned();
                Label("Message").Text = token.IsCancellationRequested ? "Setup cancelled. Search still works." :
                    error is InvalidOperationException ? error.Message : failure;
            } finally {
                Show("Installing", false);
                installing.Dispose();
                installing = null;
                DescribeSetup();
            }
        });
    }

    // This app is x64 only. The job closes its own child even if the window crashes.
    [StructLayout(LayoutKind.Sequential)]
    struct JobLimits {
        public long ProcessTime, JobTime;
        public uint Flags;
        public UIntPtr MinSet, MaxSet;
        public uint Active;
        public UIntPtr Affinity;
        public uint Priority, Scheduling;
        public ulong Reads, Writes, Other, ReadBytes, WriteBytes, OtherBytes;
        public UIntPtr ProcessMemory, JobMemory, PeakProcess, PeakJob;
    }
    [DllImport("kernel32.dll")] static extern IntPtr CreateJobObject(IntPtr attributes, string name);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int type, ref JobLimits limits, int size);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    IntPtr ownedJob;

    void LaunchOwned()
    {
        var socket = new TcpListener(IPAddress.Loopback, 0);
        try { socket.Start(); ownedPort = ((IPEndPoint)socket.LocalEndpoint).Port; }
        finally { socket.Stop(); }
        ownedKey = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        var info = new ProcessStartInfo(Path.Combine(runtime, "llama-server.exe"),
            "--offline --no-ui --no-slots --log-disable --host 127.0.0.1 --port " + ownedPort +
            " --model " + Quote(ModelFile) + " --alias Qwen3-4B --reasoning off --ctx-size 8192 --parallel 1" +
            " --threads " + Math.Min(12, Math.Max(1, Environment.ProcessorCount / 2)) +
            " --n-gpu-layers " + (Gpu ? "auto" : "0")) {
            WorkingDirectory = runtime, UseShellExecute = false, CreateNoWindow = true
        };
        foreach (var name in info.EnvironmentVariables.Keys.Cast<string>().ToArray())
            if (name.StartsWith("LLAMA_", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("GGML_", StringComparison.OrdinalIgnoreCase)) info.EnvironmentVariables.Remove(name);
        info.EnvironmentVariables["LLAMA_API_KEY"] = ownedKey;
        ownedJob = CreateJobObject(IntPtr.Zero, null);
        var limits = new JobLimits { Flags = 0x2000 }; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        if (ownedJob == IntPtr.Zero || !SetInformationJobObject(ownedJob, 9, ref limits, Marshal.SizeOf(limits)))
            throw new IOException();
        owned = Process.Start(info);
        if (!AssignProcessToJobObject(ownedJob, owned.Handle)) throw new IOException();
    }

    void StopOwned()
    {
        if (owned != null) {
            try { if (!owned.HasExited) owned.Kill(); owned.WaitForExit(4000); }
            catch (System.ComponentModel.Win32Exception) { }
            catch (InvalidOperationException) { }
            finally { owned.Dispose(); owned = null; ownedKey = null; }
        }
        if (ownedJob != IntPtr.Zero) { CloseHandle(ownedJob); ownedJob = IntPtr.Zero; }
        modelLease?.Dispose();
        modelLease = null;
        if (runtime != null) {
            try {
                foreach (string file in Directory.GetFiles(runtime)) File.Delete(file);
                Directory.Delete(runtime);
            } catch (IOException) { }
              catch (UnauthorizedAccessException) { }
            runtime = null;
        }
    }
}
