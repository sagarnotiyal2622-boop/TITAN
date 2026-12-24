using System.Diagnostics;
using System.Text.RegularExpressions;
using Titan.Core;
using Titan.Core.Mind;
using Titan.Hands;
namespace Titan.Service;
public sealed partial class Host
{
    readonly Lazy<Meters> meters=new(()=>new());
    int loadStreak;
    DateTimeOffset nextWarning;
    static readonly string[] optional=["Spotify","Discord","Steam","EpicGamesLauncher","Telegram","WhatsApp","VLC"];
    public static string ContextFor(Presence p)
    {
        var w=p.Activity.Window;
        if(p.RecordingNow || p.MicInUse && Regex.IsMatch(w.App+" "+w.Title,"zoom|teams|discord|meeting|meet.google|google meet|call|whatsapp|webex|skype|obs",RegexOptions.IgnoreCase))return "Silent";
        if(Regex.IsMatch(w.App,@"^(code|devenv|idea64|studio64|rider64|pycharm64|cursor|antigravity|webstorm64)$",RegexOptions.IgnoreCase))return "Coding";
        if(Regex.IsMatch(w.App+" "+w.Title,@"\.pdf|acrobat|acrord32|winword|tutorial|google docs|lesson|lecture|पढ़ाई",RegexOptions.IgnoreCase))return "Study";
        return "Standard";
    }
    public static bool Intensive(string name,string custom)=>Regex.IsMatch(name,@"^(capcut|adobe premiere pro|afterfx|resolve|blender|hd-player|ldplayer|dnplayer|nox|memu|gameloop|androidemulator\w*|qemu-system-\w+)$",RegexOptions.IgnoreCase)
        ||custom.Split([',',';','\n'],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Any(x=>Path.GetFileNameWithoutExtension(x).Equals(name,StringComparison.OrdinalIgnoreCase));
    sealed record Candidate(int Id,long Start,string Name,long Mb);
    static List<Candidate> Candidates()
    {
        var front=Desk.Front()?.Pid;
        var list=new List<Candidate>();
        foreach(var name in optional)foreach(var p in Process.GetProcessesByName(name))using(p){
            try{if(p.Id!=front && p.MainWindowHandle!=0 && p.SessionId==Process.GetCurrentProcess().SessionId && p.Responding)
                list.Add(new(p.Id,p.StartTime.Ticks,name,p.WorkingSet64/1048576));}catch(Exception ex)when(ex is System.ComponentModel.Win32Exception or InvalidOperationException){}
        }
        return list.OrderByDescending(x=>x.Mb).Take(5).ToList();
    }
    object Report()=>new {profile=k.ProfileName,low=k.Low,load=summary,apps=Candidates().Select(x=>new{x.Id,start=x.Start.ToString(),x.Name,x.Mb})};
    string summary="Measuring…";
    void Performance(Presence p,ref string? heavy)
    {
        var m=meters.Value.Read();
        var free=new DriveInfo(Path.GetPathRoot(Paths.Data)!).AvailableFreeSpace/1e9;
        summary=$"CPU {m.Cpu:P0} · RAM {m.Ram:P0} · GPU {(m.Heat=="–"?"n/a":m.Gpu.ToString("P0"))} · {free:0.0} GB free";
        loadStreak=m.Cpu>.9 || m.Gpu>.93?Math.Min(5,loadStreak+1):Math.Max(0,loadStreak-1);
        if(k.Settings.Flag("low.manual") || k.Settings.Flag("low.auto",true) && (Intensive(p.Activity.Window.App,k.Settings.Get("heavy.apps","")) || loadStreak>=3))heavy??="Foreground load";
        var profile=k.Settings.Flag("profiles.auto",true)?ContextFor(p):"Standard";
        if(k.ProfileName!=profile||k.Low!=(heavy!=null)){
            k.ProfileName=profile;k.Low=heavy!=null;
            if(k.Low||profile=="Silent"){k.Voice?.Hush();if(k.Voice is Voice.Conversation v)v.LocalOnly();}
            k.Pipe.Broadcast("performance",new {low=k.Low,silent=profile=="Silent"});
        }
        if((m.Ram>=.94||free<2)&&k.Clock.Now>=nextWarning && profile!="Silent" && !k.Low){
            nextWarning=k.Clock.Now.AddMinutes(30);
            var apps=string.Join(", ",Candidates().Take(3).Select(x=>$"{x.Name} ({x.Mb} MB)"));
            k.Show(new("notice",[new Notice(summary+"\n"+apps+"\nSettings → System","warn")],null,14));
        }
    }
    void RegisterSystem()
    {
        k.On("system.report",_=>Task.FromResult<object?>(Report()));
        k.On("system.close",a=>{
            var chosen=Candidates().SingleOrDefault(v=>v.Id==a.Num("id") && v.Start.ToString()==a.Str("start"));
            if(chosen==null||k.Guardian.Halted)throw new InvalidOperationException("Selection changed. Refresh.");
            using var proc=Process.GetProcessById(chosen.Id);
            if(proc.StartTime.Ticks!=chosen.Start || Desk.Front()?.Pid==chosen.Id || !proc.CloseMainWindow())throw new InvalidOperationException("Close request refused.");
            return Done;
        });
    }
}