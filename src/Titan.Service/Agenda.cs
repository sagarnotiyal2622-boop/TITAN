using Titan.Core;
using Titan.Core.Mind;
using System.Text.RegularExpressions;
using System.Globalization;
namespace Titan.Service;

public sealed class RoutineClock
{
    readonly Kernel k;
    public RoutineClock(Kernel kernel)
    {
        k=kernel;
        k.Db.Exec("CREATE TABLE IF NOT EXISTS agenda(id INTEGER PRIMARY KEY AUTOINCREMENT,at INTEGER,cycle INTEGER,body TEXT,state TEXT)");
    }
    public record Entry(long Id,DateTimeOffset At,int Cycle,string Body,string State);
    public List<Entry> All()=>k.Db.Query("SELECT * FROM agenda ORDER BY at",null,r=>new Entry(r.Int("id"),r.Time("at"),(int)r.Int("cycle"),r.Str("body"),r.Str("state")));
    public Reply? Parse(string text)
    {
        var s=text.Trim().TrimEnd('।','!','.');
        s=Regex.Replace(s,@"^(रोज|रोज़|हर दिन|हर हफ्ते) (सुबह|शाम|रात|दोपहर) ([0-9]{1,2}) बजे ",m=>m.Groups[1].Value+" "+m.Groups[3].Value+(m.Groups[2].Value=="सुबह"?" am ":" pm "));
        s=Regex.Replace(s,@"^(daily|weekly|every day|every week|रोज|रोज़|हर दिन|हर हफ्ते) (?:at )?([0-9]{1,2}(?::[0-9]{2})?(?: am| pm| बजे)?) (?:remind me to |मुझे )?(.+?)(?: याद दिलाना| याद दिलाओ)?$",m=>"schedule "+(m.Groups[1].Value.ToLowerInvariant() switch{"every day"=>"daily","every week"=>"weekly",_=>m.Groups[1].Value})+" "+m.Groups[2].Value+" "+m.Groups[3].Value,RegexOptions.IgnoreCase);
        s=Regex.Replace(s,@"^remind me (daily|weekly|once) at (.+)$","schedule $1 $2",RegexOptions.IgnoreCase);
        s=Regex.Replace(s,@"^(?:शेड्यूल|रिमाइंडर) (\d+) (हटाओ|रोक दो|चालू करो)$","$2 शेड्यूल $1");
        var m=Regex.Match(s,@"^(?:schedule|शेड्यूल|रिमाइंडर|reminder)\s+(?:(?:edit|बदलो) (\d+) )?(?:(daily|weekly|once|रोज|रोज़|हर दिन|हर हफ्ते) )?(?:(\d{4}-\d\d-\d\d) )?(?:at )?([0-9]{1,2})(?::([0-9]{2}))?(?: (am|pm|बजे))? (.+)$",RegexOptions.IgnoreCase);
        if(m.Success)
        {
            var g=m.Groups;
            var hour=int.Parse(g[4].Value);var min=int.Parse("0"+g[5].Value);
            var suffix=g[6].Value.ToLowerInvariant();
            if(hour>23||min>59||suffix is "am" or "pm" && (hour<1||hour>12))return new("Check the time.",Ok:false);
            if(suffix is "am" or "pm")hour=hour%12+(suffix=="pm"?12:0);
            var day=k.Clock.Now.LocalDateTime.Date;
            if(g[3].Success&&!DateTime.TryParseExact(g[3].Value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day))return new("Invalid date.",Ok:false);
            var at=new DateTimeOffset(day.AddHours(hour).AddMinutes(min));
            if(at<=k.Clock.Now){if(g[3].Success)return new("Choose a future time.",Ok:false);at=at.AddDays(1);}
            int cycle=g[2].Value.ToLowerInvariant() switch{"weekly" or "हर हफ्ते"=>7,"daily" or "रोज" or "रोज़" or "हर दिन"=>1,_=>0};
            var body=g[7].Value.Trim();
            if(body.Length is 0 or >500)return new("Use 1 to 500 characters.",Ok:false);
            var id=g[1].Value;
            var n=k.Db.Exec(id==""?"INSERT INTO agenda(at,cycle,body,state) VALUES($at,$cycle,$body,'active')":"UPDATE agenda SET at=$at,cycle=$cycle,body=$body,state='active' WHERE id=$id",new {id,at,cycle,body});
            return new(n==1?$"Scheduled · {at:dd MMM HH:mm} · {body}":"Schedule not found.",Intent:"schedule",Ok:n==1);
        }
        m=Regex.Match(s,@"^(pause|resume|delete|रोक दो|चालू करो|हटाओ) (?:schedule|शेड्यूल|रिमाइंडर) (\d+)$",RegexOptions.IgnoreCase);
        if(m.Success){
            var state=m.Groups[1].Value.ToLowerInvariant() switch{"pause" or "रोक दो"=>"paused","resume" or "चालू करो"=>"active",_=>"delete"};
            var n=k.Db.Exec(state=="delete"?"DELETE FROM agenda WHERE id=$id":"UPDATE agenda SET state=$state WHERE id=$id AND state!='done'",new {state,id=m.Groups[2].Value});
            return new(n==1?"Schedule updated.":"Check the schedule number.",Intent:"schedule",Ok:n==1);
        }
        if(Regex.IsMatch(s,@"^(list schedules|शेड्यूल दिखाओ)$",RegexOptions.IgnoreCase))return new(string.Join("\n",All().Take(12).Select(x=>$"{x.Id} · {x.State} · {x.At:dd MMM HH:mm} · {x.Body}")) is {Length:>0} list?list:"No schedules.",Intent:"schedule");
        return null;
    }
    public async Task Due()
    {
        if(k.Guardian.Halted)return;
        var now=k.Clock.Now;
        foreach(var e in All().Where(x=>x.State=="active"&&x.At<=now)){
            var at=e.At;
            if(e.Cycle>0)do{at=new DateTimeOffset(DateTime.SpecifyKind(at.LocalDateTime.AddDays(e.Cycle),DateTimeKind.Unspecified));}while(at<=now);
            if(k.Db.Exec("UPDATE agenda SET at=$at,state=$next WHERE id=$id AND at=$old AND state='active' AND body=$body",new {at,next=e.Cycle==0?"done":"active",id=e.Id,old=e.At,body=e.Body})!=1)continue;
            k.Show(new("notice",[new Notice(e.Body,"normal")],null,25));
            k.Sound("reveal");
            if(now-e.At<TimeSpan.FromMinutes(2)&&Router.Read(e.Body)?.Name=="app.open" && k.Settings.Flag("agenda.launch") && !k.Guardian.Halted)
                await k.Assistant.Ask(e.Body,"schedule",false,k.Guardian.Stop);
            if(k.Voice!=null&&!k.Settings.Flag("voice.silent"))await k.Voice.Say(e.Body,k.Settings.Get("voice.replyLanguage","hi"),k.Guardian.Stop);
        }
    }
}