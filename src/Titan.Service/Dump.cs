using Titan.Core;
using Titan.Core.Mind;
using Titan.Core.Store;
using System.Text.RegularExpressions;
namespace Titan.Service;
public sealed partial class Assistant
{
    Reply? Dump(string text,string lang)
    {
        var prefix=Regex.Match(text,@"^(?:brain[ -]?dump|note down|मेरे काम|नोट करो|काम लिखो)[: ,]+",RegexOptions.IgnoreCase);
        var raw=text[prefix.Length..].Trim();
        var tomorrow=Regex.IsMatch(raw,@"^(?:कल|kal|tomorrow) ",RegexOptions.IgnoreCase);
        var pieces=Regex.Split(raw,@"\s+(?:aur|और|and then|and|फिर)\s+|[,;\n]+",RegexOptions.IgnoreCase);
        if(!prefix.Success && !(tomorrow && pieces.Length>1 && Regex.IsMatch(raw,@"करन|karn|लिखन|likhn|need to|have to",RegexOptions.IgnoreCase)))return null;
        if(k.Guardian.Halted||pieces.Length>15||Sensitive("tasks "+raw))return new("Please use a short, non-sensitive task list.",Ok:false);
        var saved=new List<string>();
        var now=k.Clock.Now;
        DateTimeOffset? due=null;
        k.Db.Tx(()=>{
            foreach(var item in pieces){
                var part=item.Trim().TrimEnd('.','।','!');
                var when=Regex.Match(part,@"^(?:(कल|kal|tomorrow|आज|aaj|today)\s+)?(?:(सुबह|subah|morning|शाम|shaam|sham|evening|रात|raat|night)\s+)?(?:ko |को )?(?:(\d{1,2}):(\d{2}) )?",RegexOptions.IgnoreCase);
                if(when.Groups[1].Success||when.Groups[2].Success||when.Groups[3].Success){
                    var day=now.LocalDateTime.Date.AddDays(Regex.IsMatch(when.Value,"कल|kal|tomorrow",RegexOptions.IgnoreCase)?1:0);
                    var hour=when.Groups[3].Success?int.Parse(when.Groups[3].Value):when.Groups[2].Value.ToLowerInvariant() switch{"शाम" or "shaam" or "sham" or "evening"=>18,"रात" or "raat" or "night"=>21,_=>9};
                    var minute=when.Groups[4].Success?int.Parse(when.Groups[4].Value):0;
                    if(hour>23||minute>59)throw new ArgumentException("Invalid time");
                    due=new DateTimeOffset(day.AddHours(hour).AddMinutes(minute));
                    if(due<=now)due=null;
                }
                var title=Regex.Replace(part[when.Length..],@"\s+(?:hai|है)$","").Trim();
                if(title.Length<2)continue;
                if(title.Length>400)throw new ArgumentException("Shorten the note.");
                k.Work.Add(title,due:due);
                Remember("Task · "+title,false,lang);
                if(due!=null)k.Agenda.Parse($"schedule {due:yyyy-MM-dd HH:mm} Task · {title}");
                saved.Add("• "+title+(due==null?"":$" · {due:dd MMM HH:mm}"));
            }
        });
        var result=string.Join("\n",saved);
        return saved.Count==0?new("What should I note?",Ok:false):new(result,Note(result,"normal",30),lang,"brain.dump");
    }
}