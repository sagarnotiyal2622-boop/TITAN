using System.Diagnostics;
using Titan.Core;
using Titan.Core.Guardian;
using Titan.Service;
using Titan.Voice;

namespace Titan.VoiceLab;

/// <summary>Runs a WAV through the live conversation code using only local models and an isolated profile.</summary>
static class Dialogue
{
    sealed class Input : IMic
    {
        public event Action<float[]>? Heard;
        public bool Running { get; private set; }
        public bool Echo => true;
        public string Name => "WAV fixture";
        public void Start() => Running = true;
        public void Stop() => Running = false;
        public void Feed(float[] frame) { if (Running) Heard?.Invoke(frame); }
        public void Dispose() => Stop();
    }

    sealed class Output : ISpeaker
    {
        public int Samples;
        public bool Playing => false;
        public float Level => 0;
        public Task Drained() => Task.CompletedTask;
        public void Play(float[] samples) { if (samples.Any(x => Math.Abs(x) > .001f)) Interlocked.Add(ref Samples, samples.Length); }
        public void Cut() { }
        public void Dispose() { }
    }

    public static async Task Run(string folder, string? single)
    {
        if (!Whisper.Installed) throw new InvalidOperationException("Missing Whisper model or server.");
        var temp = Path.Combine(Path.GetTempPath(), "titan-dialogue-" + Guid.NewGuid().ToString("N"));
        Paths.Data = temp;
        using var k = new Kernel(temp);
        k.Settings.Set("voice.provider", "local", Origin.Owner);
        k.Settings.Set("mind.cloud", "false", Origin.Owner);
        k.Settings.Set("voice.wake", "true", Origin.Owner);
        using var mic = new Input();
        using var speaker = new Output();
        using var voice = new Conversation(k, mic, speaker);
        k.Voice = voice;
        voice.Arm();
        var timer = Stopwatch.StartNew();
        string[] commands = single == null ? ["Hey Titan", "What time is it"] : [single];
        foreach (var command in commands)
        {
            var (samples, rate) = Wav.Read(Path.Combine(folder, "1-" + command + ".wav"));
            var audio = Wav.Resample(samples, rate, Mic.Rate);
            var padded = new float[audio.Length + Mic.Rate * 2];
            audio.CopyTo(padded, Mic.Rate / 2);
            int before = speaker.Samples;
            var last = voice.State;
            for (var i = 0; i + Mic.Frame <= padded.Length; i += Mic.Frame)
            {
                mic.Feed(padded[i..(i + Mic.Frame)]);
                await Task.Delay(30);
                if (last != voice.State) { last = voice.State; Console.WriteLine($"{timer.ElapsedMilliseconds}ms {last}"); }
            }
            for (int i = 0; i < 500 && speaker.Samples == before; i++) await Task.Delay(40);
            Console.WriteLine($"{command} -> {speaker.Samples-before} non-silent reply samples after {timer.ElapsedMilliseconds} ms");
            if (speaker.Samples <= before) throw new InvalidOperationException("Missing spoken reply.");
            await Task.Delay(250);
        }
        var turns = k.Db.Query("SELECT who,text FROM turns ORDER BY id", null, r => (Who: r.Str("who"), Text: r.Str("text")));
        foreach (var turn in turns) Console.WriteLine(turn.Who + ": " + turn.Text);
        if (!turns.Any(t => t.Who == "titan" && t.Text.Any(char.IsDigit))) throw new InvalidOperationException("Time answer was not returned.");
    }
}
