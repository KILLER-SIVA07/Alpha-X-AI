using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

// Runs public-feed collection only. Creating a post review remains a Chat operation.
sealed class DailyNewsSchedule<T> where T:class {
    public sealed class Settings {
        public bool enabled,paused;
        public string time="09:00",lastDay="";
    }
    readonly string path;
    readonly Func<T> collect;
    readonly object sync=new object();
    Settings settings;
    T latest;
    bool running;
    string outcome="";
    internal DailyNewsSchedule(string path,Func<T> collect){
        this.path=path;
        this.collect=collect;
    }
    internal T Latest{get{lock(sync)return latest;}}
    static DateTime TimeOf(string time){
        return DateTime.ParseExact(time,"HH:mm",CultureInfo.InvariantCulture);
    }
    Settings Read(){
        if(settings!=null)return settings;
        if(!Desk.Exists(path)){
            if(Desk.Exists(path+".previous"))throw new IOException();
            return settings=new Settings();
        }
        byte[] bytes=Desk.Bytes(path);
        if(bytes.Length>4096)throw new InvalidDataException();
        var saved=new JavaScriptSerializer{RecursionLimit=4}.Deserialize<Settings>(Encoding.UTF8.GetString(bytes));
        if(saved==null||saved.lastDay==null)throw new InvalidDataException();
        TimeOf(saved.time);
        if(saved.lastDay!="")DateTime.ParseExact(saved.lastDay,"yyyy-MM-dd",CultureInfo.InvariantCulture);
        return settings=saved;
    }
    void Write(Settings next){
        string folder=Path.GetDirectoryName(path);
        if(!Desk.Exists(folder))Directory.CreateDirectory(folder);
        Desk.SaveBlob(path,Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(next)),true);
        settings=next;
    }
    internal void Save(bool enabled,string time){
        TimeOf(time);
        lock(sync){
            var old=Read();
            if(old.enabled==enabled&&old.time==time)return;
            Write(new Settings{enabled=enabled,time=time,paused=old.paused,lastDay=old.lastDay});
        }
    }
    internal void Pause(bool paused){
        lock(sync){
            var old=Read();
            if(old.paused==paused)return;
            Write(new Settings{enabled=old.enabled,time=old.time,paused=paused,lastDay=old.lastDay});
        }
    }
    internal object Status(){
        lock(sync){
            try{
                var s=Read();
                return new {s.enabled,s.paused,s.time,s.lastDay,ready=latest!=null,
                    phase=running?"Checking":outcome,zone=TimeZoneInfo.Local.Id};
            }catch{
                return new {enabled=false,paused=true,time="09:00",lastDay="",ready=false,
                    phase="Schedule storage is unavailable. Keep the existing schedule files.",zone=TimeZoneInfo.Local.Id};
            }
        }
    }
    internal void Tick(DateTime now){
        lock(sync){
            try{
                var s=Read();
                if(running||!s.enabled||s.paused||now.TimeOfDay<TimeOf(s.time).TimeOfDay)return;
                string day=now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
                if(String.CompareOrdinal(day,s.lastDay)<=0)return;
                // Reserve the date before fetching. A crash cannot trigger a second run.
                Write(new Settings{enabled=s.enabled,time=s.time,paused=s.paused,lastDay=day});
                running=true;
            }catch{
                outcome="Could not verify the schedule. No check started.";
                return;
            }
        }
        try{
            var result=collect();
            lock(sync){
                latest=result;
                outcome=result==null?"The scheduled check produced no result.":"Scheduled check finished.";
            }
        }catch{
            lock(sync)outcome="Scheduled check failed. Use Check now to retry.";
        }finally{
            lock(sync)running=false;
        }
    }
}
