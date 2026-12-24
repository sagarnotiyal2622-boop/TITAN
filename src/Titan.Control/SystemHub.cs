using System.Windows;
using System.Windows.Controls;
using Titan.Core;
using static Titan.Control.Kit;
namespace Titan.Control;
sealed partial class Window_
{
    async Task SystemHub()
    {
        var report=await Call("system.report");
        Put(Head("Performance and privacy"),Text(report.Str("load")??"",16,Ice),
            Row($"Profile · {report.Str("profile")}",report.Bool("low")==true?"Low resources":"Normal resources",Do("Refresh",()=>Go("System"))),
            Row("Automatic low resources","Editors, games and sustained high load",Switch("Automatic",V("low.auto","true")=="true",Keep("low.auto"))),
            Row("Force low resources","Pauses local inference and reduces animation",Switch("Manual",On("low.manual"),Keep("low.manual"))),
            Row("Heavy / gaming apps","Process names separated by commas. Remove a name and press Enter to save.",Field("Heavy apps",V("heavy.apps",""),Keep("heavy.apps"),300)),
            Row("Automatic profiles","Coding, Study or Silent on supported calls and recordings",Switch("Profiles",V("profiles.auto","true")=="true",Keep("profiles.auto"))),
            Row("Online vision","Ctrl+Alt+S reads a window. With online AI and approval a single screenshot is sent to your provider.",Switch("Online vision",On("vision.online"),Keep("vision.online"))),
            Text("Ctrl+Alt+C explains copied text locally. Ctrl+Alt+End stops assistant automation.",15,Mist),
            Head("Background apps"));
        foreach(var a in report.GetProperty("apps").EnumerateArray()){
            var name=a.Str("name");
            Put(Row(name!,a.Num("mb")+" MB in RAM",Do("Request close",async ()=>{
                if(MessageBox.Show(this,"Ask "+name+" to close? Save your work first. TITAN will not force quit.","Close window",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                await Call("system.close",new{id=a.Num("id"),start=a.Str("start")});await Go("System");
            })));
        }
        Put(Head("Daily backups"),Text("Local copies of your database. Restore replaces memory, tasks, schedules and settings. Keys and the action ledger stay unchanged. Reopen TITAN afterwards.",15,Mist));
        foreach(var file in (await Call("backup.list")).EnumerateArray()){
            var name=file.GetString()!;
            Put(Row(name,"",Do("Restore backup",async ()=>{
                if(MessageBox.Show(this,"Restore "+name+"? Newer tasks and memories will be replaced. A safety copy is saved first. AI resets to local.","Restore",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                await Call("backup.restore",new{name});Say?.Invoke("Restored. Restart TITAN to reload devices and preferences.");
            })));
        }
    }
}