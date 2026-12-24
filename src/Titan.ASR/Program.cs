using System.Text;
using System.Text.Json;
using Whisper.net;

// Dedicated process so a missing GPU driver cannot bring down TITAN or interrupt desktop work.
Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
using var model = WhisperFactory.FromPath(args[0], new WhisperFactoryOptions
{
    UseGpu = true, UseFlashAttention = true, GpuDevice = args.Length > 1 ? int.Parse(args[1]) : 0
});
Console.WriteLine("ready");
while (Console.ReadLine() is { } line)
{
    using var request = JsonDocument.Parse(line);
    var root = request.RootElement;
    var data = root.GetProperty("audio").GetBytesFromBase64();
    var input = new float[data.Length / sizeof(float)];
    Buffer.BlockCopy(data, 0, input, 0, data.Length);
    var language = root.GetProperty("language").GetString()!;
    var config = model.CreateBuilder().WithLanguage(language).WithNoContext()
        .WithThreads(4)
        .WithTemperature(0).WithTemperatureInc(0).WithGreedySamplingStrategy(g => g.WithBestOf(1));
    var prompt = root.GetProperty("hint").GetString();
    if (!string.IsNullOrWhiteSpace(prompt)) config.WithPrompt(prompt);
    if (input.Length < 16000 * 7) config.WithAudioContextSize(448).WithSingleSegment().WithMaxTokensPerSegment(64);
    using var decoder = config.Build();
    var text = new StringBuilder();
    await foreach (var segment in decoder.ProcessAsync(input))
    {
        language = segment.Language ?? language;
        text.Append(segment.Text);
    }
    Console.WriteLine(JsonSerializer.Serialize(new { text = text.ToString(), language }));
}
