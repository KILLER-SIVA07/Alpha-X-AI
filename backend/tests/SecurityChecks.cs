using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using D=System.Collections.Generic.Dictionary<string,object>;

partial class Desk {
    static string RequestLocal(string body,string cookie,string generation=null){
        using(var stream=new MemoryStream()){
            var request=strict.GetBytes("POST /api HTTP/1.1\r\nHost: localhost:8732\r\nOrigin: http://localhost:8732\r\nContent-Type: application/json\r\nCookie: "+cookie+"\r\nX-Alpha-View: "+(generation??pageGeneration)+"\r\nContent-Length: "+strict.GetByteCount(body)+"\r\n\r\n"+body);
            stream.Write(request,0,request.Length);stream.Position=0;
            Exchange(stream);
            return strict.GetString(stream.ToArray(),request.Length,(int)stream.Length-request.Length);
        }
    }
    static string RequestStatic(string route,string cookie=""){
        using(var stream=new MemoryStream()){
            var request=strict.GetBytes("GET "+route+" HTTP/1.1\r\nHost: localhost:8732\r\nCookie: "+cookie+"\r\n\r\n");
            stream.Write(request,0,request.Length);stream.Position=0;
            Exchange(stream);
            return strict.GetString(stream.ToArray(),request.Length,(int)stream.Length-request.Length);
        }
    }
    static void SecurityChecks(){
        Action<bool,string> check=(ok,name)=>{
            Console.WriteLine((ok?"PASS ":"FAIL ")+name);
            if(!ok)throw new InvalidOperationException();
        };
        Action<Action,string> deny=(operation,name)=>{
            bool rejected=false;
            try{operation();}catch{rejected=true;}
            check(rejected,name);
        };
        deny(()=>ValidateLocal("example.org","http://localhost:8732","application/json"),"Foreign host rejected");
        deny(()=>ValidateLocal("localhost:8732","https://example.org","application/json"),"Foreign origin rejected");
        deny(()=>ValidateLocal("localhost:8732","http://localhost:8732","text/plain"),"Unexpected media type rejected");
        deny(()=>Pair("12345678",x=>false),"Rejected console pairing");
        deny(()=>Pair("not code",x=>true),"Malformed challenge");
        check(!Paired(null),"Unpaired session denied");
        check(RequestStatic("/").Contains("Pair this browser")&&RequestStatic("/pair.js").Contains("crypto.getRandomValues"),
            "Pairing files served from frontend");
        var sample=Json(new{mode="file",text=Convert.ToBase64String(strict.GetBytes("Synthetic note"))});
        check(RequestLocal(sample,"").StartsWith("HTTP/1.1 403"),"HTTP file route blocked before pairing");
        string header=Pair("12345678",x=>true);
        string cookie=header.Substring(12).Split(';')[0];
        check(Paired(cookie)&&!Paired(cookie+"x")&&header.Contains("HttpOnly")&&header.Contains("Secure")&&header.Contains("SameSite=Strict"),"Exact protected local session");
        check(RequestStatic("/",cookie).Contains("Alpha X Personal AI")&&RequestStatic("/app.js",cookie).StartsWith("HTTP/1.1 200"),
            "Paired application served from frontend");
        check(RequestStatic("/database/d1/001-foundation.sql",cookie).StartsWith("HTTP/1.1 400"),
            "Database files are outside the served routes");
        audit=true;
        try{
            check(RequestStatic("/",cookie).Contains("Practice inbox")&&RequestStatic("/app.js",cookie).Length>RequestStatic("/style.css",cookie).Length,
                "Audit build loads moved fixtures");
        }finally{audit=false;}
        deny(()=>Pair("12345678",x=>true),"No second pairing");
        check(RequestLocal(sample,cookie).Contains("Synthetic note"),"Paired file route");
        MailHttpChecks(cookie);
        check(RequestLocal(sample,"wrong").StartsWith("HTTP/1.1 403"),"Foreign session denied");
        check(RequestLocal("{",cookie).StartsWith("HTTP/1.1 400"),"Malformed JSON rejected");
        var locked=RequestLocal(Json(new{mode="lock"}),cookie);
        check(locked.Contains("Max-Age=0")&&!Paired(cookie),"Lock invalidates session");
        cookie=Pair("12345678",x=>true).Substring(12).Split(';')[0];
        pairExpiry=DateTime.MinValue;
        check(!Paired(cookie),"Expired browser cannot access data");
        var info=new System.Diagnostics.ProcessStartInfo{UseShellExecute=false};
        info.EnvironmentVariables["SYNTHETIC_SECRET"]="placeholder";
        Isolate(info);
        check(info.EnvironmentVariables.Keys.Cast<string>().All(k=>new[]{"SystemRoot","WINDIR","TEMP","TMP"}.Contains(k)),"Subprocess environment allowlist");
        check(Call("",true).ContainsKey("tools"),"Isolated MCP discovery");
        check(Handle(Json(new{jsonrpc="2.0",method="tools/call",id=1,@params=new{name="wikipedia_lookup",arguments=new{query="test",account="x"}}})).Contains("-32602"),"MCP refuses extra arguments");
        check(Handle(new string('x',8193)).Contains("-32600"),"Bounded MCP request");
        string config=Json(new[]{new{name="Synthetic",model="example",url=Groq,key="dummy-only-1234",rpm=1,daily=2,maxTokens=50,freeOnlyConfirmed=true}});
        LoadConfig(config);
        check(all[0].key==null&&all[0].Credential()=="dummy-only-1234"&&!Json(Route(new D{{"mode","status"}})).Contains("dummy-only"),"Provider configuration sealed and status redacted");
        deny(()=>LoadConfig(config.Replace("Synthetic","bad/name")),"Unsafe provider display name");
        deny(()=>LoadConfig(config.Replace("Synthetic","dummy-only-1234")),"Key as display name blocked");
        deny(()=>LoadConfig(config.Replace("dummy-only-1234","malformed token")),"Malformed authorization token");
        SessionAI.Clear();
        string dir=Path.Combine(Path.GetTempPath(),"alpha-security-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        calendarPath=Path.Combine(dir,"calendar.json");
        var path=calendarPath;
        var legacy=strict.GetBytes(Json(new[]{new Plan{id=Guid.NewGuid().ToString("N"),title="Synthetic workshop",time="2030-04-01T09:30"}}));
        try{
            File.WriteAllBytes(path,legacy);
            var ticket=Parse(Json(CalendarRequest(new D{{"action","review"},{"change","add"},{"title","Other"},{"time","2031-05-01T10:00"}})));
            deny(()=>CalendarRequest(new D{{"action","approve"},{"review",Str(ticket,"review")}}),"Legacy calendar cannot be overwritten");
            File.WriteAllText(path+".migration","invalid");
            deny(()=>Maintain("calendar-migrate"),"Broken backup blocks migration");
            check(Bytes(path).SequenceEqual(legacy),"Legacy bytes preserved on failure");
            File.Delete(path+".migration");
            Maintain("calendar-migrate");
            check(Unprotect(Bytes(path+".migration")).SequenceEqual(legacy),"Exact encrypted backup verified");
            check(!System.Text.Encoding.ASCII.GetString(Bytes(path)).Contains("Synthetic")&&OpenCalendar().Count==1,"Protected migration round trip");
            deny(()=>Maintain("calendar-migrate"),"Migration cannot run twice");
            using(CalendarLock())deny(()=>CalendarRequest(new D{{"action","list"}}),"Exclusive calendar lock");
            deny(()=>Decode(strict.GetBytes("[{}]")),"Invalid event rejected");
            var entries=OpenCalendar();
            entries.Add(new Plan{id=Guid.NewGuid().ToString("N"),time="2030-06-01T12:00",title="Second"});
            Store(entries);
            check(OpenCalendar().Count==2,"Encrypted write");
            byte[] damaged=Bytes(path);damaged[damaged.Length-1]^=1;
            File.WriteAllBytes(path,damaged);
            deny(()=>OpenCalendar(),"Corruption fails closed");
            Maintain("calendar-restore");
            check(OpenCalendar().Count==1&&Unprotect(Bytes(Directory.GetFiles(dir,"*.rescue-*").Single())).SequenceEqual(damaged),"Recover previous and preserve damaged original");
            Store(entries);
            File.Delete(path);
            deny(()=>OpenCalendar(),"Missing primary with backups never treated as empty");
            Maintain("calendar-rollback");
            check(OpenCalendar().Single().title=="Synthetic workshop","Rollback uses verified migration backup");
            calendarPath=Path.Combine(dir,"different.json");
            deny(()=>Unprotect(Bytes(path)),"Wrong storage binding rejected");
        }finally{
            foreach(string file in Directory.GetFiles(dir))File.Delete(file);
            Directory.Delete(dir);
        }
    }
    static void MailHttpChecks(string local){
        Action<bool,string> verify=(ok,label)=>{
            if(!ok)throw new Exception();
            Console.WriteLine("PASS "+label);
        };
        var c=gate.client;
        gate.gmailReady=true;gate.owner="synthetic-owner";
        c.mailClientId="synthetic-client";
        c.approve=description=>true;
        c.fixtureCallback=flow=>{
            var state=System.Web.HttpUtility.ParseQueryString(new Uri(flow.Url()).Query)["state"];
            return "GET /?code=synthetic&state="+state+" HTTP/1.1\r\nHost: 127.0.0.1:15321\r\n\r\n";
        };
        Func<string,D> grant=kind=>new D{{"scope",Connections.Scope(kind)},{"token_type","Bearer"},{"access_token","fixture-"+kind},{"expires_in",3600}};
        c.send=(url,key,body)=>{
            if(url==Connections.TokenUrl)return grant("gmail");
            if(url==Connections.Gmail+"profile")return new D{{"emailAddress","inbox@example.org"}};
            if(url=="https://openidconnect.googleapis.com/v1/userinfo")return new D{{"sub",key=="fixture-signin"?"synthetic-owner":"mail-sub"},{"email_verified",true},{"email",key=="fixture-signin"?"owner@example.org":"inbox@example.org"}};
            throw new InvalidOperationException();
        };
        gate.authorize=kind=>kind=="signin"?c.Accept(kind,grant(kind)):c.Connect(kind);
        Func<string,string,string> request=(action,credentials)=>RequestLocal(Json(new{mode="accounts",action,confirm=action}),credentials);
        verify(request("add",local).StartsWith("HTTP/1.1 400"),"HTTP pairing alone grants no Gmail access");
        var prior=pageGeneration;
        var login=request("signin",local);
        var cookie=login.Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries).Single(h=>h.StartsWith("Set-Cookie: __Host-alpha=")).Substring(12).Split(';')[0];
        var session=local+"; "+cookie;
        verify(RequestLocal(Json(new{mode="accounts",action="add",confirm="add"}),session,prior).StartsWith("HTTP/1.1 403"),"Stale pre-login tab cannot use new cookies");
        verify(request("add",cookie).StartsWith("HTTP/1.1 403"),"Owner cookie alone cannot add a mailbox");
        var add=request("add",session);
        verify(add.StartsWith("HTTP/1.1 200")&&add.Contains("inbox@example.org")&&!add.Contains("fixture-gmail")&&!add.Contains("mail-sub"),"HTTP Add emails round trip exposes verified address only");
        verify(request("add",session).Contains("\"mailError\":\"duplicate\""),"HTTP duplicate has sanitized error");
        request("logout",session);
        verify(request("add",session).StartsWith("HTTP/1.1 400"),"HTTP logout invalidates old app cookie");
        gate=new AccountGate();
    }
}

