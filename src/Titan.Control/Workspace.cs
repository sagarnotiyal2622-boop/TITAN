using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Titan.Core;
using static Titan.Control.Kit;

namespace Titan.Control;

sealed partial class Window_
{
    async Task Chats()
    {
        Put(Do("Clear conversations",async ()=>{if(MessageBox.Show(this,"Clear all chat and voice turns? Memories and action logs are separate.","History",MessageBoxButton.YesNo)==MessageBoxResult.Yes){await Call("turns.clear");await Go("History");}}));
        var chats = await Call("conversation.history");
        var list = new StackPanel();
        var search = new TextBox { FontSize = 17, Padding = new(10, 7, 10, 7), Background = Ground, Foreground = Ice, CaretBrush = Ice };
        void Filter()
        {
            list.Children.Clear();
            foreach (var entry in chats.EnumerateArray())
            {
                var t = Regex.Replace(entry.Str("text") ?? "", @"\b(?:AIza|AQ\.|sk-)[\w.-]{10,}", "[private key]");
                if (!t.Contains(search.Text, StringComparison.OrdinalIgnoreCase)) continue;
                var self = entry.Str("who") == "owner";
                var from = self ? entry.Str("source") == "voice" ? "You · microphone" : "You · typed" : "TITAN";
                list.Children.Add(Row(t, $"{from}   ·   {When(entry,"at")}", null, self ? Signal : Ice));
            }
            if (list.Children.Count == 0) list.Children.Add(Text("No matching messages.", 16, Mist).Gap(t: 20));
        }
        search.TextChanged += (_, _) => Filter();
        Put(Head("History"), Row("Search the last 100 messages", "Compare what TITAN heard with the answer it gave.", Side(Do("Refresh", () => Go("History")), Do("Actions", () => Go("Actions")))), search, list);
        Filter();
    }

    async Task ApiKeys()
    {
        var ai = await Call("ai");
        Put(Head("API keys"), Text("Keys are encrypted for this Windows account. A blank field leaves the saved key unchanged.", 15, Mist),
            Row("Response timeout", "Seconds to wait for a normal online reply.", Pick("Seconds", [("8","8 s"),("15","15 s"),("30","30 s")], V("cloud.timeout","15"), Keep("cloud.timeout"))),
            Row("Provider and model", "Choose the active service or review request limits.", Side(Do("AI settings", () => Go("AI")), Do("Usage", () => Go("Usage")))));
        foreach (var p in ai.GetProperty("providers").EnumerateArray())
        {
            string id = p.Str("id")!;
            var key = id == "gemini" ? id : "ai." + id;
            var input = Secret(key, () => Go("API"));
            Put(Row(p.Str("name") ?? id, (p.Bool("key") == true ? "Key saved. " : "") + "Paste and press Enter to save.",
                p.Str("keyPage") is { Length: > 0 } page ? Side(input, Link("Get key", page)) : input));
        }
    }

    static bool ValidSite(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) &&
        u.Scheme == "https" && u.HostNameType == UriHostNameType.Dns && !u.IsLoopback &&
        u.UserInfo == "" && u.Query == "" && u.Fragment == "" && u.IsDefaultPort;

    void AccountLinks()
    {
        Put(Head("Add account"), Text("Sign in on the provider’s own website. Browser shortcuts use your browser session. To give TITAN access, use the connected services below.", 15, Mist),
            Row("Google · Gmail · YouTube", "Add or switch accounts in your browser.", Side(Link("Google", "https://accounts.google.com/AddSession"), Link("Gmail","https://mail.google.com/"), Link("YouTube","https://www.youtube.com/account"))),
            Row("Messaging & shopping", "Link your phone in WhatsApp Web or open a shopping account.", Side(Do("WhatsApp", async () => { await Call("ask", new {text="connect whatsapp",speak=false}); }), Do("Amazon", async () => { await Call("ask", new {text="connect amazon",speak=false}); }), Do("Swiggy", async () => { await Call("ask", new {text="connect swiggy",speak=false}); }))));
        const string key = "account.shortcuts";
        var sites = V(key, "").Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(ValidSite).Distinct().ToList();
        foreach (var site in sites)
            Put(Row(new Uri(site).Host, site, Side(Link("Open", site), Do("Remove", async () =>
            {
                sites.Remove(site);
                await Keep(key)(string.Join('\n', sites));
                await Go("Connections");
            }, Mist))));
        Put(Row("Add another website", "Enter a public HTTPS address without passwords or sign-in tokens. Press Enter.", Field("Website URL", "", async input =>
        {
            var url = input.Trim();
            if (!ValidSite(url)) throw new ArgumentException("Use a public address such as https://example.com without a query or credentials.");
            sites.Add(new Uri(url).AbsoluteUri);
            await Keep(key)(string.Join('\n', sites.Distinct()));
            await Go("Connections");
        }, 300)));
    }

    Task Studio()
    {
        Put(Row("Video for voice edits", "Choose a source, then say “कैपकट के लिए 15 सेकंड की क्लिप बनाओ” or “वीडियो म्यूट करो”. Import the new copy in CapCut.", Do("Choose video", async () => {
            var picker=new OpenFileDialog {Filter="Video|*.mp4;*.mov;*.mkv;*.webm"};
            if(picker.ShowDialog(this)==true) await Keep("video.source")(picker.FileName);
        })));
        Put(Head("Studio"), Text("Choose a file and export a separate copy. The source stays unchanged. Processing happens on this PC.", 16, Mist));
        foreach (var (title, filter, video) in new[]
        {
            ("Photo · brighten", "eq=brightness=0.04:contrast=1.06:saturation=1.08", false),
            ("Photo · black and white", "hue=s=0", false),
            ("Photo · square crop", "crop=min(iw\\,ih):min(iw\\,ih)", false),
            ("Video · first 30 seconds", "trim=duration=30,setpts=PTS-STARTPTS", true),
            ("Video · portrait crop", "crop=trunc(min(iw\\,ih*9/16)/2)*2:trunc(min(ih\\,iw*16/9)/2)*2,scale=720:1280", true),
            ("Video · remove sound", "null", true)
        })
            Put(Row(title, video ? "MP4 · H.264" : "PNG", Do("Choose file", () => ExportCopy(filter, video))));
        return Task.CompletedTask;
    }

    async Task ExportCopy(string filter, bool video)
    {
        var ffmpeg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Titan", "tools", "media", "ffmpeg.exe");
        if (!File.Exists(ffmpeg)) throw new FileNotFoundException("FFmpeg is missing from TITAN tools.");
        var dialog = new OpenFileDialog { Filter = video ? "Video|*.mp4;*.mov;*.mkv;*.webm" : "Photo|*.jpg;*.jpeg;*.png;*.webp" };
        if (dialog.ShowDialog(this) != true) return;
        var src = dialog.FileName;
        var dest = Path.Combine(Path.GetDirectoryName(src)!, $"{Path.GetFileNameWithoutExtension(src)} - TITAN {DateTime.Now:yyyyMMdd-HHmmss-fff}." + (video ? "mp4" : "png"));
        var config = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
        void Args(params string[] values) { foreach (var value in values) config.ArgumentList.Add(value); }
        Args("-v", "error", "-nostdin", "-n", "-protocol_whitelist", "file", "-i", src, "-map", "0:v:0", "-vf", filter);
        if (video)
        {
            Args("-c:v", "libx264", "-pix_fmt", "yuv420p", "-preset", "veryfast");
            if (filter == "null") Args("-an"); else Args("-map", "0:a?", "-c:a", "aac");
            if (filter.StartsWith("trim", StringComparison.Ordinal)) Args("-t", "30");
        }
        else Args("-frames:v","1");
        Args(dest);
        Say?.Invoke("Exporting a new copy…");
        using var job = Process.Start(config) ?? throw new IOException("Could not start the editor.");
        var log = job.StandardError.ReadToEndAsync();
        await job.WaitForExitAsync();
        await log;
        Say?.Invoke(job.ExitCode == 0 && File.Exists(dest) ? $"Saved {dest}" : "Export failed. Check the file format and free disk space.");
    }
}
