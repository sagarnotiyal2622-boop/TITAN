using Titan.Core;
using System.Diagnostics;
using Titan.Voice;
using SherpaOnnx;
Console.OutputEncoding = System.Text.Encoding.UTF8;
if (args[0] == "commands")
{
    Paths.Data = Path.Combine(Path.GetTempPath(), "titan-speed-" + Guid.NewGuid().ToString("N"));
    using var kernel = new Titan.Service.Kernel(Paths.Data);
    kernel.Settings.Set("mind.cloud", "false", Origin.Owner);
    kernel.Settings.Set("voice.gpu", "true", Origin.Owner);
    kernel.Settings.Set("voice.gpuDevice", "1", Origin.Owner);
    kernel.Settings.Set("voice.inputLanguage", args.ElementAtOrDefault(1) ?? "auto", Origin.Owner);
    using var voice = new HindiVoice(kernel.Settings);
    using var asr = new Whisper(kernel.Settings);
    await asr.Prepare();
    Console.WriteLine($"GPU active {asr.Accelerated}");
    foreach (var phrase in new[] { "हेलो", "यूट्यूब खोलो", "यूट्यूब ओपन करो", "एक गाना चलाओ", "क्या तुम हिंदी बोल सकते हो?", "अभी कितने बजे हैं?" })
    {
        var clock = Stopwatch.StartNew();
        var samples = new List<float>();
        await foreach (var sound in voice.Speak(phrase, "hi", default)) samples.AddRange(sound);
        var input = Wav.Resample(samples.ToArray(), Speaker.Rate, Mic.Rate);
        var padded = new float[input.Length + Mic.Rate / 2];
        input.CopyTo(padded, Mic.Rate / 4);
        var synthesis = clock.ElapsedMilliseconds;
        if (Environment.GetEnvironmentVariable("TITAN_FIXTURES") is { } folder)
            File.WriteAllBytes(Path.Combine(folder, phrase.Replace("?", "") + ".wav"), Wav.Bytes(padded, Mic.Rate));
        var heard = await asr.Read(padded);
        Console.WriteLine($"TTS {synthesis}ms {phrase} -> {heard.Text} -> {Titan.Core.Mind.Router.Read(heard.Text)?.Name} in {heard.Ms:0} ms");
    }
    return;
}
if (args[0] == "hindi")
{
    Paths.Data = Path.Combine(Path.GetTempPath(), "titan-hindi-" + Guid.NewGuid().ToString("N"));
    using var kernel = new Titan.Service.Kernel(Paths.Data);
    kernel.Settings.Set("mind.cloud", "false", Origin.Owner);
    using var voice = new HindiVoice(kernel.Settings);
    using var asr = new Whisper(kernel.Settings);
    if (!voice.Available) throw new InvalidOperationException("Install the optional Hindi voice first.");
    var samples = new List<float>();
    await foreach (var sound in voice.Speak("क्या तुम हिंदी बोल सकते हो?", "hi", default)) samples.AddRange(sound);
    var input = Wav.Resample(samples.ToArray(), Speaker.Rate, Mic.Rate);
    var paddedInput = new float[input.Length + Mic.Rate * 3 / 4];
    input.CopyTo(paddedInput, Mic.Rate / 4);
    var heard = await asr.Read(paddedInput);
    Console.WriteLine($"Hindi round trip ({samples.Count} samples) heard {heard.Text}");
    if (Titan.Core.Mind.Router.Read(heard.Text)?.Name != "language.hi")
        throw new InvalidOperationException("Hindi phrase was not recognised.");
    var reply = await kernel.Assistant.Ask(heard.Text, "voice", false);
    var output = 0;
    await foreach (var sound in voice.Speak(reply.Text, reply.Lang, default))
        if (sound.Any(x => Math.Abs(x) > .001f)) output += sound.Length;
    Console.WriteLine($"{reply.Text} ({output} reply samples)");
    if (output == 0 || reply.Lang != "hi") throw new InvalidOperationException("No spoken Hindi reply.");
    return;
}
if (args[0] == "dialogue") { await Titan.VoiceLab.Dialogue.Run(args[1], args.ElementAtOrDefault(2)); return; }
if (args[0] == "devices") { Titan.VoiceLab.Devices.Run(args.ElementAtOrDefault(1)); return; }
// Exercise the real local wake detector on mono WAV fixtures without opening the microphone.
if (args[0] == "detect")
{
    if (args.Length > 4) Ears.Trailing = int.Parse(args[4]);
    if (args.Length > 2) Ears.Sure = float.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture);
    if (args.Length > 3) Ears.Boost = float.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture);
    foreach (var file in Directory.EnumerateFiles(args[1], "*.wav").Order())
    {
        var (samples, rate) = Wav.Read(file);
        var audio = Wav.Resample(samples, rate, Mic.Rate);
        var padded = new float[audio.Length + 2 * Mic.Rate];
        audio.CopyTo(padded, Mic.Rate);
        using var ears = new Ears(false);
        var count = 0;
        ears.Woken += () => count++;
        ears.EnableWake(true);
        for (var i = 0; i + Mic.Frame <= padded.Length; i += Mic.Frame)
            ears.Hear(padded[i..(i + Mic.Frame)]);
        Console.WriteLine($"{Path.GetFileName(file)}: {count}");
    }
    return;
}
if (args[0] == "sounds") { Directory.CreateDirectory(args[1]); foreach (var n in Titan.Core.Sound.Synth.Names) Titan.Core.Sound.Synth.WriteWav(Path.Combine(args[1], n + ".wav"), Titan.Core.Sound.Synth.Render(n)); return; }
if (args[0] == "subs") { await Titan.VoiceLab.Subs.Run(args[1]); return; }
if (args[0] == "talk") { await Titan.VoiceLab.Talking.Run(args[1]); return; }
if (args[0] == "spell") { await Titan.VoiceLab.Spell.Run(args[1], args.Length > 2 ? args[2] : "titan"); return; }
if (args[0] == "topic") { await Titan.VoiceLab.Topics.Run(args[1], args[2..]); return; }
if (args[0] == "wake") { await Titan.VoiceLab.Calling.Run(args[1]); return; }
if (args[0] == "hearing") { await Titan.VoiceLab.Hearing.Run(args[1], args.Length > 2); return; }
var K = Path.Combine(Paths.Models, "audio", "kokoro-multi-lang-v1_0") + "\\"; var ph = new Phonemes(K + "lexicon-gb-en.txt", K + "tokens.txt");
var Names = new Dictionary<int, string> { [26] = "george", [27] = "lewis", [24] = "daniel", [16] = "michael", [17] = "onyx", [21] = "emma", [3] = "heart", [33] = "omega", [34] = "psi", [31] = "alpha", [32] = "beta" }; var lines = File.ReadAllLines(args[0]).Where(l => l.Length > 3 && l[0] != '#').Select(l => l.Split('|')).ToList(); var dir = args[1]; Directory.CreateDirectory(dir);
var c = new OfflineTtsConfig(); c.Model.Kokoro.Model = K + "model.onnx"; c.Model.Kokoro.Voices = K + "voices.bin"; c.Model.Kokoro.Tokens = K + "tokens.txt"; c.Model.Kokoro.Lexicon = K + "lexicon-gb-en.txt"; c.Model.NumThreads = 4; c.Model.Provider = "cpu"; c.MaxNumSentences = 1; var t = new OfflineTts(c);
foreach (var l in lines)
{
    var read = ph.Read(l[2], l[0]); Console.WriteLine($"{l[0]} {string.Join(" | ", read)}");
    foreach (var v in l[1].Split(',').Select(int.Parse))
    {
        var w = Stopwatch.StartNew(); var all = new List<float>(); double first = 0;
        foreach (var s in read) { var g = new OfflineTtsGenerationConfig { Sid = v, Speed = 1f, PhonemeCodepoints = [[.. s.Select(x => (int)x)]] }; var a = t.GenerateWithConfig("", g, null); if (first == 0) first = w.Elapsed.TotalMilliseconds; all.AddRange(a.Samples ?? []); }
        var f = Path.Combine(dir, $"{l[3]}-{Names.GetValueOrDefault(v, v.ToString())}.wav"); File.WriteAllBytes(f, Wav.Bytes([.. all], 24000)); Console.WriteLine($"   voice {v}: first {first:0} ms, {all.Count / 24000.0:0.00} s audio in {w.ElapsedMilliseconds} ms");
    }
}
