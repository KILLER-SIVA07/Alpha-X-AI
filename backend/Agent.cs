using System;
using System.Linq;
using System.Text.RegularExpressions;
using D=System.Collections.Generic.Dictionary<string,object>;

partial class Desk {
    static AccountGate gate=new AccountGate();
    static void TestAgent(){
        audit=true;
        Action<string,string,string> verify=(q,expected,marker)=>{
            string response=Json(Route(Parse(Json(new {mode="chat",text=q}))));
            if(Str(Parse(response),"tool")!=expected||!response.Contains(marker))throw new System.IO.InvalidDataException();
            Console.WriteLine("PASS chat "+expected);
        };
        verify("/mail","mail","");
        verify("add emails","mail","");
        verify("/read mail","review-mail","");
        verify("send email","compose-mail","");
        verify("write an email","compose-mail","");
        verify("show my calendar","plan","events");
        verify("draft a LinkedIn post about testing","draft","testing");
        verify("Explain how rain forms","notice","askAi");
        verify("/unknown","notice","false");
        verify("publish","notice","No action taken");
        verify("news","open-news","");
        verify("/news","news","Synthetic feed");
        verify("/wiki Demo","wiki","Synthetic lookup");
        verify("/post Example","draft","Example");
        verify("linkedin page","profile","");
        verify("connect linkedin","connect-linkedin","");
        verify("what's connected?","mail","");
        verify("connect gmail","mail","");
        verify("/summarize","summary","");
        verify("important tomorrow","calendar","Nothing saved");
        verify("important 2030-12-31 12:00 Synthetic","calendar","Synthetic");
        verify("/plan","plan","Synthetic");
        string xml="<rss><channel><item><title>Sample</title><link>https://www.bbc.com/story</link><pubDate>"+DateTime.UtcNow.AddHours(-1).ToString("R")+"</pubDate></item></channel></rss>";
        var report=Parse(Json(News(url=>{
            if(url.Contains("nasa"))throw new System.IO.IOException();
            return url.Contains("govdelivery")?"<rss/>":xml;
        })));
        if(Str(report,"text").Split(new[]{"https://www.bbc.com/story"},StringSplitOptions.None).Length!=2)throw new Exception();
        Console.WriteLine("PASS cross-feed duplicate suppressed");
        if(!Json(report["failed"]).Contains("NASA")||!Json(report["empty"]).Contains("NIH")||
            Str(report,"checkedUtc")==""||report["daily"]!=null)throw new Exception();
        Console.WriteLine("PASS retrieval time, failed and empty feeds distinguished");
        if(StoryKey("NASA update: 2030")!=StoryKey("NASA UPDATE — 2030")||
            StoryKey("NASA update: 2030")==StoryKey("NASA update: 2031"))throw new Exception();
        Console.WriteLine("PASS headline grouping retains date distinctions");
        var none=Parse(Json(News(url=>{throw new System.IO.IOException();})));
        if(Str(none,"text")!=""||none["daily"]!=null||((object[])none["failed"]).Length!=5)throw new Exception();
        Console.WriteLine("PASS total feed failure creates no draft");
        InboxWatch.Test();
        TestDailyNewsSchedule();
    }
    static object Chat(string input){
        if(input.Length<1||input.Length>4000)throw new FormatException();
        var q=input.Trim();
        if(Regex.IsMatch(q,@"^(important\b|mark .+ as important$)",RegexOptions.IgnoreCase))
            return new {tool="calendar",result=CalendarRequest(new D{{"action","important"},{"text",q}})};
        var wiki=Regex.Match(q,@"^(?:/wiki|wikipedia)\s+(.+)$",RegexOptions.IgnoreCase);
        if(wiki.Success){
            string topic=wiki.Groups[1].Value.Trim();
            if(topic.Length>180)return new {tool="notice",text="Use a shorter Wikipedia topic (180 characters maximum)."};
            return new {tool="wiki",result=Route(new D{{"mode","wiki"},{"text",topic}}),fixture=audit};
        }
        var post=Regex.Match(q,@"^(?:/post|(?:draft|write) (?:a )?LinkedIn post (?:on|about))\s+(.+)$",RegexOptions.IgnoreCase);
        if(post.Success)return new {tool="draft",topic=post.Groups[1].Value.Trim()};
        switch(q.TrimStart('/').ToLowerInvariant()){
            case "hi":case "hello":case "hey":return new {tool="notice",text="Hi. Ask me a question, look up a topic, plan an event or draft a message."};
            case "thanks":case "thank you":return new {tool="notice",text="You’re welcome."};
            case "news":case "brief":
                if(!q.StartsWith("/"))return new {tool="open-news"};
                return new {tool="news",result=Route(new D{{"mode","news"}}),fixture=audit};
            case "plan":case "calendar":case "reminder":case "show my calendar":return new {tool="plan",result=CalendarRequest(new D{{"action","list"}})};
            case "profile":case "linkedin page":case "linkedin profile":return new {tool="profile"};
            case "linkedin":case "connect linkedin":case "linkedin account":return new {tool="connect-linkedin"};
            case "post":return new {tool="draft",topic=""};
            case "summary":case "summarize":case "summarize file":case "summarize this file":case "summarize this pdf":return new {tool="summary"};
            case "accounts":case "what's connected?":case "switch gmail account":case "connect gmail":case "email login":
            case "add emails":case "add gmail":case "sign in":case "mail":case "email":case "gmail":case "inbox":return new {tool="mail"};
            case "read mail":case "check mail":case "check email":case "check my email":case "check my inbox":return new {tool="review-mail"};
            case "send email":case "write an email":case "compose email":case "draft an email":return new {tool="compose-mail"};
            case "publish":case "publish to linkedin":return new {tool="notice",text="No action taken. Open Daily brief and review the exact draft before publishing."};
            case "activity":return new {tool="activity"};
            default:return new {tool="notice",askAi=!q.StartsWith("/"),text="Try “check email”, “show my calendar”, “news”, “summarize file” or “Wikipedia” followed by a topic. General AI answers need an approved provider."};
        }
    }
}

// A single local Windows operator. No OAuth credentials, grants or model access in the default launcher.
class AccountGate : Mcp {
    internal readonly Posts posts=new Posts();
    internal readonly GmailActions mailOps=new GmailActions();
    internal readonly InboxWatch inboxWatch=new InboxWatch();
    internal bool mailEnabled;
    internal Connections client=new Connections();
    internal Func<string,int> authorize;
    internal string owner,ownerEmail;
    internal bool gmailReady,linkedReady;
    string session,review,operation;
    int selected;
    DateTime expiry,reviewExpiry;
    internal void Enable(){
        if(Console.IsInputRedirected||Console.IsOutputRedirected)throw new InvalidOperationException();
        var login=Environment.GetEnvironmentVariable("ALPHA_LOGIN_CLIENT_ID");
        var gmail=Environment.GetEnvironmentVariable("DESK_GOOGLE_CLIENT_ID");
        owner=Environment.GetEnvironmentVariable("ALPHA_LOGIN_SUBJECT");
        if(String.IsNullOrWhiteSpace(login)||String.IsNullOrWhiteSpace(owner)||login==gmail)
            throw new InvalidOperationException();
        client.loginClientId=login;
        client.mailClientId=gmail;
        client.linkedClientId=Environment.GetEnvironmentVariable("DESK_LINKEDIN_CLIENT_ID");
        client.nativeLinkedIn=Environment.GetEnvironmentVariable("DESK_LINKEDIN_NATIVE_PKCE")=="enabled";
        EnableConfiguredClients();
        mailEnabled=gmailReady&&Environment.GetEnvironmentVariable("ALPHA_GMAIL_ACTIONS")=="enabled";
        if(linkedReady && Environment.GetEnvironmentVariable("ALPHA_LINKEDIN_PUBLISH")=="enabled")
            posts.version=Environment.GetEnvironmentVariable("ALPHA_LINKEDIN_VERSION");
        if(posts.Enabled){
            switch(Environment.GetEnvironmentVariable("ALPHA_LINKEDIN_FOLLOW")){
                case "status":posts.follow.permission="followStatus";break;
                case "activity":posts.follow.permission="followActivity";break;
                case "both":posts.follow.permission="followBoth";break;
            }
        }
        client.CaptureSecrets(true);
    }
    internal void EnableConfiguredClients(){
        Need((!String.IsNullOrWhiteSpace(owner)||ValidOwnerGmail(ownerEmail))&&!String.IsNullOrWhiteSpace(client.loginClientId)&&
            client.loginClientId!=client.mailClientId);
        gmailReady=!String.IsNullOrWhiteSpace(client.mailClientId);
        linkedReady=client.nativeLinkedIn&&!String.IsNullOrWhiteSpace(client.linkedClientId);
        authorize=client.Connect;
    }
    internal static bool ValidOwnerGmail(string address){
        return address!=null&&Regex.IsMatch(address,@"\A[a-zA-Z0-9]+(?:\.[a-zA-Z0-9]+)*@gmail\.com\z",RegexOptions.IgnoreCase);
    }
    bool VerifyOwner(Connections.Account identity){
        // For sign-in, Connections.Accept requires email_verified from Google UserInfo.
        if(identity.service!="signin"||identity.expires<=DateTime.UtcNow)return false;
        if(ownerEmail!=null&&!String.Equals(ownerEmail,identity.label,StringComparison.OrdinalIgnoreCase))return false;
        if(owner!=null)return identity.subject==owner;
        if(!ValidOwnerGmail(ownerEmail)||!Regex.IsMatch(identity.subject??"",@"\A[0-9]{1,64}\z"))return false;
        owner=identity.subject;
        return true;
    }
    static void Need(bool ok){if(!ok)throw new InvalidOperationException();}
    internal void Close(){
        Desk.ClearCalendarReview();
        inboxWatch.Stop();
        inboxWatch.paused=false;
        mailOps.Clear();
        foreach(var a in client.accounts.Values)a.Forget();
        client.accounts.Clear();
        posts.Clear();session=review=operation=null;selected=0;
    }
    internal bool Auth(string cookie){
        if(session!=null && DateTime.UtcNow>=expiry)Close();
        return session!=null && cookie!=null && cookie.Split(';').Any(part=>part.Trim()=="__Host-alpha="+session);
    }
    internal object Handle(D d,string cookie,out string header){
        header="";
        string notice="";
        bool confirmed=true;
        var action=Str(d,"action");
        bool signed=Auth(cookie);
        if(action=="signin"){
            Need(authorize!=null && session==null && Str(d,"confirm")=="signin");
            try{
                int id=authorize("signin");
                var identity=client.accounts[id];
                Need(VerifyOwner(identity));
                identity.Forget();
                expiry=identity.expires;
                session=Connections.RandomValue();
                header="Set-Cookie: __Host-alpha="+session+"; Path=/; Secure; HttpOnly; SameSite=Strict\r\n";
                return new {verified=true};
            }catch{Close();throw;}
        }
        if(!signed){
            Need(action=="status");
            return new {signed=false,enabled=authorize!=null};
        }
        foreach(var pair in client.accounts.Where(x=>x.Value.expires<=DateTime.UtcNow).ToArray()){
            if(pair.Value.service=="gmail"){
                pair.Value.RejectAccess();
                if(selected==pair.Key)mailOps.Clear();
                continue;
            }
            if(pair.Value.service=="linkedin")posts.Clear();
            if(selected==pair.Key){review=null;selected=0;mailOps.Clear();}
            client.Disconnect(pair.Key,false);
        }
        if(action=="logout"){
            Close();
            header="Set-Cookie: __Host-alpha=; Max-Age=0; Path=/; Secure; HttpOnly; SameSite=Strict\r\n";
            return new {signed=false};
        }
        if(action=="updates"||action=="pausePosts"||action=="resumePosts"){
            var account=client.accounts.Single(x=>x.Value.service=="linkedin");
            Need(Str(d,"account")==account.Key.ToString());
            if(action!="updates")posts.follow.paused=action=="pausePosts";
            return posts.follow.Check(account.Value,posts.version,action=="updates");
        }
        if(action=="watchStatus"||action=="watchTick"||action=="watchStart"||action=="watchStop"||action=="watchPause"){
            Need(selected!=0&&Str(d,"account")==selected.ToString());
            var mailbox=client.accounts[selected];
            Need(mailbox.service=="gmail");
            if(action=="watchStart"){
                Need(gmailReady&&mailbox.Usable&&Str(d,"confirm")=="read-inbox-history");
                inboxWatch.Start(mailbox);
            }
            if(action=="watchStop")inboxWatch.Stop();
            if(action=="watchPause")inboxWatch.paused=Str(d,"paused")=="yes";
            return inboxWatch.Check(client,mailbox,action=="watchTick");
        }
        if(action=="cancelAccount"){
            if(review!=null&&Str(d,"review")==review)review=null;
            return new {cancelled=true};
        }
        if(action=="cancelPost"){posts.Cancel(Str(d,"review"));return new {cancelled=true};}
        if(action!="status"&&action!="publish"&&action!="mailCancel")posts.Cancel();
        if(action=="mailReview"||action=="mailApprove"||action=="mailCancel"){
            Need(selected!=0&&Str(d,"account")==selected.ToString());
            if(action!="mailCancel")review=null;
            var box=client.accounts[selected];
            try{return mailOps.Handle(client,selected,d,mailEnabled,()=>Auth(cookie));}
            catch(System.Net.WebException ex){
                box.CheckFailure(ex);mailOps.Clear();
                throw new Connections.MailError(box.Usable?"unavailable":"reconnect");
            }
        }
        if(action!="status")mailOps.Cancel();
        if(action=="select"||action=="add"||action=="mailAccess"||action=="reconnect"){
            mailOps.Clear();
            inboxWatch.Stop();
        }
        if(action=="reviewPost"||action=="publish"||action=="sharing"||action=="follow"){
            Need(linkedReady&&posts.Enabled);
            var member=client.accounts.Single(x=>x.Value.service=="linkedin");
            Need(Str(d,"account")==member.Key.ToString());
            review=null;
            if(action=="reviewPost")return posts.Review(member.Value,Str(d,"draft"),Str(d,"caption"),Str(d,"monitor")=="yes");
            if(action=="publish"){
                Need(Str(d,"confirm")=="publish-public-personal");
                return posts.Publish(member.Value,Str(d,"review"),Str(d,"draft"),Str(d,"caption"));
            }
            if(action=="follow"){
                Need(Str(d,"confirm")=="follow"&&posts.follow.permission!=null&&member.Value.sharing);
                Need(authorize(posts.follow.permission)==member.Key&&Auth(cookie));
            }else{
                Need(Str(d,"confirm")=="sharing"&&!member.Value.sharing);
                Need(authorize("sharing")==member.Key&&Auth(cookie));
            }
        }else if(action=="mailAccess"||action=="reconnect"){
            review=null;
            Need(gmailReady&&selected!=0&&Str(d,"account")==selected.ToString());
            bool reconnect=action=="reconnect";
            string mode=reconnect?client.accounts[selected].mailMode:Str(d,"grant");
            Need(Str(d,"confirm")==mode&&(reconnect||mailEnabled&&new[]{"gmailRead","gmailSend","gmailReadSend","gmailTrash","gmailTrashSend"}.Contains(mode)));
            client.mailUpgrade=selected;
            client.allowRefresh=Str(d,"renewal")=="session";
            try{Need(authorize(mode)==selected&&Auth(cookie));}
            finally{client.mailUpgrade=0;client.allowRefresh=false;}
        }else if(action=="add"||action=="linkedin"){
            review=null;
            bool mail=action=="add";
            Need(Str(d,"confirm")==action && (mail?gmailReady:linkedReady));
            string service=mail?"gmail":"linkedin";
            Need(mail||!client.accounts.Values.Any(a=>a.service=="linkedin"));
            int id;
            client.allowRefresh=mail&&Str(d,"renewal")=="session";
            try{id=authorize(service);}finally{client.allowRefresh=false;}
            Need(Auth(cookie)&&client.accounts[id].service==service);
            if(mail)selected=id;
        }else if(action=="select"){
            review=null;
            int id=Int32.Parse(Str(d,"account"));
            Need(client.accounts[id].service=="gmail");selected=id;
        }else if(action=="review"||action=="approve"){
            int id=Int32.Parse(Str(d,"account"));
            var a=client.accounts[id];
            string op=Str(d,"operation");
            Need((a.service=="gmail"&&id==selected&&(op=="read"&&a.Usable||op=="disconnect"||op=="renew"&&a.CanRenew||op=="revoke"&&(a.CanRenew||a.Usable)))||
                (a.service=="linkedin"&&op=="disconnect"));
            if(action=="review"){
                operation=op+"-"+id;
                review=Connections.RandomValue();reviewExpiry=DateTime.UtcNow.AddMinutes(2);
                return new {review,label=a.label,operation=op,account=id};
            }
            Need(review!=null&&Str(d,"review")==review&&operation==op+"-"+id&&DateTime.UtcNow<reviewExpiry);
            review=null;
            if(op=="read"){
                try{return new {account=id,rows=client.Preview(id)};}
                catch{client.Disconnect(id,false);selected=0;throw;}
            }
            if(op=="renew"){
                inboxWatch.Stop();
                mailOps.Clear();
                confirmed=client.Renew(id);
                notice=confirmed?"Access renewed and identity verified. Review mail actions again.":"Renewal failed or could not be verified. Reconnect this mailbox. No mail action was retried.";
            }else{
                if(a.service=="linkedin")posts.Clear();
                if(selected==id){selected=0;mailOps.Clear();}
                if(a.service=="gmail")inboxWatch.Stop();
                try{
                    client.Disconnect(id,op=="revoke");
                    notice=op=="revoke"?"Google accepted revocation. It may take time to take effect.":"Disconnected locally. Provider consent may remain.";
                }catch{
                    if(op!="revoke")throw;
                    confirmed=false;
                    notice="Removed locally. Google revocation unconfirmed. Check Google Account connections.";
                }
            }
            Need(Auth(cookie));
        }else Need(action=="status");
        DateTime next=client.accounts.Values.Where(a=>a.service!="gmail"||a.Usable).Min(a=>a.expires);
        return new {signed=true,selected,gmailReady,mailEnabled,notice,confirmed,linkedReady,publishing=posts.Enabled,validFor=Math.Max(1,(int)Math.Ceiling((next-DateTime.UtcNow).TotalSeconds)),
            followScopes=posts.follow.permission==null?"":Connections.Scope(posts.follow.permission),followPaused=posts.follow.paused,
            accounts=client.accounts.Where(x=>x.Value.service!="signin").Select(x=>new {id=x.Key,service=x.Value.service,label=x.Value.label,sharing=x.Value.sharing,x.Value.readPosts,x.Value.readActivity,
                x.Value.body,x.Value.compose,x.Value.trash,x.Value.mailMode,ready=x.Value.Usable,renewable=x.Value.CanRenew,canStatus=posts.follow.CanStatus(x.Value),canActivity=posts.follow.CanActivity(x.Value)}).ToArray()};
    }
}
