using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Titan.Core;
using Titan.Core.Store;
using Titan.Service;

namespace Titan.Voice;

/// <summary>One GPU worker per active session. Commands use anonymous pipes. No network listener.</summary>
internal sealed class AcceleratedSpeech(Settings settings) : IDisposable
{
    readonly SemaphoreSlim _gate = new(1);
    Process? _worker;
    volatile bool _failed, _disposed;
    static string ProgramPath => Path.Combine(AppContext.BaseDirectory, "asr", "TitanASR.exe");
    public bool Enabled => !_disposed && !_failed && settings.Flag("voice.gpu") && File.Exists(ProgramPath);
    public bool Running => _worker is { HasExited: false };

    public async Task<(string Text, string Language)?> Read(float[] samples, string model, string language, string hint, CancellationToken cancel)
    {
        if (!Enabled) return null;
        await _gate.WaitAsync(cancel);
        try
        {
            if (!Enabled) return null;
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(16));
            if (!Running)
            {
                Close();
                var path = ProgramPath;
                var start = new ProcessStartInfo(path)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(path)!,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8,
                    ArgumentList = { model, settings.Get("voice.gpuDevice", "0") == "1" ? "1" : "0" }
                };
                var sdk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "dotnet");
                if (File.Exists(Path.Combine(sdk, "dotnet.exe"))) start.Environment["DOTNET_ROOT_X64"] = sdk;
                _worker = Process.Start(start)!;
                Leash.Hold(_worker);
                _worker.ErrorDataReceived += (_, _) => { };
                _worker.BeginErrorReadLine();
                if (await _worker.StandardOutput.ReadLineAsync(deadline.Token) != "ready")
                    throw new IOException("GPU speech could not start.");
                Log.Info("GPU speech worker ready");
            }
            var raw = new byte[samples.Length * sizeof(float)];
            Buffer.BlockCopy(samples, 0, raw, 0, raw.Length);
            var request = JsonSerializer.Serialize(new { audio = raw, language, hint });
            await _worker!.StandardInput.WriteLineAsync(request.AsMemory(), deadline.Token);
            // Drain even a superseded result so it cannot be mistaken for the next command.
            var response = await _worker.StandardOutput.ReadLineAsync(deadline.Token);
            if (response == null) throw new IOException("GPU speech worker exited.");
            using var json = JsonDocument.Parse(response);
            return (json.RootElement.GetProperty("text").GetString()!, json.RootElement.GetProperty("language").GetString()!);
        }
        catch (Exception error)
        {
            _failed = true;
            Close();
            Log.Info("Using CPU speech after " + error.GetType().Name);
            return null;
        }
        finally { if (_disposed) Close(); _gate.Release(); }
    }

    void Close()
    {
        using var process = Interlocked.Exchange(ref _worker, null);
        if (process == null) return;
        try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) { }
    }

    public void Stop()
    {
        if (!_gate.Wait(0)) return;
        try { Close(); } finally { _gate.Release(); }
    }

    public void Dispose() { _disposed = true; Stop(); }
}
