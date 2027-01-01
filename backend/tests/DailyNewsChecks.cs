using System;
using System.IO;
using D=System.Collections.Generic.Dictionary<string,object>;

partial class Desk {
    static void TestDailyNewsSchedule(){
        string directory=Path.Combine(Path.GetTempPath(),"AlphaNews-"+Guid.NewGuid().ToString("N"));
        string path=Path.Combine(directory,"schedule.json");
        Action<bool,string> check=(ok,label)=>{
            if(!ok)throw new InvalidOperationException(label);
            Console.WriteLine("PASS "+label);
        };
        int calls=0;
        Func<string> feeds=()=>{calls++;return "Synthetic daily brief";};
        var scheduled=new DailyNewsSchedule<string>(path,feeds);
        var day=new DateTime(2030,5,20,9,0,0);
        try{
            scheduled.Tick(day);
            check(calls==0&&!File.Exists(path),"Daily news starts disabled without writing settings");
            scheduled.Save(true,"09:00");
            scheduled.Tick(day.AddMinutes(-1));
            check(calls==0,"Daily news waits for the scheduled time");
            scheduled.Pause(true);
            scheduled.Tick(day);
            scheduled=new DailyNewsSchedule<string>(path,feeds);
            scheduled.Tick(day);
            check(calls==0&&(bool)Parse(Json(scheduled.Status()))["paused"],"Daily news pause survives restart");
            scheduled.Pause(false);
            scheduled.Tick(day);
            check(calls==1&&scheduled.Latest=="Synthetic daily brief","Daily news runs without a browser request");
            scheduled.Tick(day.AddHours(1));
            scheduled=new DailyNewsSchedule<string>(path,feeds);
            scheduled.Tick(day.AddHours(2));
            check(calls==1,"Daily news reservation prevents duplicates across restart");
            scheduled.Tick(day.AddDays(1));
            check(calls==2,"Daily news runs again on the next local date");
            scheduled.Save(false,"09:00");
            scheduled.Tick(day.AddDays(2));
            check(calls==2,"Disabled daily schedule does not collect");
            File.WriteAllText(path,"invalid");
            scheduled=new DailyNewsSchedule<string>(path,feeds);
            scheduled.Tick(day.AddDays(3));
            check(calls==2&&File.ReadAllText(path)=="invalid","Corrupt schedule is preserved and never runs");
        }finally{
            foreach(var name in new[]{path,path+".previous"})File.Delete(name);
            if(Directory.Exists(directory))Directory.Delete(directory);
        }
    }
}
