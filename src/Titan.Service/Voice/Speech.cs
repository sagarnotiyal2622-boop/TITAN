using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Titan.Core;
using Titan.Core.Store;
using Titan.Service;
using SherpaOnnx;

namespace Titan.Voice;

static class Where
{
    public static string Audio(string f) => Near(Path.Combine("audio", f));
    /// <summary>The small models come with the program. A copy in the models folder is used first.</summary>
    internal static string Near(string f) { var own = Path.Combine(Paths.Models, f); if (File.Exists(own)) return own; var with = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "models", f)); return File.Exists(with) ? with : own; }
    public static string Kws(string f) => Near(Path.Combine("audio", "sherpa-onnx-kws-zipformer-gigaspeech-3.3M-2024-01-01", f));
    public static string Kokoro(string f) => Path.Combine(Paths.Models, "audio", "kokoro-multi-lang-v1_0", f);
}

/// <summary>Cleans, finds and cuts out speech. Runs on one thread, on 32 ms frames.</summary>
public sealed class Ears : IDisposable
{
    readonly VoiceActivityDetector _vad; readonly OnlineSpeechDenoiser? _clean; KeywordSpotter? _spot; OnlineStream? _wake; bool _was; readonly List<float> _keep = []; int _hot, _quiet; readonly float _pause; readonly List<float> _past = []; int _from = -1;
    /// <summary>Started: speech is certain. Paused: a short gap, worth starting recognition on. Resumed: the gap wasn't the end. Finished: the turn is over.</summary>
    public event Action? Started; public event Action<float[]>? Paused; public event Action? Resumed; public event Action<float[]>? Finished; public event Action? Woken; public bool Wake { get; private set; }

    /// <param name="pause">Silence that ends a turn. Shorter feels quicker but cuts people off.</param>
    public Ears(bool denoise, float pause = .55f)
    {
        var v = new VadModelConfig { SampleRate = Mic.Rate, NumThreads = 1 }; v.SileroVad.Model = Where.Audio("silero_vad.onnx"); v.SileroVad.Threshold = .5f; v.SileroVad.MinSilenceDuration = .22f; _pause = pause; v.SileroVad.MinSpeechDuration = .1f; v.SileroVad.MaxSpeechDuration = 25; v.SileroVad.WindowSize = Mic.Frame; _vad = new(v, 40);
        if (denoise) { var d = new OnlineSpeechDenoiserConfig(); d.Model.Gtcrn.Model = Where.Audio("gtcrn_simple.onnx"); d.Model.NumThreads = 1; _clean = new(d); }
    }

    /// <summary>How readily the name is heard: more boost or a lower threshold wakes more easily, and more often by mistake. Set from the bench in tests/Titan.VoiceLab.</summary>
    public static float Boost = 2.0f, Sure = .18f;
    public static int Trailing = 3;

    public void EnableWake(bool on)
    {
        Wake = on; if (!on || _spot != null) return;
        var c = new KeywordSpotterConfig { MaxActivePaths = 4, NumTrailingBlanks = Trailing, KeywordsScore = Boost, KeywordsThreshold = Sure }; c.FeatConfig.SampleRate = Mic.Rate; c.FeatConfig.FeatureDim = 80; c.ModelConfig.Transducer.Encoder = Where.Kws("encoder-epoch-12-avg-2-chunk-16-left-64.int8.onnx"); c.ModelConfig.Transducer.Decoder = Where.Kws("decoder-epoch-12-avg-2-chunk-16-left-64.onnx"); c.ModelConfig.Transducer.Joiner = Where.Kws("joiner-epoch-12-avg-2-chunk-16-left-64.int8.onnx"); c.ModelConfig.Tokens = Where.Kws("tokens.txt"); c.ModelConfig.NumThreads = 1;
        // The library reads the names once, from a file (handed over in memory they lose their accents), so the file is this moment's own.
        var file = Path.Combine(Path.GetTempPath(), $"titan-names-{Guid.NewGuid():n}.txt"); File.WriteAllText(file, Names(), new UTF8Encoding(false)); c.KeywordsFile = file;
        try { _spot = new(c); _wake = _spot.CreateStream(); } finally { try { File.Delete(file); } catch (IOException) { } }
    }
    /// <summary>Spellings of the name in the spotter's own word pieces, covering how people say it.</summary>
    static string Names()
    {
        var known = File.ReadLines(Where.Kws("tokens.txt")).Select(l => l.Split(' ')[0]).ToHashSet();
        // GigaSpeech BPE segmentation of TITAN and HEY TITAN, including common phonetic splits.
        string[] names = ["▁T IT AN", "▁T I T AN", "▁T IT EN", "▁T IT ON", "▁T IGHT EN"];
        var phrases = names.SelectMany(n => new[] { n, "▁HE Y " + n })
            .Where(s => s.Split(' ').All(known.Contains))
            .Select(s => s + " @TITAN");
        return string.Join('\n', phrases);
    }

    public void Hear(float[] frame)
    {
        if (_clean != null) { _keep.AddRange(_clean.Run(frame, Mic.Rate).Samples ?? []); if (_keep.Count < Mic.Frame) return; frame = [.. _keep.Take(Mic.Frame)]; _keep.RemoveRange(0, Mic.Frame); }
        if (Wake && _spot != null && _wake != null)
        {
            _wake.AcceptWaveform(Mic.Rate, frame);
            while (_spot.IsReady(_wake)) { _spot.Decode(_wake); if (_spot.GetResult(_wake).Keyword.Length > 0) { _spot.Reset(_wake); Woken?.Invoke(); } }
        }
        _vad.AcceptWaveform(frame); while (!_vad.IsEmpty()) _vad.Pop(); var now = _vad.IsSpeechDetected(); _past.AddRange(frame);
        if (now && !_was) { if (_from < 0) _from = Math.Max(0, _past.Count - Mic.Rate * 55 / 100); else if (_quiet > 0) Resumed?.Invoke(); _quiet = 0; } // the detector needs a moment, so reach back for the first word
        _hot = now ? _hot + 1 : 0; if (_hot == 1) Started?.Invoke();
        if (!now && _was) { _quiet = Mic.Rate * 22 / 100; Paused?.Invoke(Cut()); } else if (!now && _from >= 0) _quiet += frame.Length;
        if (_from >= 0 && (!now && _quiet >= _pause * Mic.Rate || _past.Count - _from > Mic.Rate * 28)) { var s = Cut(); _from = -1; _quiet = 0; _past.Clear(); Finished?.Invoke(s); }
        if (_from < 0 && _past.Count > Mic.Rate * 2) _past.RemoveRange(0, _past.Count - Mic.Rate); _was = now;
    }
    float[] Cut() => [.. _past.Skip(_from).SkipLast(Math.Max(0, _quiet - Mic.Rate * 15 / 100))];
    public void Reset() { _vad.Reset(); _hot = _quiet = 0; _was = false; _from = -1; _keep.Clear(); _past.Clear(); }
    public bool Hearing => _was;
    public void Dispose() { _vad.Dispose(); _clean?.Dispose(); _wake?.Dispose(); _spot?.Dispose(); }
}

public sealed record Heard(string Text, string Lang, double Ms);

/// <summary>Whisper on the local CPU or GPU, as a small server that starts with listening and leaves after a while.</summary>
public sealed class Whisper(Settings settings) : IDisposable
{
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(120) }; readonly SemaphoreSlim _gate = new(1); Process? _p; int _port; long _used;
    static string Exe => Where.Near(Path.Combine("bin", "whisper", "Release", "whisper-server.exe"));
    static string Model
    {
        get
        {
            const string folder = "asr";
            foreach (var name in new[] { "ggml-large-v3-turbo-q5_0.bin", "ggml-small-q5_1.bin", "ggml-base.bin", "ggml-tiny-q5_1.bin" })
            {
                var path = Where.Near(Path.Combine(folder, name));
                if (File.Exists(path)) return path;
            }
            return "";
        }
    }
    readonly AcceleratedSpeech _gpu = new(settings);
    public static bool Installed => File.Exists(Exe) && File.Exists(Model);
    public bool Running => _p is { HasExited: false } || _gpu.Running;
    public bool Accelerated => _gpu.Running;
    public async Task Prepare(CancellationToken c = default)
    {
        if (!_gpu.Enabled) { await Ready(c); return; }
        if (_gpu.Running) return;
        _used = Environment.TickCount64;
        if (await _gpu.Read(new float[Mic.Rate], Model, "hi", "", c) == null) await Ready(c);
    }
    // Names the model would otherwise mishear. It is a hint to the recogniser, nothing more.
    string Hint => "TITAN, टाइटन, हिंदी, बोल सकते हो, समय, YouTube, CapCut, WhatsApp. " + settings.Get("voice.words", "");

    public async Task Ready(CancellationToken c = default)
    {
        await _gate.WaitAsync(c);
        try
        {
            _used = Environment.TickCount64; if (_p is { HasExited: false }) return; if (!Installed) throw new InvalidOperationException("The local speech recogniser isn't installed.");
            var l = new TcpListener(System.Net.IPAddress.Loopback, 0); l.Start(); _port = ((System.Net.IPEndPoint)l.LocalEndpoint).Port; l.Stop();
            var i = new ProcessStartInfo(Exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true, WorkingDirectory = Path.GetDirectoryName(Exe)! }; foreach (var a in new[] { "-m", Model, "--host", "127.0.0.1", "--port", _port.ToString(), "-l", "auto", "-fa", "-t", "4", "-bs", "1", "-bo", "1" }) i.ArgumentList.Add(a);
            // Bound CPU inference time for short microphone turns on the compact model.
            if (Model.EndsWith("q5_1.bin", StringComparison.Ordinal))
            {
                i.ArgumentList.Add("-ac");
                i.ArgumentList.Add("384");
            }
            _p = Process.Start(i)!; Leash.Hold(_p); _p.ErrorDataReceived += (_, _) => { }; _p.OutputDataReceived += (_, _) => { }; _p.BeginErrorReadLine(); _p.BeginOutputReadLine(); var w = Stopwatch.StartNew();
            while (w.Elapsed < TimeSpan.FromSeconds(120)) { if (_p.HasExited) throw new InvalidOperationException("The speech recogniser stopped while starting."); try { (await _http.GetAsync($"http://127.0.0.1:{_port}/", c)).Dispose(); if (!Model.EndsWith("q5_1.bin", StringComparison.Ordinal)) _ = await Once(new float[Mic.Rate], "en", c); Log.Info($"speech recogniser ready in {w.ElapsedMilliseconds} ms"); return; } catch (HttpRequestException) { await Task.Delay(60, c); } }
            Stop(); throw new TimeoutException("The speech recogniser took too long to start.");
        }
        finally { _gate.Release(); }
    }

    public async Task<Heard> Read(float[] s, CancellationToken c = default)
    {
        var w = Stopwatch.StartNew();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(c);
        deadline.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(s.Length / Mic.Rate * 2 + 9, 12, 60)));
        var caller = c;
        c = deadline.Token;
        try
        {
            _used = Environment.TickCount64;
            var spoken = settings.Get("voice.inputLanguage", "auto");
            async Task<(string Text, string Lang)> Decode(string language)
            {
                var prompt = language == "hi" ? "टाइटन। हेलो। यूट्यूब। गाना। समय। " : "TITAN, YouTube, CapCut. ";
                var accelerated = await _gpu.Read(s, Model, language, prompt + settings.Get("voice.words", ""), c);
                c.ThrowIfCancellationRequested();
                if (accelerated is { } result) return result;
                await Ready(c);
                return await Once(s, language, c);
            }
            var (t, l) = await Decode(spoken is "en" or "hi" ? spoken : "auto");
            // Hindi is often taken for Urdu or a neighbour; this owner speaks English, Hindi and a mix of both.
            if (l is not ("en" or "english" or "hi" or "hindi")) (t, l) = await Decode("hi");
            _used = Environment.TickCount64; return new(CommandText(t), l.StartsWith("hi") ? "hi" : "en", w.Elapsed.TotalMilliseconds);
        }
        catch (OperationCanceledException) when (!caller.IsCancellationRequested)
        {
            throw new TimeoutException("Speech recognition took too long.");
        }
    }
    /// <summary>What was said and when, for subtitles.</summary>
    public async Task<List<Titan.Service.Line>> Timed(float[] s, CancellationToken c = default)
    {
        await Ready(c); var d = await Send(s, "auto", c); var l = d.Str("detected_language") ?? d.Str("language") ?? "en"; if (l is not ("en" or "english" or "hi" or "hindi")) d = await Send(s, "hi", c); _used = Environment.TickCount64;
        if (!d.TryGetProperty("segments", out var g)) return []; var made = new List<Titan.Service.Line>();
        // A segment that doesn't begin with a space continues the word before it, so the two belong together.
        foreach (var x in g.EnumerateArray()) { var t = x.Str("text") ?? ""; if (made.Count > 0 && t.Length > 0 && !char.IsWhiteSpace(t[0])) made[^1] = made[^1] with { To = x.Num("end") ?? made[^1].To, Text = made[^1].Text + t }; else made.Add(new(x.Num("start") ?? 0, x.Num("end") ?? 0, t)); }
        return [.. made.Select(x => x with { Text = Tidy(x.Text) }).Where(x => x.Text.Length > 0)];
    }
    async Task<(string, string)> Once(float[] s, string lang, CancellationToken c)
    {
        var d = await Send(s, lang, c); return (d.Str("text") ?? "", d.Str("detected_language") ?? d.Str("language") ?? (lang == "auto" ? "en" : lang));
    }
    async Task<JsonElement> Send(float[] s, string lang, CancellationToken c)
    {
        using var f = new MultipartFormDataContent(); var b = new ByteArrayContent(Wav.Bytes(s, Mic.Rate)); b.Headers.ContentType = new MediaTypeHeaderValue("audio/wav"); f.Add(b, "file", "a.wav"); f.Add(new StringContent("verbose_json"), "response_format"); f.Add(new StringContent(lang), "language"); f.Add(new StringContent("0.0"), "temperature"); f.Add(new StringContent(Hint), "prompt");
        using var r = await _http.PostAsync($"http://127.0.0.1:{_port}/inference", f, c); r.EnsureSuccessStatusCode(); return Json.Read<JsonElement>(await r.Content.ReadAsStringAsync(c));
    }
    /// <summary>Drops the phrases Whisper invents from silence, and repairs the ways it spells the name.</summary>
    public static string CommandText(string raw)
    {
        var t = Tidy(raw);
        if (Regex.IsMatch(t, @"^(?:(?:हेलो|हैलो|हलो|hello|hi|रेलो)[,।.!? ]*)+$", RegexOptions.IgnoreCase))
            return t.Any(ch => ch >= 'ऀ' && ch <= 'ॿ') ? "हेलो" : "hello";
        // Repeated decoder output is not an instruction to repeat an action.
        if (Regex.IsMatch(t, @"^(.{2,42}?)(?:[ ,।.!]+\1){3,}[ ,।.!]*$", RegexOptions.IgnoreCase)) return "";
        if (Regex.IsMatch(t, @"^(?:आब ही|आभी|अभी|अब ही) (?:कितने|किने) बजे (?:है|हैं)[ ,.?!।]*$"))
            return "अभी कितने बजे हैं?";
        if (Regex.IsMatch(t, @"^(?:क्या |वागा )?(?:तुम |आप )?हिंदी बो़?ल? सकते (?:हो|हैं)[ ,.?!।]*$"))
            return "क्या आप हिंदी बोल सकते हैं?";
        return t;
    }

    public static string Tidy(string t)
    {
        t = Regex.Replace(t, @"\[[^\]]*\]|\([^)]*\)|♪", "").ReplaceLineEndings(" "); t = Regex.Replace(t, @"\s+", " ").Trim(); if (Regex.IsMatch(t, @"^(thank you( for watching| very much)?|thanks for watching|bye|you|\.+|please subscribe.*|subtitles by.*|धन्यवाद|सब्सक्राइब.*)[.! ।]*$", RegexOptions.IgnoreCase)) return "";
        // Limit recognition repairs to a whole language request. They cannot trigger device actions.
        t = Regex.Replace(t, @"^(?:विन्दि|विंदि|अदि)(?= (?:में )?बोल(?:ो|िए|िये)?(?: (?:सते|सकते) हो)?[।.?!]*$)", "हिंदी");
        if (Regex.IsMatch(t, @"^(?:(?:क्या|ताए) )?(?:तुम |तुं |आप |तो म)?हिंदी (?:बो|भो|बोल) (?:सते|सत्ते|सतते|सकते) (?:हो|हैं)[।.?!]*$"))
            return "क्या आप हिंदी बोल सकते हैं?";
        return Regex.Replace(t, @"(?<!\w)(?:titan|टाइटन|टायटन|टाइटेन|टाइटान)(?!\w)", "Titan", RegexOptions.IgnoreCase);
    }
    public void Trim(TimeSpan idle) { if (Running && Environment.TickCount64 - _used > idle.TotalMilliseconds) Stop(); }
    public void Stop() { _gpu.Stop(); var p = _p; _p = null; if (p is { HasExited: false }) { p.Kill(); p.WaitForExit(3000); } p?.Dispose(); }
    public void Dispose() { _gpu.Dispose(); Stop(); _http.Dispose(); }
}

public static class Wav
{
    public static byte[] Bytes(float[] s, int rate)
    {
        var m = new MemoryStream(44 + s.Length * 2); using var b = new BinaryWriter(m); b.Write("RIFF"u8); b.Write(36 + s.Length * 2); b.Write("WAVEfmt "u8); b.Write(16); b.Write((short)1); b.Write((short)1); b.Write(rate); b.Write(rate * 2); b.Write((short)2); b.Write((short)16); b.Write("data"u8); b.Write(s.Length * 2); foreach (var x in s) b.Write((short)(Math.Clamp(x, -1, 1) * 32767)); b.Flush(); return m.ToArray();
    }
    public static (float[] S, int Rate) Read(string f)
    {
        var d = File.ReadAllBytes(f); int i = 12, rate = 0, ch = 1; while (i + 8 <= d.Length) { var id = Encoding.ASCII.GetString(d, i, 4); var n = BitConverter.ToInt32(d, i + 4); if (id == "fmt ") { ch = BitConverter.ToInt16(d, i + 10); rate = BitConverter.ToInt32(d, i + 12); } if (id == "data") { n = Math.Min(n, d.Length - i - 8); var s = new float[n / 2 / ch]; for (int k = 0; k < s.Length; k++) s[k] = BitConverter.ToInt16(d, i + 8 + k * 2 * ch) / 32768f; return (s, rate); } i += 8 + n + (n & 1); }
        throw new InvalidDataException("Not a wave file.");
    }
    public static float[] Resample(float[] s, int from, int to) { if (from == to) return s; var o = new float[(long)s.Length * to / from]; for (int i = 0; i < o.Length; i++) { var x = (double)i * from / to; var k = (int)x; var f = (float)(x - k); o[i] = s[k] * (1 - f) + (k + 1 < s.Length ? s[k + 1] : 0) * f; } return o; }
}

public interface ITalk { string Id { get; } bool Available { get; } IAsyncEnumerable<float[]> Speak(string text, string lang, CancellationToken c); }

/// <summary>The offline voice: Kokoro on the processor, one sentence at a time, so it starts before it has finished.</summary>
public sealed class LocalVoice(Settings settings) : ITalk, IDisposable
{
    OfflineTts? _t; Phonemes? _p; readonly SemaphoreSlim _gate = new(1); readonly Dictionary<string, float[]> _short = []; long _used;
    public string Id => "kokoro"; public bool Available => File.Exists(Where.Kokoro("model.onnx")); public bool Loaded => _t != null;
    public Phonemes Phonemes { get { Load(); return _p!; } }
    void Load()
    {
        if (_t != null) return; _p = new(Where.Kokoro("lexicon-gb-en.txt"), Where.Kokoro("tokens.txt")); foreach (var l in settings.Get("voice.say", "").Split(['\n', ','], StringSplitOptions.RemoveEmptyEntries)) if (l.Split('=', 2) is [var a, var b]) _p.Learn(a, b);
        var c = new OfflineTtsConfig(); var k = c.Model; k.Kokoro.Model = Where.Kokoro("model.onnx"); k.Kokoro.Voices = Where.Kokoro("voices.bin"); k.Kokoro.Tokens = Where.Kokoro("tokens.txt"); k.Kokoro.Lexicon = Where.Kokoro("lexicon-gb-en.txt"); k.NumThreads = Math.Clamp(Environment.ProcessorCount / 2, 2, 4); k.Provider = "cpu"; c.Model = k; c.MaxNumSentences = 1; _t = new(c);
    }
    public async Task Warm() { await _gate.WaitAsync(); try { await Task.Run(() => { Load(); Make("ɛm.", 26); }); } finally { _gate.Release(); } }
    float[] Make(string p, int voice) { var s = _t!.GenerateWithConfig("", new OfflineTtsGenerationConfig { Sid = voice, Speed = (float)settings.Number("voice.speed", 1), PhonemeCodepoints = [[.. p.Select(x => (int)x)]] }, null).Samples ?? []; return Trimmed(s, p[^1] is ',' ? .10 : .24); }
    static float[] Trimmed(float[] s, double tail) { int a = 0, b = s.Length - 1; while (a < b && Math.Abs(s[a]) < .012f) a++; while (b > a && Math.Abs(s[b]) < .012f) b--; a = Math.Max(0, a - 360); b = Math.Min(s.Length - 1, b + 480); var o = new float[b - a + 1 + (int)(Speaker.Rate * tail)]; Array.Copy(s, a, o, 0, b - a + 1); return o; }
    public int VoiceFor(string lang) => (int)(lang is "hi" or "hinglish" ? settings.Number("voice.local.hi", 33) : settings.Number("voice.local.en", 26));

    public async IAsyncEnumerable<float[]> Speak(string text, string lang, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken c)
    {
        await _gate.WaitAsync(c);
        try
        {
            if (_t == null) await Task.Run(Load, c); var v = VoiceFor(lang); _used = Environment.TickCount64;
            foreach (var p in _p!.Read(text, lang))
            {
                c.ThrowIfCancellationRequested(); var key = v + p; if (!_short.TryGetValue(key, out var s)) { s = await Task.Run(() => Make(p, v), c); if (p.Length < 40 && _short.Count < 200) _short[key] = s; }
                yield return s;
            }
        }
        finally { _gate.Release(); }
    }
    public void Trim(TimeSpan idle) { if (_t != null && Environment.TickCount64 - _used > idle.TotalMilliseconds && _gate.Wait(0)) { try { _t.Dispose(); _t = null; } finally { _gate.Release(); } } }
    public void Dispose() => _t?.Dispose();
}

/// <summary>Windows' built-in speech. Only for emergencies, and always announced as a fallback.</summary>
public sealed class WindowsVoice : ITalk
{
    public string Id => "windows"; public bool Available => true;
    public async IAsyncEnumerable<float[]> Speak(string text, string lang, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken c)
    {
        using var s = new Windows.Media.SpeechSynthesis.SpeechSynthesizer();
        var voices = Windows.Media.SpeechSynthesis.SpeechSynthesizer.AllVoices;
        bool hindi = text.Any(ch => ch is >= 'ऀ' and <= 'ॿ');
        var voice = hindi ? voices.FirstOrDefault(v => v.Language.StartsWith("hi-", StringComparison.OrdinalIgnoreCase)) : null;
        if (voice == null && hindi) text = Phonemes.RomanizeHindi(text);
        if (voice == null && (hindi || lang == "hinglish" || lang == "hi"))
            voice = voices.FirstOrDefault(v => v.Language.Equals("en-IN", StringComparison.OrdinalIgnoreCase));
        voice ??= voices.FirstOrDefault(v => v.Language.StartsWith("en-", StringComparison.OrdinalIgnoreCase));
        if (voice != null) s.Voice = voice;
        using var o = await s.SynthesizeTextToStreamAsync(text); using var m = new MemoryStream(); await o.AsStreamForRead().CopyToAsync(m, c); var f = Path.GetTempFileName(); try { await File.WriteAllBytesAsync(f, m.ToArray(), c); var (a, r) = Wav.Read(f); yield return Wav.Resample(a, r, Speaker.Rate); } finally { File.Delete(f); }
    }
}
