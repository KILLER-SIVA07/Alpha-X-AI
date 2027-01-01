using System;
using System.Net;
using System.Linq;
using System.Collections.Generic;
using D=System.Collections.Generic.Dictionary<string,object>;

// In-memory, authenticated-session only. No user-supplied URLs or post IDs.
class FollowUp:Mcp {
    class Watch {
        public string id,subject,status="Unavailable",activity="Unavailable",last="Pending",lastActivity="Pending";
        public DateTime due;
    }
    internal sealed class Failure:Exception {
        internal int status;
        internal string retry;
    }
    readonly List<Watch> watches=new List<Watch>();
    internal string permission;
    internal bool paused;
    bool statusDenied,activityDenied;
    internal bool CanStatus(Connections.Account a){
        return (permission=="followStatus"||permission=="followBoth")&&a.readPosts&&!statusDenied;
    }
    internal bool CanActivity(Connections.Account a){
        return (permission=="followActivity"||permission=="followBoth")&&a.readActivity&&!activityDenied;
    }
    DateTime cooling;
    internal Func<DateTime> clock=()=>DateTime.UtcNow;
    internal Func<string,string,string,D> get=Get;
    internal void Clear(){
        watches.Clear();paused=statusDenied=activityDenied=false;
    }
    internal void Track(Connections.Account member,string id){
        if(!watches.Any(w=>w.id==id))
            watches.Add(new Watch{id=id,subject=member.subject,due=clock().AddMinutes(5)});
    }
    static D Get(string url,string token,string version){
        var r=(HttpWebRequest)WebRequest.Create(url);
        r.AllowAutoRedirect=false;r.Timeout=r.ReadWriteTimeout=10000;
        r.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        r.Headers["Authorization"]="Bearer "+token;
        r.Headers["LinkedIn-Version"]=version;
        r.Headers["X-Restli-Protocol-Version"]="2.0.0";
        try{
            using(var res=(HttpWebResponse)r.GetResponse()){
                if(res.StatusCode!=HttpStatusCode.OK)throw new Failure{status=(int)res.StatusCode};
                return Parse(Read(res.GetResponseStream()));
            }
        }catch(WebException ex){
            using(var res=ex.Response as HttpWebResponse){
                if(res==null)throw new Failure();
                throw new Failure{status=(int)res.StatusCode,retry=res.Headers["Retry-After"]};
            }
        }
    }
    static string Count(D row,string field,string key){
        var obj=row.ContainsKey(field)?row[field] as D:null;
        if(obj==null||!obj.ContainsKey(key)||!(obj[key] is int)||(int)obj[key]<0)return "unavailable";
        return obj[key].ToString();
    }
    string Fetch(Watch w,Connections.Account a,string version,bool activity){
        string path=activity?"socialActions/":"posts/";
        string url="https://api.linkedin.com/rest/"+path+Uri.EscapeDataString(w.id)+(activity?"":"?viewContext=AUTHOR");
        try{
            var data=get(url,a.Open(),version);
            if(data==null||data.ContainsKey("error"))return "Unavailable";
            if(activity){
                if(Str(data,"target")!=w.id)return "No verified activity summary";
                w.lastActivity=clock().ToString("u");
                return "Likes "+Count(data,"likesSummary","aggregatedTotalLikes")+
                    " · Comments "+Count(data,"commentsSummary","aggregatedTotalComments");
            }
            if(Str(data,"author")!="urn:li:person:"+a.subject||Str(data,"id")!=w.id)return "Identity mismatch or unavailable";
            string state=Str(data,"lifecycleState");
            if(!System.Text.RegularExpressions.Regex.IsMatch(state,"^[A-Z_]{1,48}$"))return "Status unavailable";
            w.last=clock().ToString("u");
            return state;
        }catch(Failure ex){
            if(ex.status==429){
                var min=clock().AddMinutes(15);
                var retry=Providers.Retry(ex.retry,clock());
                cooling=min>retry?min:retry;
                return "Rate limited";
            }
            if(ex.status==401||ex.status==403){
                if(ex.status==401||activity)activityDenied=true;
                if(ex.status==401||!activity)statusDenied=true;
                return "Permission denied";
            }
            return "Request failed";
        }catch{return "No verified response";}
    }
    internal object Check(Connections.Account a,string version,bool poll){
        if(a.service!="linkedin"||a.expires<=clock())throw new InvalidOperationException();
        var rows=watches.Where(w=>w.subject==a.subject).OrderBy(w=>w.due).ToList();
        if(poll&&!paused&&(CanStatus(a)||CanActivity(a))&&clock()>=cooling){
            // At most one due post per tick; the shared cooldown also gates the second endpoint.
            var w=rows.FirstOrDefault(item=>item.due<=clock());
            if(w!=null){
                w.due=clock().AddMinutes(5);
                if(CanStatus(a))w.status=Fetch(w,a,version,false);
                if(CanActivity(a)&&clock()>=cooling)w.activity=Fetch(w,a,version,true);
            }
        }
        return new {paused,canStatus=CanStatus(a),canActivity=CanActivity(a),limitedUntil=cooling>clock()?cooling.ToString("u"):"",
            updates=rows.Select(w=>new {w.id,w.last,w.lastActivity,
                status=!a.readPosts?"No post read grant":statusDenied?"Permission denied":w.status,
                activity=!a.readActivity?"No activity grant":activityDenied?"Permission denied":w.activity,
                next=paused||(!CanStatus(a)&&!CanActivity(a))?"":(cooling>w.due?cooling:w.due).ToString("u")
            }).ToArray()};
    }
}
