using System.Diagnostics;
using Titan.Core.Guardian;
namespace Titan.Service;

public sealed partial class Assistant
{
    public static async Task<Outcome> VideoCopy(string src,string? seconds,CancellationToken c)
    {
        var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Titan","tools","media","ffmpeg.exe");
        if(!File.Exists(exe))return new(false,"FFmpeg नहीं मिला।");
        var output=Path.Combine(Path.GetDirectoryName(src)!,$"{Path.GetFileNameWithoutExtension(src)} - TITAN {DateTime.Now:yyyyMMdd-HHmmss-fff}.mp4");
        var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,
            ArgumentList={"-nostdin","-v","error","-n","-protocol_whitelist","file","-format_whitelist","mov,matroska,webm","-i",src,"-map","0:v:0","-c:v","libx264","-preset","veryfast","-pix_fmt","yuv420p"}};
        if(seconds==null)info.ArgumentList.Add("-an");
        else foreach(var a in new[]{"-t",seconds,"-map","0:a?","-c:a","aac"})info.ArgumentList.Add(a);
        info.ArgumentList.Add(output);
        using var p=Process.Start(info)!;
        p.BeginErrorReadLine();
        try { await p.WaitForExitAsync(c); }
        catch(OperationCanceledException){if(!p.HasExited)p.Kill();throw;}
        return p.ExitCode==0 && File.Exists(output) && new FileInfo(output).Length>0
            ? new(true,$"वीडियो की नई कॉपी इसी फ़ोल्डर में बनी है। {Path.GetFileName(output)}",true)
            : new(false,"वीडियो एडिट नहीं हो सका। स्रोत और खाली जगह जाँचें।");
    }
}
