using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using D=System.Collections.Generic.Dictionary<string,object>;

public class Plan {
    public string id,title,time;
    public bool important;
}

partial class Desk {
    static readonly string Folder=Path.Combine(ProjectRoot,".desk-local");
    static string calendarPath=Path.Combine(Folder,"calendar.json");
    static List<Plan> demo=new List<Plan>();
    static D calendarReview;
    static string calendarReviewId;
    static DateTime calendarReviewExpires;
    internal static void ClearCalendarReview(){calendarReview=null;calendarReviewId=null;}
    const string Format="yyyy-MM-dd'T'HH:mm";
    static bool Valid(string title,string time){
        DateTime dt;
        return !String.IsNullOrWhiteSpace(title) && title.Length<=180 && !Regex.IsMatch(title,@"[\p{Cc}\u202A-\u202E\u2066-\u2069]") &&
            DateTime.TryParseExact(time,Format,CultureInfo.InvariantCulture,DateTimeStyles.None,out dt)
            && !TimeZoneInfo.Local.IsInvalidTime(dt) && !TimeZoneInfo.Local.IsAmbiguousTime(dt);
    }
    static bool ParseImportant(string input,out string title,out string time){
        title=time="";
        if(input.Length>300)return false;
        const string date=@"(?<date>\d{4}-\d\d-\d\d|\d{1,2} [A-Za-z]+ \d{4}|[A-Za-z]+ \d{1,2},? \d{4})";
        const string clock=@"(?<clock>\d{1,2}(?::\d\d)? ?[ap]m|\d{1,2}:\d\d)";
        const string stamp=date+@"(?:T| (?:at )?)"+clock;
        const string name=@"(?<title>.+?)";
        string command=Regex.Replace(input.Trim(),@"^mark (.+?) as important$","important $1",RegexOptions.IgnoreCase);
        var m=Regex.Match(command,@"^important[ :]+(?:"+stamp+" "+name+"|"+name+@" (?:on )?"+stamp+")$",RegexOptions.IgnoreCase);
        if(!m.Success)return false;
        title=m.Groups["title"].Value.Trim();
        if(Regex.IsMatch(title,@"\d[:/]\d|\d{4}-\d|\b(or|and then|tomorrow|today|instead|utc|gmt|ist|est|pst|am|pm|noon|midnight)\b|\d\s*[ap]m\b|^[+\-]|^(at|on|to)\b|\b(at|on|to)$",RegexOptions.IgnoreCase))return false;
        DateTime day,hour;
        var inv=CultureInfo.InvariantCulture;
        if(!DateTime.TryParseExact(m.Groups["date"].Value.Replace(",",""),new[]{"yyyy-MM-dd","d MMM yyyy","d MMMM yyyy","MMM d yyyy","MMMM d yyyy"},inv,DateTimeStyles.None,out day))return false;
        if(!DateTime.TryParseExact(m.Groups["clock"].Value.Replace(" ","").ToUpperInvariant(),new[]{"H:mm","h:mmtt","htt"},inv,DateTimeStyles.None,out hour))return false;
        time=day.ToString("yyyy-MM-dd",inv)+"T"+hour.ToString("HH:mm",inv);
        return Valid(title,time);
    }
    static object CalendarRequest(D d){
        string action=Str(d,"action");
        if(action=="cancel"){
            if(Str(d,"review")==calendarReviewId)ClearCalendarReview();
            return new {cancelled=true};
        }
        if(action=="review"){
            string change=Str(d,"change");
            if(change!="add"&&change!="edit"&&change!="remove")throw new FormatException();
            calendarReview=new D(d);
            calendarReview["action"]=change;
            calendarReviewId=Connections.RandomValue();
            calendarReviewExpires=DateTime.UtcNow.AddMinutes(2);
            return new {review=calendarReviewId};
        }
        if(action=="approve"){
            if(calendarReview==null||Str(d,"review")!=calendarReviewId||DateTime.UtcNow>=calendarReviewExpires)
                return new {question="Calendar review expired. Nothing saved."};
            d=calendarReview;
            ClearCalendarReview();
        }else if(action=="add"||action=="edit"||action=="remove"){
            return new {question="Review this calendar change in Chat first. Nothing saved."};
        }else if(action=="important")ClearCalendarReview();
        if(audit)return CalendarChange(d,demo);
        using(CalendarLock())return CalendarChange(d,OpenCalendar());
    }
    static object CalendarChange(D d,List<Plan> list){
        string action=Str(d,"action"),title=Str(d,"title").Trim(),time=Str(d,"time");

        if(action=="due")return new {events=DuePlans(list,DateTime.Now)};
        if(action=="remove"||action=="edit"){
            var current=list.SingleOrDefault(p=>p.id==Str(d,"id"));
            if(current==null||current.time!=Str(d,"beforeTime")||current.title!=Str(d,"beforeTitle")||
                !d.ContainsKey("beforeImportant")||!Object.Equals(current.important,d["beforeImportant"]))
                return new {question="The event changed or was removed. Refresh Plan and review again. Nothing saved."};
            if(action=="remove")list.Remove(current);
            else{
                if(!Valid(title,time)||!d.ContainsKey("important")||!(d["important"] is bool))
                    return new {question="Enter a title and an unambiguous local date and time. Nothing saved."};
                if(list.Any(p=>p!=current&&p.time==time&&String.Equals(p.title,title,StringComparison.OrdinalIgnoreCase)))
                    return new {question="That event already exists at this time. Nothing saved."};
                current.title=title;current.time=time;current.important=(bool)d["important"];
            }
            if(!audit)Store(list);
        }else if(action=="important"||action=="add"){
            bool explicitImportant=action=="important";
            bool star=explicitImportant||(d.ContainsKey("important")&&Object.Equals(d["important"],true));
            if(explicitImportant?!ParseImportant(Str(d,"text"),out title,out time):!Valid(title,time))
                return new {question="What is the event title, exact date and one local time? Use e.g. important 2030-05-20 14:30 Project review. Nothing saved."};
            var existing=list.FirstOrDefault(p=>p.time==time&&String.Equals(p.title,title,StringComparison.OrdinalIgnoreCase));
            if(existing==null)list.Add(new Plan{id=Guid.NewGuid().ToString("N"),title=title,time=time,important=star});
            else if(star)existing.important=true;
            if(!audit)Store(list);
        }else if(action!="list")throw new FormatException();
        return new {events=list.OrderBy(p=>p.time).ToArray(),time,title,audit,zone=TimeZoneInfo.Local.Id};
    }
    static Plan[] DuePlans(IEnumerable<Plan> list,DateTime now){
        return list.Where(p=>p.important).Where(p=>{
            DateTime at=DateTime.ParseExact(p.time,Format,CultureInfo.InvariantCulture);
            return at<=now&&at>now.AddMinutes(-15);
        }).OrderBy(p=>p.time).ToArray();
    }
    // Test processes share only a synthetic fixture identified by a GUID.
    static void CalendarFixture(string[] args){
        calendarPath=Path.Combine(Path.GetTempPath(),"alpha-fixture-"+Guid.ParseExact(args[1],"N").ToString("N")+".json");
        try{
            var request=Parse(Console.ReadLine());
            if(Str(request,"fixtureReviewed")=="yes"){
                request["change"]=Str(request,"action");
                request["action"]="review";
                var ticket=Parse(Json(CalendarRequest(request)));
                request=new D{{"action","approve"},{"review",Str(ticket,"review")}};
            }
            Console.WriteLine(Json(CalendarRequest(request)));
        }
        catch(IOException e){Console.Error.WriteLine("Fixture IO "+e.HResult);throw;}
    }
    static void TestCalendar(){
        string id=Guid.NewGuid().ToString("N");
        string path=Path.Combine(Path.GetTempPath(),"alpha-fixture-"+id+".json");
        Func<string,string,D> request=(action,value)=>{
            var info=new System.Diagnostics.ProcessStartInfo(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName,"calendar-fixture "+id){
                UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};
            Isolate(info);
            using(var child=System.Diagnostics.Process.Start(info)){
                var input=action=="change"||action=="direct"?Parse(value):Parse(Json(new {mode="calendar",action,text=value,id=value,title="Workshop",time="2030-05-20T14:30"}));
                if(action!="direct"&&new[]{"add","edit","remove"}.Contains(Str(input,"action")))input["fixtureReviewed"]="yes";
                child.StandardInput.WriteLine(Json(input));
                child.StandardInput.Close();
                string answer=child.StandardOutput.ReadToEnd();
                child.WaitForExit();
                if(child.ExitCode!=0){
                    string error=child.StandardError.ReadToEnd().Trim();
                    if(error!="ArgumentException")Console.Error.WriteLine("Fixture "+action+" "+error);
                    throw new IOException();
                }
                return Parse(answer);
            }
        };
        Action<bool,string> check=(ok,label)=>{
            Console.WriteLine((ok?"PASS ":"FAIL ")+label);
            if(!ok)throw new Exception();
        };
        Func<object[]> reload=()=>(object[])request("list","")["events"];
        try{
            check(reload().Length==0,"empty calendar");
            var due=DuePlans(new[]{
                new Plan{id="due",time="2030-05-20T14:30",important=true},
                new Plan{id="past",time="2030-05-20T14:25",important=true},
                new Plan{id="future",time="2030-05-20T14:41",important=true},
                new Plan{id="ordinary",time="2030-05-20T14:39"}
            },new DateTime(2030,5,20,14,40,0));
            check(due.Length==1&&due[0].id=="due","Reminder window excludes unmarked, future and stale events");
            audit=true;
            try{
                var draft=new D{{"action","review"},{"change","add"},{"title","Approved fixture"},{"time","2030-05-20T14:30"}};
                var consent=Parse(Json(CalendarRequest(draft)));
                var approval=new D{{"action","approve"},{"review",Str(consent,"review")},{"title","Changed in transit"}};
                CalendarRequest(approval);
                check(demo.Single().title=="Approved fixture","Calendar approval uses the frozen draft");
                check(Parse(Json(CalendarRequest(approval))).ContainsKey("question"),"Calendar approval cannot be replayed");
                consent=Parse(Json(CalendarRequest(draft)));
                CalendarRequest(new D{{"action","cancel"},{"review",Str(consent,"review")}});
                check(Parse(Json(CalendarRequest(new D{{"action","approve"},{"review",Str(consent,"review")}}))).ContainsKey("question"),"Canceled calendar review cannot execute");
            }finally{audit=false;demo.Clear();ClearCalendarReview();}
            foreach(string input in new[]{"important workshop","important 2030-05-20 Workshop","important 12/09/2030 16:00 Workshop","important 2030-02-29 09:00 Workshop","important 2030-05-20 13:00 or 14:30 Workshop","important 2030-05-20 25:00 Workshop","important 2030-05-20 14:30"})
                check(request("important",input).ContainsKey("question"),input);
            check(!File.Exists(path),"clarifications do not write");
            check(request("direct",Json(new {action="add",title="Unreviewed",time="2030-05-20T14:30"})).ContainsKey("question")&&!File.Exists(path),"Direct calendar writes require review");
            request("add","");
            check(reload().Length==1,"manual event survives restart");
            request("important","important Workshop on 20 May 2030 at 2:30 PM");
            var first=reload();
            check(first.Length==1&&(bool)((D)first[0])["important"],"upgrade existing event without duplicate");
            request("important","important 2028-02-29 09:00 Earlier");
            var list=reload();
            check(list.Length==2&&Str((D)list[0],"title")=="Earlier","chronological order and leap day");
            string target=Str((D)list[0],"id");
            Func<string,string,string,D> edit=(name,stamp,op)=>request("change",Json(new {action=op,id=target,beforeTitle="Earlier",beforeTime="2028-02-29T09:00",beforeImportant=true,title=name,time=stamp,important=false}));
            check(edit("Workshop","2030-05-20T14:30","edit").ContainsKey("question"),"Reject duplicate edit");
            check(edit("Changed","2031-02-29T09:00","edit").ContainsKey("question"),"Reject invalid edit");
            edit("Changed","2029-01-01T12:00","edit");
            var changed=(D)reload()[0];
            check(Str(changed,"id")==target&&Str(changed,"title")=="Changed"&&Str(changed,"time")=="2029-01-01T12:00"&&!(bool)changed["important"],"Reviewed fields survive restart with stable ID");
            check(edit("Old","2029-04-01T12:00","edit").ContainsKey("question"),"Reject stale edit");
            check(edit("","","remove").ContainsKey("question"),"Reject stale removal");
            request("change",Json(new {action="remove",id=target,beforeTitle="Changed",beforeTime="2029-01-01T12:00",beforeImportant=false}));
            check(reload().Length==1&&Str((D)reload()[0],"title")=="Workshop","removal survives restart");
            request("important","Mark team check-in on June 3, 2031 at 9 AM as important");
            var later=reload();
            check(later.Length==2&&Str((D)later[1],"time")=="2031-06-03T09:00","English date and AM time");
            File.WriteAllText(path,"invalid");
            bool refused=false;
            try{request("add","");}catch(IOException){refused=true;}
            check(refused&&File.ReadAllText(path)=="invalid","preserve unreadable data");
        }finally{foreach(var ext in new[]{"",".lock",".previous"})if(File.Exists(path+ext))File.Delete(path+ext);}
    }
}

