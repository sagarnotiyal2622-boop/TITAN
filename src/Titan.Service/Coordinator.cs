using Titan.Core;
using Titan.Core.Mind;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
namespace Titan.Service;
public sealed partial class Assistant
{
    string RecallLines(string text)
    {
        var q=text;
        foreach(var group in new[]{"नाम name naam","काम job profession work","पसंद favourite favorite like pasand","घर home address city शहर","birthday born जन्मदिन","deadline due तारीख","दोस्त friend dost","routine schedule आदत","language भाषा"})
            if(group.Split().Any(w=>text.Contains(w,StringComparison.OrdinalIgnoreCase)))q=group+" "+q;
        return string.Join("\n",k.Memory.Search(q,6).Where(r=>r.Fact.Origin==Origin.Owner)
            .Select(r=>$"{r.Entity.Name} {r.Fact.Key} = {r.Fact.Value}").Take(3).Select(x=>x[..Math.Min(200,x.Length)]));
    }

    async Task<Reply> Coordinate(string task,string lang,CancellationToken c)
    {
        var coding=task.StartsWith("code:",StringComparison.OrdinalIgnoreCase);
        var labels=coding?new[]{"Design","Write code","Review and correct"}:new[]{"Plan","Solve","Check and summarize"};
        var chain=new List<string>();
        var prompt=task;
        using var time=CancellationTokenSource.CreateLinkedTokenSource(c);
        time.CancelAfter(TimeSpan.FromMinutes(3));
        for(int i=0;i<3;i++)
        {
            var choices=i switch {0=>new[]{"gemini","anthropic","openai"},1=>new[]{"anthropic","openai","groq"},_=>new[]{"openai","gemini","anthropic"}};
            var provider=k.Cloud.Available && !k.Cloud.Private && k.Settings.Get("mind.prefer")=="cloud" ?
                choices.Concat(new[]{k.Cloud.Id}).Distinct().Select(Provider.Of).FirstOrDefault(p=>p!=null && (p.Id==k.Cloud.Id || k.Settings.Flag("route."+p.Id)) && k.Cloud.Ready(p)):null;
            if(provider==null && !k.Local.Available)return new("Enable a local model or an online provider in AI.",Ok:false);
            var who=provider?.Name??"Local";
            k.Steps("TITAN · "+who,labels,i);
            var goal=i==0?"Write a concise numbered plan with 2 to 4 steps.":i==1?"Carry out the reasoning or write the requested code using that plan.":"Review the proposed solution. Give the full corrected answer. For code return only complete runnable source, no markdown.";
            var messages=new JsonArray{
                new JsonObject{["role"]="system",["content"]=goal+" Do not claim to run software or perform external actions. Reply in the user's language."},
                new JsonObject{["role"]="user",["content"]=prompt}};
            var raw=provider!=null?await k.Cloud.Route(provider,messages,time.Token):await k.Local.Chat(messages,null,false,i==0?160:700,null,time.Token);
            var line=raw.GetProperty("choices")[0].GetProperty("message").Str("content")?.Trim();
            if(string.IsNullOrEmpty(line)||raw.GetProperty("choices")[0].Str("finish_reason")=="length" && i==2)return new("Incomplete response at "+labels[i]+". Try a smaller task.",Ok:false);
            chain.Add(line);
            labels[i]+=" · "+who;
            if(i==0)k.Show(Note(line,"normal",24));
            prompt=task+"\nPlan:\n"+chain[0]+(i==1?"\nProposed solution:\n"+line:"");
        }
        k.Steps("Review complete",labels,3,"done");
        return new(chain[2],Note(chain[2],"normal",32),lang,"planner",true);
    }
}