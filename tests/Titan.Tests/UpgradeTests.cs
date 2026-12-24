using Titan.Service;
using Titan.Core;
using Titan.Core.Mind;
namespace Titan.Tests;
public class UpgradeTests
{
    [Fact]
    public async Task PersistsAndFiresOnce()
    {
        var dir=Path.Combine(Path.GetTempPath(),"Titan-test-"+Guid.NewGuid());
        var clock=new FakeClock(new DateTimeOffset(2026,1,5,8,0,0,TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026,1,5))));
        using(var k=new Kernel(dir,clock)){
            Assert.True(k.Agenda.Parse("schedule daily 08:01 Study")!.Ok);
            Assert.True(k.Agenda.Parse("शेड्यूल हर हफ्ते 9 बजे योग")!.Ok);
            Assert.False(k.Agenda.Parse("schedule daily 25:04 sleep")!.Ok);
            Assert.True(k.Agenda.Parse("pause schedule 2")!.Ok);
            Assert.True(k.Agenda.Parse("schedule once 08:02 Read")!.Ok);
        }
        using(var k=new Kernel(dir,clock)){
            clock.Advance(TimeSpan.FromHours(2));
            await k.Agenda.Due();await k.Agenda.Due();
            var entries=k.Agenda.All();
            Assert.Equal(3,entries.Count);
            Assert.Equal(6,entries.Single(x=>x.Id==1).At.Day);
            Assert.Equal("paused",entries.Single(x=>x.Id==2).State);
            Assert.Equal("done",entries.Single(x=>x.Id==3).State);
            Assert.True(k.Agenda.Parse("resume schedule 2")!.Ok);
            await k.Agenda.Due();
            Assert.Equal(12,k.Agenda.All().Single(x=>x.Id==2).At.Day);
            Assert.True(k.Agenda.Parse("schedule edit 2 daily 11:00 Write")!.Ok);
            Assert.True(k.Agenda.Parse("delete schedule 1")!.Ok);
            Assert.True(k.Agenda.Parse("रोज सुबह 9 बजे योग")!.Ok);
            Assert.True(k.Agenda.Parse("remind me weekly at 5 pm to practise")!.Ok);
            Assert.True(k.Agenda.Parse("शेड्यूल 4 हटाओ")!.Ok);
            Assert.Equal("Write",k.Agenda.All().Single(x=>x.Id==2).Body);
        }
    }
    [Fact]public void Recipient()=>Assert.Equal("Ashu",Router.Read("Send a message to Ashu on WhatsApp")?["person"]);
}
