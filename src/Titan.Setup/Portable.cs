// The portable application and the regular installer share the exact same payload.
// Each build expands once under the current user's profile. Profiles and API keys
// live outside this directory and are never part of the executable.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("TITAN")]
[assembly: AssemblyProduct("TITAN")]
[assembly: AssemblyVersion("0.9.0.0")]
[assembly: AssemblyFileVersion("0.9.0.0")]

static class TitanDesktop
{
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            var self = Assembly.GetExecutingAssembly();
            var id = self.ManifestModule.ModuleVersionId.ToString("N");
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Titan", "runtime", id);
            var exe = Path.Combine(root, "app", "TitanSpatial.exe");
            var marker = Path.Combine(root, ".complete");
            using (var gate = new Mutex(false, @"Local\TitanPortable-" + id))
            {
                try { gate.WaitOne(); } catch (AbandonedMutexException) { }
                try
                {
                    if (!File.Exists(marker) || !File.Exists(exe) || !File.Exists(Path.Combine(root, "app", "TitanCore.exe")))
                    {
                        Directory.CreateDirectory(root);
                        using (var stream = self.GetManifestResourceStream("payload.zip"))
                        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                        {
                            foreach (var entry in archive.Entries)
                            {
                                if (entry.Name.Length == 0 || entry.FullName == "Uninstall.exe") continue;
                                var path = Path.GetFullPath(Path.Combine(root, entry.FullName));
                                if (!path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid file path.");
                                Directory.CreateDirectory(Path.GetDirectoryName(path));
                                entry.ExtractToFile(path, true);
                            }
                        }
                        File.WriteAllText(marker, id);
                    }
                }
                finally { gate.ReleaseMutex(); }
            }
            var options = new[] { "--quiet-start", "--mute", "--unseen", "--rest" }.Where(flag => args.Contains(flag));
            Process.Start(new ProcessStartInfo(exe, string.Join(" ", options)) {
                WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false
            }).Dispose();
            return 0;
        }
        catch (Exception e)
        {
            if (!args.Contains("--unseen")) MessageBox.Show(e.Message, "TITAN", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
