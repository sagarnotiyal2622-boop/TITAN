using Titan.Core;
using Titan.Core.Store;
using Titan.Core.Mind;
namespace Titan.Service;
public static class Recovery
{
    static readonly object Sync=new();
    static string Folder=>Paths.In("backups");
    public static string[] Files()=>Directory.Exists(Folder)?Directory.GetFiles(Folder,"titan-*.db").OrderDescending().ToArray():[];
    static void Snapshot(Db db,string target)
    {
        Directory.CreateDirectory(Folder);
        var temp=target+"."+Guid.NewGuid()+".partial";
        db.BackupTo(temp);
        File.Move(temp,target,true);
    }
    public static void Daily(Kernel k)
    {
        lock(Sync){
            var day=k.Clock.Now.LocalDateTime.ToString("yyyy-MM-dd");
            if(!Files().Any(f=>Path.GetFileName(f).StartsWith("titan-"+day)))Snapshot(k.Db,Path.Combine(Folder,$"titan-{day}-{k.Clock.Now:HHmmss}.db"));
            foreach(var file in Files().Skip(7))File.Delete(file);
        }
    }
    public static void Restore(Db db,string name,bool settingsOnly=false)
    {
        lock(Sync){
            string path=settingsOnly?Path.Combine(Folder,"healthy.db"):Files().Single(f=>Path.GetFileName(f)==name);
            if(!File.Exists(path)||File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new IOException("Backup unavailable.");
            Snapshot(db,Path.Combine(Folder,"before-restore.db"));
            db.Exec("ATTACH DATABASE $path AS saved",new{path});
            try{
                if(db.Scalar("PRAGMA saved.quick_check")?.ToString()!="ok"||!Equals(db.Scalar("PRAGMA saved.user_version"),db.Scalar("PRAGMA main.user_version")))throw new InvalidOperationException("Incompatible backup.");
                string[] tables=settingsOnly?["settings"]:["entities","links","facts","facts_fts","tasks","deps","deals","payments","settings","agenda","reminders","workflows"];
                db.Tx(()=>{
                    foreach(var table in tables.Reverse())db.Exec($"DELETE FROM main.{table}");
                    foreach(var table in tables)db.Exec($"INSERT INTO main.{table} SELECT * FROM saved.{table}");
                    if(!settingsOnly)db.Exec("UPDATE agenda SET state='paused' WHERE state='active' AND body LIKE 'open %'; DELETE FROM settings WHERE key='agenda.launch'");
                    db.Exec("DELETE FROM settings WHERE key IN ('mind.cloud','voice.provider','planner.auto'); INSERT OR REPLACE INTO settings VALUES('voice.provider','local',0),('offline.strict','true',0)");
                });
            }finally{ db.Exec("DETACH DATABASE saved"); }
        }
    }
    public static bool Begin()
    {
        var marker=Paths.In("starting.flag");var old=File.Exists(marker);
        File.WriteAllText(marker,DateTimeOffset.Now.ToString("O"));
        if(!old||!File.Exists(Path.Combine(Folder,"healthy.db")))return false;
        try{using var db=new Db(Paths.In("titan.db"));Restore(db,"",true);return true;}
        catch(Exception e){Log.Error("config recovery",e);return false;}
    }
    public static void Healthy(Kernel k){
        lock(Sync){Snapshot(k.Db,Path.Combine(Folder,"healthy.db"));File.Delete(Paths.In("starting.flag"));}
    }
}
