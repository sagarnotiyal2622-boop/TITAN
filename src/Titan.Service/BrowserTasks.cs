using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Titan.Core;
using Titan.Core.Guardian;
using Titan.Core.Mind;
namespace Titan.Service;

internal sealed class TaskBrowser : IDisposable
{
    readonly SemaphoreSlim gate = new(1);
    Process? worker;
    public async Task<JsonElement> Run(object request, CancellationToken c)
    {
        if(Environment.GetEnvironmentVariable("TITAN_DATA")!=null) throw new InvalidOperationException("Browser disabled in isolated profiles.");
        await gate.WaitAsync(c);
        try
        {
            if(worker is not {HasExited:false})
            {
                var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs","node.exe");
                var utf=new UTF8Encoding(false);
                var start=new ProcessStartInfo(exe) { WorkingDirectory=Path.Combine(AppContext.BaseDirectory,"browser"),
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                    StandardInputEncoding=utf,StandardOutputEncoding=utf,ArgumentList={"worker.mjs",Path.Combine(Paths.Data,"browser")} };
                start.Environment.Remove("NODE_OPTIONS");
                worker=Process.Start(start)!;
                Leash.Hold(worker);
                worker.BeginErrorReadLine();
            }
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(c);
            limit.CancelAfter(40000);
            await worker.StandardInput.WriteLineAsync(JsonSerializer.Serialize(request));
            var line=await worker.StandardOutput.ReadLineAsync(limit.Token);
            return JsonSerializer.Deserialize<JsonElement>(line ?? throw new IOException("Edge closed."));
        }
        catch
        {
            Dispose();
            c.ThrowIfCancellationRequested();
            return JsonSerializer.SerializeToElement(new {ok=false,message="Edge में स्थिति जाँचें। दोबारा भेजने से पहले पुष्टि करें।"});
        }
        finally {gate.Release();}
    }
    public void Dispose()
    {
        var p=Interlocked.Exchange(ref worker,null);
        if(p==null)return;
        try {if(!p.HasExited){p.StandardInput.Close();if(!p.WaitForExit(2000))p.Kill(true);}}
        catch(InvalidOperationException){}
        finally {p.Dispose();}
    }
}

public sealed partial class Assistant
{
    string? lastShop;
    static bool CapWindow(string? path) => path!=null && Path.GetFileName(path).Equals("CapCut.exe",StringComparison.OrdinalIgnoreCase)
        && path.StartsWith(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CapCut","Apps")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);

    async Task<Reply> WebJob(Intent i,string lang,CancellationToken c,bool connect)
    {
        if(_via is not ("typed" or "voice" or "cli"))return new("Please ask directly.",Ok:false);
        if(i.Name=="browser.open" && !connect && i["shop"]?.ToLowerInvariant() is "whatsapp" or "व्हाट्सएप" or "व्हाट्सऐप" &&
            (await Task.Run(Titan.Hands.HandsService.Apps,c)).Any(x=>x.Name.Equals("WhatsApp",StringComparison.OrdinalIgnoreCase)))
            return await Act("app.launch",new {app="WhatsApp"},"Open WhatsApp","Open WhatsApp",t=>k.Hands.Open("WhatsApp",t),lang,c:c);
        var op=i.Name switch {"message.prepare"=>"message","order.review"=>"review","shop.search"=>"search","shop.pick"=>"pick",_=>"open"};
        var site=op=="message"?"whatsapp":i["shop"]?.ToLowerInvariant() switch {
            "swiggy" or "स्विगी"=>"swiggy","amazon" or "अमेजन" or "अमेज़न"=>"amazon",null=>lastShop,_=>"whatsapp"};
        if(site==null)return new("पहले Amazon या Swiggy खोलें।",Lang:lang);
        if(op=="message" && string.IsNullOrWhiteSpace(i["body"]))return new("मैसेज में क्या लिखना है?",Lang:lang);
        if(site!="whatsapp")lastShop=site;
        var host=site switch {"amazon"=>"www.amazon.in","swiggy"=>"www.swiggy.com",_=>"web.whatsapp.com"};
        var index=i["which"]?.ToLowerInvariant() switch {"पहला" or "first" or "1"=>0,"दूसरा" or "second" or "2"=>1,_=>2};
        var req=new {op,site,index,name=i["person"],body=i["body"],query=i["q"]};
        static Outcome Result(JsonElement j)=>new(j.Bool("ok")==true,j.Str("message")??"स्थिति जाँचें।",j.Bool("verified")==true);
        if(op=="pick")return await Act("input.act",new {app=site,index},$"{site} · Add #{index+1} to cart","Add to cart",
            async token=>Result(await k.Browser.Run(req,token)),lang,c:c);
        JsonElement stage=default;
        var pre=await Act("url.open",new {host,op},$"{site} · {op}","Open task browser",async token=>{
            stage=await k.Browser.Run(req,token);
            return stage.Str("id")!=null ? new Outcome(true,"Review") : Result(stage);
        },lang,c:c);
        if(!pre.Ok || pre.Approval!=null)return pre;
        var detail=stage.Str("detail");
        if(stage.Str("id") is not {} id)return string.IsNullOrEmpty(detail)?pre:pre with {Scene=Note(detail,"normal",45)};
        return await Act(site=="whatsapp"?"whatsapp.send":"money.spend",new {site,id,bound=stage.Str("bound")},
            (site=="whatsapp"?"Send · ":"Place order · ")+stage.Str("summary")!,"Review transaction",async token=>Result(await k.Browser.Run(new {op="commit",id},token)),lang,detail:detail,c:c);
    }
}
