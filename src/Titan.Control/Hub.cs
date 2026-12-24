using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Titan.Core;
using static Titan.Control.Kit;
namespace Titan.Control;
sealed partial class Window_
{
    async Task Routines()
    {
        Put(Head("Schedules"),Text("Local time · TITAN must be running. Missed reminders appear on return. Only explicit app launches can run automatically.",15,Mist),
            Row("Allow scheduled app launches","Late launches over two minutes become reminders.",Switch("Launch apps",On("agenda.launch"),Keep("agenda.launch"))));
        var box=new TextBox{Text="schedule daily 18:00 Study",FontSize=17,Padding=new Thickness(10)};
        async Task Submit(string command){
            var r=await Call("agenda.update",new {command});
            await Go("Schedules");Say?.Invoke(r.Str("text")??"");
        }
        Put(box,Row("Use daily, weekly, once or YYYY-MM-DD","Example: schedule weekly 09:00 open Notepad",Do("Save",()=>Submit(box.Text))));
        foreach(var e in (await Call("agenda")).EnumerateArray()){
            var id=e.Num("id");var state=e.Str("state");var time=e.GetProperty("at").GetDateTimeOffset().LocalDateTime;
            var cycle=e.Num("cycle") switch {7=>"weekly",1=>"daily",_=>"once"};
            Put(Row($"#{id}   {e.Str("body")}",$"{time:dd MMM HH:mm} · {cycle} · {state}",Side(
                Do("Edit",()=>{box.Text=$"schedule edit {id} {(cycle=="once"?time.ToString("yyyy-MM-dd"):cycle)} {time:HH:mm} {e.Str("body")}";box.Focus();return Task.CompletedTask;}),
                Do(state=="paused"?"Resume":"Pause",()=>Submit((state=="paused"?"resume":"pause")+" schedule "+id)),
                Do("Delete",()=>Submit("delete schedule "+id)))));
        }
    }

    async Task Modes()
    {
        var ai=await Call("ai");
        async Task Mode(bool offline){
            if(offline){await Keep("offline.strict")("true");await Keep("voice.provider")("local");}
            await Keep("mind.local")("true");await Keep("mind.cloud")(offline?"false":"true");await Keep("mind.prefer")(offline?"local":"cloud");
            if(!offline)await Keep("offline.strict")("false");
            await Go("Modes");
        }
        Put(Head("AI and control"),Row(On("mind.cloud")?"Online AI":"Local AI", "Online requests may use paid credits. Local mode keeps AI and voice local. Web actions still need internet.",Side(Do("Offline",()=>Mode(true)),Do("Online",()=>Mode(false)))),
            Row(ai.Bool("local")==true?"Local model detected":"No local model detected",V("mind.path","Automatic detection"),Side(Do("Models",()=>Go("Offline")),Do("API",()=>Go("API")))),
            Row("Multi-step answers","Plan, solve and review. Use plan: or code: for a single request.",Switch("Plan complex prompts",On("planner.auto"),Keep("planner.auto"))),
            Row("Search when an app is missing","Unknown apps open search results only.",Switch("Web fallback",V("web.fallback","true")=="true",Keep("web.fallback"))),
            Row("Advanced style","Switch on Titan mode to see the selected style.",Pick("Core", [("crimson","Storm"),("gold","Gold"),("frost","Glacier")],V("eye","crimson"),Keep("eye"))),
            Row("Idle check-ins","After five minutes of inactivity. No camera required.",Switch("Check in",On("friend.idle"),Keep("friend.idle"))),
            Row("How are you feeling?","Your selection stays on this PC.",Pick("Mood",[("neutral","Neutral"),("low","Low"),("tired","Tired"),("happy","Happy")],V("friend.mood","neutral"),Keep("friend.mood"))));
        var status=Text("Camera off",15,Mist);
        Put(Head("Private camera check"),status,Row("One frame only","Check for a face locally. No recording, upload or mood inference.",Do("Allow once",async ()=>{
            if(status.Text.StartsWith("Camera active"))return;
            if((await Call("system.report")).Bool("low")==true){status.Text="Camera paused · low resources";return;}
            status.Text="Camera active · waiting for permission";
            try{
                using var camera=new Windows.Media.Capture.MediaCapture();
                await camera.InitializeAsync(new Windows.Media.Capture.MediaCaptureInitializationSettings{StreamingCaptureMode=Windows.Media.Capture.StreamingCaptureMode.Video});
                using var stream=new Windows.Storage.Streams.InMemoryRandomAccessStream();
                await camera.CapturePhotoToStreamAsync(Windows.Media.MediaProperties.ImageEncodingProperties.CreateJpeg(),stream);
                stream.Seek(0);
                var decoder=await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream);
                using var bitmap=await decoder.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Gray8,Windows.Graphics.Imaging.BitmapAlphaMode.Ignore);
                var detector=await Windows.Media.FaceAnalysis.FaceDetector.CreateAsync();
                var faces=await detector.DetectFacesAsync(bitmap);
                status.Text=faces.Count>0?"Camera off · face detected. How do you feel?":"Camera off · no face found";
            }catch(Exception){status.Text="Camera off · check camera permission and availability.";}
        })));
        Put(Head("Optional online routing"),Text("Only enable services you trust. A full prompt and earlier steps can be shared with each selected provider, in addition to your primary provider.",15,Mist));
        foreach(var p in new[]{"openai","anthropic","gemini","groq","openrouter","custom"})
            Put(Row(p,"Use configured model for planning or review",Switch(p,On("route."+p),Keep("route."+p))));
    }

    string draft="";
    Task Coding()
    {
        var code=new TextBox{Text=draft,AcceptsReturn=true,AcceptsTab=true,Height=300,FontFamily=new FontFamily("Consolas"),FontSize=15,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
        code.TextChanged+=(_,_)=>draft=code.Text;
        var prompt=new TextBox{Padding=new Thickness(9),FontSize=16};
        var output=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Height=150,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var path="";
        async Task Generate(){
            if(prompt.Text.Trim().Length==0)return;
            output.Text="Planning, writing and reviewing…";
            var r=await Call("ask",new {text="code: "+prompt.Text,speak=false});
            output.Text=r.Str("text")??"";
            if(r.Bool("ok")==true && code.Text.Length==0){
                var block=System.Text.RegularExpressions.Regex.Match(output.Text,@"(?s)\x60{3}[^\r\n]*\r?\n(.*?)\r?\n\x60{3}");
                code.Text=block.Success?block.Groups[1].Value:output.Text;
            }
        }
        async Task Run(){
            if(!File.Exists(path)||Path.GetExtension(path)!=".py"||File.ReadAllText(path)!=code.Text){output.Text="Save or open a matching .py file first.";return;}
            if(MessageBox.Show(this,$"Run {path} with your Windows account permissions? Only run code you have reviewed. This is not sandboxed.","Run Python",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            var home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"uv","python");
            var exe=Directory.Exists(home)?Directory.EnumerateDirectories(home,"cpython-3.11.*-windows-x86_64-none").Select(d=>Path.Combine(d,"python.exe")).FirstOrDefault(File.Exists):null;
            if(exe==null){output.Text="Python 3.11 was not found in the local uv installation.";return;}
            var config=new ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(path)!,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,ArgumentList={"-I",path}};
            foreach(var key in config.Environment.Keys.Where(key=>System.Text.RegularExpressions.Regex.IsMatch(key,"TOKEN|KEY|PASSWORD|SECRET",System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToArray())config.Environment.Remove(key);
            using var job=Process.Start(config)!;
            var stdout=job.StandardOutput.ReadToEndAsync();var stderr=job.StandardError.ReadToEndAsync();
            using var t=new CancellationTokenSource(20000);
            try{await job.WaitForExitAsync(t.Token);}catch(OperationCanceledException){job.Kill(true);output.Text="Time limit reached.";return;}
            output.Text=$"Exit {job.ExitCode}\n"+await stdout+await stderr;
        }
        Put(Head("Coding"),Text("Only the prompt goes to your configured AI. Paste code into the prompt for debugging. Review before saving.",15,Mist),prompt,
            Row("Python workbench","The editor stays local. Running a script requires confirmation.",Side(Do("Generate",Generate),Do("Open",()=>{
                var d=new OpenFileDialog{Filter="Source|*.py;*.js;*.cs;*.txt"};if(d.ShowDialog(this)==true){path=d.FileName;code.Text=File.ReadAllText(path);}return Task.CompletedTask;}),
                Do("Save as",()=>{var d=new SaveFileDialog{FileName="main.py",OverwritePrompt=true};if(d.ShowDialog(this)==true){path=d.FileName;File.WriteAllText(path,code.Text);}return Task.CompletedTask;}),Do("Run",Run))),code,output);
        return Task.CompletedTask;
    }
}