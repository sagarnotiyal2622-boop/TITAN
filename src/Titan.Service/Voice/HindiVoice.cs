using System.Diagnostics;
using System.Text;
using SherpaOnnx;
using Titan.Core;
using Titan.Core.Store;

namespace Titan.Voice;

/// <summary>Optional per-user Piper voice. No dependency on the Windows dictation toolbar.</summary>
public sealed class HindiVoice(Settings settings) : ITalk, IDisposable
{
    const string Folder = "vits-piper-hi_IN-rohan-medium-int8";
    const string Model = "hi_IN-rohan-medium.onnx";
    readonly System.Collections.Concurrent.ConcurrentDictionary<(string, float), float[]> _quick = new();
    // Cache only fixed public responses. Personal conversations never become cached audio.
    static readonly string[] Common = ["हेलो सर, बोलिए।", "जी, बोलिए।", "यूट्यूब खोल रहा हूँ।", "हाँ, मैं सुन रहा हूँ।"];
    public async Task Warm()
    {
        if (!Available) return;
        foreach (var t in Common)
            await foreach (var _ in Speak(t, "hi", default)) { }
    }

    readonly object _gate = new();
    OfflineTts? _tts;
    static readonly string Phonemizer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Titan", "tools", "espeak-ng", "espeak-ng.exe");
    bool _disposed;
    long _used;
    public string Id => "piper-hi";
    static string DirectoryPath
    {
        get
        {
            var path = Where.Audio(Path.Combine(Folder, Model));
            return File.Exists(path) ? Path.GetDirectoryName(path)! : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Titan", "models", "audio", Folder);
        }
    }
    public bool Available => File.Exists(Path.Combine(DirectoryPath, Model))
        && File.Exists(Path.Combine(DirectoryPath, "tokens.txt"))
        && Directory.Exists(Path.Combine(DirectoryPath, "espeak-ng-data"))
        && File.Exists(Phonemizer);

    static OfflineTts Load()
    {
        var path = DirectoryPath;
        var config = new OfflineTtsConfig();
        var model = config.Model;
        model.Vits.Model = Path.Combine(path, Model);
        model.Vits.Tokens = Path.Combine(path, "tokens.txt");
        model.NumThreads = 2;
        model.Provider = "cpu";
        config.Model = model;
        config.MaxNumSentences = 1;
        return new(config);
    }

    // Keep spoken text out of command-line arguments. Only phonemes are returned, no playback.
    static async Task<string> Phones(string text, CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        var info = new ProcessStartInfo(Phonemizer)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(Phonemizer)!,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8,
            ArgumentList = { "--path=" + DirectoryPath, "-b", "1", "-q", "--ipa", "-v", "hi", "--stdin" }
        };
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Hindi pronunciation could not start.");
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(limit.Token);
            var errors = process.StandardError.ReadToEndAsync(limit.Token);
            await process.StandardInput.WriteLineAsync(text.AsMemory(), limit.Token);
            process.StandardInput.Close();
            await process.WaitForExitAsync(limit.Token);
            await errors;
            var phones = (await output).Trim().ReplaceLineEndings(", ");
            if (process.ExitCode != 0 || phones.Length == 0) throw new InvalidOperationException("Missing Hindi pronunciation.");
            return phones + (text.EndsWith('?') ? "?" : ".");
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("Hindi pronunciation timed out.");
        }
        finally { if (!process.HasExited) process.Kill(); }
    }

    float[] Make(string text, float speed, CancellationToken token)
    {
        lock (_gate)
        {
            token.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(_disposed, this);
            _tts ??= Load();
            var audio = _tts.GenerateWithConfig("", new OfflineTtsGenerationConfig
            {
                Sid = 0, Speed = speed, PhonemeCodepoints = [[.. text.Select(ch => (int)ch)]]
            }, null);
            _used = Environment.TickCount64;
            if (audio.Samples is not { Length: > 0 } samples || audio.SampleRate <= 0)
                throw new InvalidOperationException("Hindi synthesis returned no sound.");
            return Wav.Resample(samples, audio.SampleRate, Speaker.Rate);
        }
    }

    public async IAsyncEnumerable<float[]> Speak(string text, string lang,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken c)
    {
        var speed = (float)Math.Clamp(settings.Number("voice.speed", 1) * .90, .5, 2);
        foreach (var sentence in Phonemes.Split(text))
        {
            if (string.IsNullOrWhiteSpace(sentence)) continue;
            if (_quick.TryGetValue((sentence, speed), out var cached)) { yield return cached; continue; }
            var phones = await Phones(sentence, c);
            var sound = await Task.Run(() => Make(phones, speed, c), c);
            if (Common.Contains(sentence) && _quick.Count < 24) _quick.TryAdd((sentence, speed), sound);
            c.ThrowIfCancellationRequested();
            yield return sound;
        }
    }

    public void Trim(TimeSpan idle)
    {
        if (!Monitor.TryEnter(_gate)) return;
        try
        {
            if (_tts != null && Environment.TickCount64 - _used >= idle.TotalMilliseconds)
            {
                _tts.Dispose();
                _tts = null;
            }
        }
        finally { Monitor.Exit(_gate); }
    }
    public void Dispose() { lock (_gate) { _disposed = true; _tts?.Dispose(); _tts = null; } }
}
