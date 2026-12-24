using Titan.Core.Guardian;
using Titan.Core;
using Titan.Service;
using Titan.Core.Mind;
using Titan.Core.Store;
namespace Titan.Tests;
[CollectionDefinition("Recovery paths", DisableParallelization = true)]
public class RecoveryPaths { }
// Kernel sets the process-wide Paths.Data during construction.
[Collection("Recovery paths")]
public class ResilienceTests
{
    [Fact]public async Task BrainAndBackup()
    {
        var dir=Path.Combine(Path.GetTempPath(),"titan-check-"+Guid.NewGuid());
        var clock=new FakeClock(DateTimeOffset.Now);
        using var k=new Kernel(dir,clock);
        var r=await k.Assistant.Ask("kal shaam ko video edit karni hai aur ek script likhni hai","typed",false);
        Assert.Equal("brain.dump",r.Intent);
        Assert.Equal(2,k.Agenda.All().Count);
        Assert.All(k.Agenda.All(),x=>Assert.Equal(18,x.At.LocalDateTime.Hour));
        Assert.Equal(2,k.Work.All().Count);
        Assert.NotEmpty(k.Memory.Search("video"));
        k.Settings.Set("check","old",Origin.Owner);
        for(var i=0;i<9;i++){Recovery.Daily(k);clock.Advance(TimeSpan.FromDays(1));}
        Assert.Equal(7,Recovery.Files().Length);
        k.Settings.Set("check","new",Origin.Owner);
        k.Agenda.Parse("delete schedule 1");
        Recovery.Restore(k.Db,Path.GetFileName(Recovery.Files()[0]));
        Assert.Equal("old",k.Settings.Get("check"));
        Assert.Equal(2,k.Agenda.All().Count);
        Assert.NotEmpty(k.Memory.Search("video"));
        Assert.True(k.Settings.Flag("offline.strict"));
        var stop=k.Guardian.Stop;
        await k.Assistant.Ask("Titan stop now","voice",false);
        Assert.True(stop.IsCancellationRequested);
    }
    [Fact]public void Startup()
    {
        var dir=Path.Combine(Path.GetTempPath(),"titan-check-"+Guid.NewGuid());
        using(var k=new Kernel(dir)){
            Assert.False(Recovery.Begin());
            k.Settings.Set("eye","gold",Origin.Owner);
            Recovery.Healthy(k);
            k.Settings.Set("eye","bad-value",Origin.Owner);
        }
        Assert.False(Recovery.Begin());
        Assert.True(Recovery.Begin());
        using var host=new Kernel(dir);
        Assert.Equal("gold",host.Settings.Get("eye"));
    }
    [Fact]public void Profiles()
    {
        Assert.True(Host.Intensive("CapCut",""));
        Assert.True(Host.Intensive("Demo","other,Demo.exe"));
        Assert.False(Host.Intensive("Demo","other"));
        Presence In(string name,string title,bool mic=false)=>new(DateTimeOffset.Now,new(Doing.Work,1,"",new(name,title)),TimeSpan.Zero,MicInUse:mic);
        Assert.Equal("Coding",Host.ContextFor(In("Code","Program.cs")));
        Assert.Equal("Study",Host.ContextFor(In("Edge","book.pdf")));
        Assert.Equal("Silent",Host.ContextFor(In("Zoom","Meeting",true)));
        Assert.Equal("Standard",Host.ContextFor(In("Notepad","notes")));
        Assert.True(Assistant.Sensitive("api_key = do-not-log"));
        Assert.False(Assistant.Sensitive("explain this function"));
    }
    [Theory]
    [InlineData("whatsapp.send")]
    [InlineData("money.spend")]
    [InlineData("data.share")]
    [InlineData("file.organize")]
    public void AlwaysConfirm(string capability)
    {
        using var k=new Kernel(Path.Combine(Path.GetTempPath(),"titan-policy-"+Guid.NewGuid()));
        var req=new ActionRequest(capability,new {target="example"},Origin.Owner,"typed","review",Named:true);
        Assert.Equal(Verdict.Ask,k.Guardian.Evaluate(req).Verdict);
        Assert.ThrowsAny<ArgumentException>(()=>k.Guardian.SetGrant(capability,"*","always",Origin.Owner));
    }
    [Fact]public void EmergencyTranscript()
    {
        Assert.True(Kernel.StopNow("Hey Titan, stop now!"));
        Assert.True(Kernel.StopNow("टाइटन अभी रुको।"));
        Assert.False(Kernel.StopNow("explain the phrase stop now"));
    }
}
