using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Titan.Core;

namespace Titan.Service;

public sealed partial class Assistant
{
    static string TranslationRoot => Path.Combine(Paths.Models,"translator");
    static string? Interpreter()
    {
        // Use a per-user Python installation with the matching interpreter ABI.
        var home=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var parent=Path.Combine(home,"uv","python");
        if(!File.Exists(Path.Combine(TranslationRoot,"en_hi","model","model.bin")) ||
            !Directory.Exists(Path.Combine(TranslationRoot,"lib","ctranslate2")) || !Directory.Exists(parent)) return null;
        return Directory.EnumerateDirectories(parent,"cpython-3.11.*-windows-x86_64-none")
            .Select(d=>Path.Combine(d,"python.exe")).FirstOrDefault(File.Exists);
    }

    static async Task<string?> TranslateHindi(string python,string source,CancellationToken token)
    {
        var config=new ProcessStartInfo(python){
            ArgumentList={"-I","-X","utf8",Path.Combine(AppContext.BaseDirectory,"translate.py"),TranslationRoot},
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
            RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardInputEncoding=new UTF8Encoding(false)
        };
        using var timer=CancellationTokenSource.CreateLinkedTokenSource(token);
        timer.CancelAfter(8000);
        try
        {
            using var process=Process.Start(config)!;
            Leash.Hold(process);
            process.BeginErrorReadLine();
            try
            {
                await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(source));
                process.StandardInput.Close();
                var result=(await process.StandardOutput.ReadToEndAsync(timer.Token)).Trim();
                await process.WaitForExitAsync(timer.Token);
                static string Numbers(string s)=>string.Join("|",Regex.Matches(s,@"[0-9]+").Select(x=>x.Value).Order());
                if(process.ExitCode==0 && Regex.IsMatch(result,@"[\u0900-\u097f]") && Numbers(source)==Numbers(result))return result;
            }
            finally { if(!process.HasExited)process.Kill(); }
        }
        catch(Exception e) when(!token.IsCancellationRequested && e is IOException or System.ComponentModel.Win32Exception or OperationCanceledException or InvalidOperationException) { }
        return null;
    }
}
