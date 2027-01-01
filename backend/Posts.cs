using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using D=System.Collections.Generic.Dictionary<string,object>;

class Posts:Mcp {
    internal readonly FollowUp follow=new FollowUp();
    internal string version;
    internal bool Enabled {get{return version!=null && Regex.IsMatch(version,@"^20\d\d(0[1-9]|1[012])$");}}
    internal class Story {
        internal string title,date,url,category,publisher;
        internal bool draftEligible;
        internal DateTime published;
        internal string Citation {get{return date+" UTC\n"+url;}}
    }
    class Draft {
        internal string key,caption,alt;
        internal byte[] png;
        internal Story[] items;
        internal DateTime until;
    }
    sealed class Pending {
        internal Draft draft;
        internal string caption,review,commentary,digest;
        internal Connections.Account member;
        internal bool monitor;
        internal DateTime expiry;
    }
    readonly List<Draft> drafts=new List<Draft>();
    Pending pending;
    internal void Cancel(){pending=null;}
    internal void Cancel(string nonce){if(pending!=null && pending.review==nonce)Cancel();}
    internal void Clear(){Cancel();drafts.Clear();follow.Clear();}
    static void Need(bool ok){if(!ok)throw new InvalidOperationException();}
    static byte[] Cover(Story lead){
        using(var bmp=new Bitmap(1200,627))
        using(var g=Graphics.FromImage(bmp))
        using(var large=new Font("Segoe UI",50,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var small=new Font("Segoe UI",27,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var mint=new SolidBrush(Color.FromArgb(165,237,213)))
        using(var format=new StringFormat{Trimming=StringTrimming.EllipsisWord,FormatFlags=StringFormatFlags.LineLimit})
        using(var output=new MemoryStream()){
            g.Clear(Color.FromArgb(17,40,59));
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.DrawString(lead.category.ToUpperInvariant(),small,mint,68,55);
            g.FillRectangle(mint,72,121,90,5);
            g.DrawString(lead.title,large,Brushes.White,new RectangleF(66,158,1060,318),format);
            g.DrawString(new Uri(lead.url).Host+"     /     "+lead.date+" UTC",small,mint,68,512);
            bmp.Save(output,ImageFormat.Png);return output.ToArray();
        }
    }
    internal object Prepare(IEnumerable<Story> source){
        var now=DateTime.UtcNow;
        var list=source.Where(x=>x.published<=now&&x.published>=now.AddHours(-48))
            .OrderByDescending(x=>x.published).GroupBy(x=>x.url).Select(x=>x.First()).ToArray();
        if(list.Length==0)return null;
        var first=list[0];
        var second=list.FirstOrDefault(x=>x.category!=first.category);
        var items=second==null?new[]{first}:new[]{first,second};
        string question=first.category=="Technology"?"What would you test before adopting this at work?":
            first.category=="Health & life"?"What evidence would help you decide whether to change a daily habit?":
            first.category=="Science"?"What would you want researchers to investigate next?":
            "Which consequences should we be watching for over the next few days?";
        var draft=new Draft{key=Connections.RandomValue(),items=items,png=Cover(first),
            alt=first.title+" | "+new Uri(first.url).Host+" | "+first.date,
            until=items.Min(x=>x.published).AddHours(48)};
        string focus=first.category=="Technology"?"I’m looking at what this could change for the people using the technology, and how we would measure that change.":
            first.category=="Health & life"?"Before changing a routine, I’d want to know who the findings apply to and what the evidence actually shows.":
            first.category=="Science"?"What interests me here is the next test. What could confirm the finding, and what might change our understanding?":
            "The part I’ll be following is how this affects people’s day-to-day decisions.";
        draft.caption=first.title+"\n\n"+focus+"\n\n"+first.Citation+
            (second==null?"":"\n\nAlso on my reading list — "+second.title+"\n"+second.Citation)+"\n\n"+question;
        if(draft.alt.Length>119)draft.alt=draft.alt.Substring(0,118)+"…";
        drafts.RemoveAll(x=>x.until<=now);
        if(drafts.Count>=8)drafts.RemoveAt(0);
        drafts.Add(draft);
        return new {id=draft.key,text=draft.caption,alt=draft.alt,png=Convert.ToBase64String(draft.png)};
    }
    static void Validate(Connections.Account a,Draft draft,string text){
        Need(a.service=="linkedin"&&a.sharing&&a.expires>DateTime.UtcNow&&Regex.IsMatch(a.subject,@"^[A-Za-z0-9_-]+$"));
        Need(draft.until>DateTime.UtcNow&&text.Length<=2800&&draft.items.All(x=>text.Contains(x.Citation))&&text.Contains(draft.items[0].title));
    }
    internal object Review(Connections.Account a,string key,string text,bool monitor=false){
        Cancel();
        Need(Enabled);
        Need(!monitor || follow.CanStatus(a) || follow.CanActivity(a));
        var draft=drafts.Single(x=>x.key==key);
        Validate(a,draft,text);
        var commentary=Plain(text);
        string digest;
        using(var sha=System.Security.Cryptography.SHA256.Create()){
            digest=BitConverter.ToString(sha.ComputeHash(Body(new {subject=a.subject,commentary,
                audience="PUBLIC",alt=draft.alt,media=Convert.ToBase64String(draft.png)}))).Replace("-","");
        }
        pending=new Pending{draft=draft,caption=text,commentary=commentary,digest=digest,member=a,
            review=Connections.RandomValue(),expiry=DateTime.UtcNow.AddMinutes(2),monitor=monitor};
        return new {review=pending.review,member=a.label,subject=a.subject,caption=text,image=Convert.ToBase64String(draft.png),alt=draft.alt,monitor};
    }
    // Reserve a unique member/content pair before the first network write. Never retry an uncertain outcome.
    internal Action<string> reserve=Reserve;
    internal Func<string,bool> previousAttempt=hash=>File.Exists(Path.Combine(Desk.ProjectRoot,".desk-local","post-attempts",hash));
    static void Reserve(string hash){
        string dir=Path.Combine(Desk.ProjectRoot,".desk-local","post-attempts");
        Directory.CreateDirectory(dir);
        using(var f=new FileStream(Path.Combine(dir,hash),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            f.WriteByte(1);f.Flush(true);
        }
    }
    const string Init="https://api.linkedin.com/rest/images?action=initializeUpload";
    const string Create="https://api.linkedin.com/rest/posts";
    internal delegate string Wire(string url,string method,string token,string apiVersion,byte[] bytes);
    internal Wire wire=Request;
    static string Request(string url,string method,string token,string apiVersion,byte[] bytes){
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.Method=method;req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=20000;
        req.KeepAlive=false;req.AllowWriteStreamBuffering=false;
        req.Headers["Authorization"]="Bearer "+token;
        req.ContentType=method=="PUT"?"image/png":"application/json";
        if(method=="POST"){
            req.Headers["LinkedIn-Version"]=apiVersion;
            req.Headers["X-Restli-Protocol-Version"]="2.0.0";
        }
        req.ContentLength=bytes.Length;
        using(var s=req.GetRequestStream())s.Write(bytes,0,bytes.Length);
        using(var response=(HttpWebResponse)req.GetResponse()){
            int status=(int)response.StatusCode;
            if(url==Create){Need(status==201);return response.Headers["x-restli-id"]??"";}
            Need(status==200||status==201);
            return url==Init?Read(response.GetResponseStream()):"";
        }
    }
    static byte[] Body(object data){return Encoding.UTF8.GetBytes(Json(data));}
    static string Plain(string input){
        var text=new StringBuilder();
        foreach(char c in input){
            if(@"|{}@[]()<>#\*_~".Contains(c))text.Append('\\');
            text.Append(c);
        }
        return text.ToString();
    }
    internal object Publish(Connections.Account member,string nonce,string key,string caption){
        var p=pending;Cancel();
        Need(Enabled&&p!=null&&p.member==member&&p.review==nonce&&p.expiry>DateTime.UtcNow&&p.draft.key==key&&p.caption==caption);
        Validate(member,p.draft,caption);
        Need(!p.monitor || follow.CanStatus(member) || follow.CanActivity(member));
        string author="urn:li:person:"+member.subject;
        using(var sha=System.Security.Cryptography.SHA256.Create()){
            string legacy=BitConverter.ToString(sha.ComputeHash(Body(new {author,caption}))).Replace("-","");
            Need(!previousAttempt(legacy));
        }
        reserve(p.digest);
        drafts.Remove(p.draft);
        try{
            var init=Parse(wire(Init,"POST",member.Open(),version,Body(new{initializeUploadRequest=new{owner=author}})));
            var value=(D)init["value"];
            var target=new Uri(Str(value,"uploadUrl"));
            string urn=Str(value,"image");
            Need(target.Scheme=="https"&&target.Host=="www.linkedin.com"&&target.IsDefaultPort&&target.UserInfo==""&&
                target.AbsolutePath.StartsWith("/dms-uploads/",StringComparison.Ordinal)&&Regex.IsMatch(urn,@"^urn:li:image:[A-Za-z0-9_-]+$"));
            wire(target.AbsoluteUri,"PUT",member.Open(),version,p.draft.png);
            var post=new {author,commentary=p.commentary,visibility="PUBLIC",
                distribution=new {feedDistribution="MAIN_FEED",targetEntities=new object[0],thirdPartyDistributionChannels=new object[0]},
                content=new {media=new {id=urn,altText=p.draft.alt.Substring(0,Math.Min(p.draft.alt.Length,119))}},
                lifecycleState="PUBLISHED",isReshareDisabledByAuthor=false};
            string id=wire(Create,"POST",member.Open(),version,Body(post));
            Need(Regex.IsMatch(id,@"^urn:li:(share|ugcPost):[0-9]+$"));
            if(p.monitor)follow.Track(member,id);
            return new {accepted=true,id,monitor=p.monitor};
        }catch{return new {accepted=false};}
    }
    internal static void Test(){
        Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception();Console.WriteLine("PASS "+name);};
        Action<Action,string> deny=(fn,name)=>{
            try{fn();}catch(InvalidOperationException){check(true,name);return;}
            throw new Exception();
        };
        var gate=new AccountGate{owner="fixture",linkedReady=true};
        check(Plain("A (B) @C #D_E")==@"A \(B\) \@C \#D\_E","LinkedIn literal punctuation escaping");
        var posts=gate.posts;
        var seen=new HashSet<string>();
        posts.reserve=hash=>Need(seen.Add(hash));
        posts.previousAttempt=hash=>false;
        int calls=0;
        bool unsafeHost=false,timeout=false,bodyOk=true;
        string expected="",image="",identity="fixture";
        posts.wire=(url,method,token,v,bytes)=>{
            calls++;
            bodyOk&=token=="synthetic-sharing";
            if(url==Init){
                bodyOk&=method=="POST"&&Encoding.UTF8.GetString(bytes).Contains("urn:li:person:fixture");
                return Json(new {value=new {image="urn:li:image:fixture",uploadUrl=unsafeHost?"https://example.org/upload":"https://www.linkedin.com/dms-uploads/example"}});
            }
            if(method=="PUT"){bodyOk&=Convert.ToBase64String(bytes)==image;return "";}
            var body=Parse(Encoding.UTF8.GetString(bytes));
            bodyOk&=url==Create&&method=="POST"&&Str(body,"author")=="urn:li:person:fixture"&&Str(body,"visibility")=="PUBLIC"&&Str(body,"commentary")==expected;
            if(timeout)throw new TimeoutException();
            return "urn:li:share:123";
        };
        gate.client.send=(url,token,form)=>new D{{"sub",identity},{"email_verified",true},{"email","owner@example.org"},{"name","Fixture"}};
        gate.authorize=kind=>gate.client.Accept(kind,new D{{"scope",Connections.Scope(kind)},{"access_token",kind=="followBoth"?"synthetic-sharing":"synthetic-"+kind},{"token_type","Bearer"},{"expires_in",3600}});
        bool watch=false;
        string cookie="",id="",key="",caption="",ticket="";
        Func<string,D> run=action=>{
            string header;
            var d=new D{{"action",action},{"account",id},{"draft",key},{"caption",caption},{"review",ticket},{"confirm",action=="publish"?"publish-public-personal":action}};
            d["monitor"]=watch?"yes":"no";
            var answer=gate.Handle(d,cookie,out header);
            if(action=="signin")cookie=header.Substring(12).Split(';')[0];
            return Parse(Json(answer));
        };
        string xml="<rss><channel><item><title>Fixture research</title><link>https://www.nasa.gov/test</link><pubDate>"+DateTime.UtcNow.AddHours(-1).ToString("R")+"</pubDate></item></channel></rss>";
        var story=Desk.Feed(xml,"nasa.gov","Science").Single();
        Action generate=()=>{
            var data=Parse(Json(posts.Prepare(new[]{story,story})));
            key=Str(data,"id");caption=Str(data,"text");image=Str(data,"png");
        };
        generate();
        check(caption.Contains(story.Citation)&&caption.Split(new[]{story.url},StringSplitOptions.None).Length==2,"Sourced dated caption with duplicate removed");
        using(var ms=new MemoryStream(Convert.FromBase64String(image)))
        using(var png=Image.FromStream(ms))check(png.Width==1200&&png.Height==627,"Local headline PNG decoded");
        check(posts.Prepare(new[]{new Story{published=DateTime.UtcNow.AddDays(-3)}})==null,"Stale story skipped");
        deny(()=>run("publish"),"Disconnected");
        run("signin");run("linkedin");
        id=gate.client.accounts.Single(x=>x.Value.service=="linkedin").Key.ToString();
        deny(()=>run("sharing"),"Publishing disabled by default");
        posts.version="202601";
        deny(()=>run("reviewPost"),"Identity alone insufficient");
        identity="other";
        deny(()=>run("sharing"),"Reject change of LinkedIn member");
        identity="fixture";run("sharing");
        check(((object[])run("updates")["updates"]).Length==0,"No follow-up without a verified post");
        watch=true;
        deny(()=>run("reviewPost"),"Posting alone cannot authorize monitoring");
        posts.follow.permission="followBoth";
        deny(()=>run("reviewPost"),"Configuration with posting permission cannot replace restricted read grants");
        run("follow");
        var now=DateTime.UtcNow;
        posts.follow.clock=()=>now;
        int reads=0;
        posts.follow.get=(url,token,version)=>{
            reads++;
            if(url.Contains("/posts/"))return Parse("{\"author\":\"urn:li:person:fixture\",\"id\":\"urn:li:share:123\",\"lifecycleState\":\"PUBLISHED\"}");
            return Parse("{\"target\":\"urn:li:share:123\",\"likesSummary\":{\"aggregatedTotalLikes\":4}}");
        };
        deny(()=>run("publish"),"No approval");
        string original=caption;
        caption="Missing citations";
        deny(()=>run("reviewPost"),"Required source preserved");
        caption=original;
        Action prepare=()=>{var result=run("reviewPost");ticket=Str(result,"review");Need(image==Str(result,"image"));expected=caption;};
        prepare();run("cancelPost");deny(()=>run("publish"),"Cancel invalidates approval");
        prepare();posts.pending.expiry=DateTime.MinValue;deny(()=>run("publish"),"Expired approval");
        prepare();caption+=" edit";deny(()=>run("publish"),"Edit invalidates approval");
        prepare();check(calls==0,"No upload before approval");
        check((bool)run("publish")["accepted"]&&calls==3&&bodyOk,"Approved personal post with exact image and text");
        now=now.AddSeconds(299);
        run("updates");check(reads==0,"Wait five minutes");
        run("pausePosts");now=now.AddMinutes(2);run("updates");
        check(reads==0,"Pause suppresses checks");
        run("resumePosts");
        string update=Json(run("updates"));
        check(reads==2&&update.Contains("PUBLISHED")&&update.Contains("Likes 4")&&update.Contains("Comments unavailable"),"Verified status and partial activity without invented zero");
        run("updates");check(reads==2,"No duplicate poll across tabs");
        posts.follow.get=(u,t,v)=>{reads++;throw new FollowUp.Failure{status=429,retry="1200"};};
        now=now.AddMinutes(5);
        check(Json(run("updates")).Contains("Rate limited")&&reads==3,"Rate limit gates activity request");
        now=now.AddMinutes(16);run("updates");
        check(reads==3,"Honor longer Retry-After");
        posts.follow.get=(u,t,v)=>{reads++;throw new FollowUp.Failure{status=403};};
        now=now.AddMinutes(5);run("updates");now=now.AddMinutes(6);run("updates");
        check(reads==5&&Json(run("updates")).Contains("Permission denied"),"Stop denied endpoints");
        var denied=run("updates");
        check(!(bool)denied["canStatus"]&&!(bool)denied["canActivity"],"Denied permissions disable monitoring controls");
        posts.follow.Clear();watch=false;
        var member=gate.client.accounts[Int32.Parse(id)];
        posts.follow.Track(member,"urn:li:share:123");
        member.readPosts=false;
        int activityOnly=0;
        posts.follow.get=(url,t,v)=>{if(url.Contains("/socialActions/"))activityOnly++;return new D();};
        now=now.AddMinutes(6);
        update=Json(run("updates"));
        check(activityOnly==1&&update.Contains("No post read grant")&&update.Contains("No verified activity summary"),"Activity-only grant and empty response");
        member.readPosts=true;member.readActivity=false;
        posts.follow.get=(url,t,v)=>Parse("{\"author\":\"urn:li:person:wrong\",\"lifecycleState\":\"PUBLISHED\",\"id\":\"urn:li:share:123\"}");
        now=now.AddMinutes(6);
        update=Json(run("updates"));
        check(!update.Contains("PUBLISHED")&&update.Contains("No activity grant")&&update.Contains("mismatch"),"Reject mismatched author with status-only grant");
        posts.follow.Clear();
        deny(()=>run("publish"),"Approval cannot be replayed");
        generate();caption+=" edit";prepare();deny(()=>run("publish"),"Duplicate content refused");
        unsafeHost=true;caption+=" changed";prepare();
        check(!(bool)run("publish")["accepted"]&&calls==4,"Unexpected upload host blocked");
        unsafeHost=false;timeout=true;generate();caption+=" again";prepare();
        check(!(bool)run("publish")["accepted"]&&calls==7&&bodyOk,"Uncertain outcome never retried");
        check(((object[])run("updates")["updates"]).Length==0,"No monitoring of uncertain outcome");
        gate.Close();
    }
}
