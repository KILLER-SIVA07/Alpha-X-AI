using System;
using System.Net;
using System.Net.Sockets;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Diagnostics;
using D=System.Collections.Generic.Dictionary<string,object>;

// Console or explicitly enabled single-owner desktop session. No grants in default mode.
partial class Connections : Mcp {
    internal const string Mail="https://www.googleapis.com/auth/gmail.metadata";
    internal const string ReadMail="https://www.googleapis.com/auth/gmail.readonly";
    internal const string SendMail="https://www.googleapis.com/auth/gmail.send";
    internal const string ModifyMail="https://www.googleapis.com/auth/gmail.modify";
    internal int mailUpgrade;
    internal string loginClientId,linkedClientId;
    internal bool nativeLinkedIn;
    readonly Dictionary<string,byte[]> clientSecrets=new Dictionary<string,byte[]>();
    internal void SealClientSecret(string name,byte[] raw){
        if(raw!=null&&raw.Length!=0)
            clientSecrets[name]=ProtectedData.Protect(raw,Encoding.ASCII.GetBytes(name),DataProtectionScope.CurrentUser);
    }
    internal void ClearClientSecrets(){
        foreach(var item in clientSecrets.Values)Array.Clear(item,0,item.Length);
        clientSecrets.Clear();
    }
    internal void CaptureSecrets(bool login){
        foreach(string name in new[]{"ALPHA_LOGIN_CLIENT_SECRET","DESK_GOOGLE_CLIENT_SECRET"}){
            var value=login||name=="DESK_GOOGLE_CLIENT_SECRET"?Environment.GetEnvironmentVariable(name):null;
            Environment.SetEnvironmentVariable(name,null);
            if(String.IsNullOrEmpty(value))continue;
            byte[] raw=Encoding.UTF8.GetBytes(value);
            try{SealClientSecret(name,raw);}
            finally{Array.Clear(raw,0,raw.Length);}
        }
        Environment.SetEnvironmentVariable("DESK_PROVIDERS",null);
    }
    string Secret(string name){
        if(!clientSecrets.ContainsKey(name))return null;
        byte[] raw=ProtectedData.Unprotect(clientSecrets[name],Encoding.ASCII.GetBytes(name),DataProtectionScope.CurrentUser);
        try{return Encoding.UTF8.GetString(raw);}finally{Array.Clear(raw,0,raw.Length);}
    }
    internal const string Events="https://www.googleapis.com/auth/calendar.events.owned.readonly";
    internal const string Gmail="https://gmail.googleapis.com/gmail/v1/users/me/";
    internal const string Revoke="https://oauth2.googleapis.com/revoke";
    const string LinkedIdentity="https://api.linkedin.com/v2/userinfo";
    const string GoogleIdentity="https://openidconnect.googleapis.com/v1/userinfo";
    internal static string Scope(string service){
        switch(service){
            case "signin":return "openid email";
            case "gmail":return "openid email "+Mail;
            case "gmailRead":return "openid email "+ReadMail;
            case "gmailSend":return "openid email "+Mail+" "+SendMail;
            case "gmailReadSend":return "openid email "+ReadMail+" "+SendMail;
            case "gmailTrash":case "gmailTrashSend":return "openid email "+ModifyMail;
            case "calendar":return "openid email "+Events;
            case "linkedin":return "openid profile";
            case "sharing":return "openid profile w_member_social";
            case "followStatus":return Scope("sharing")+" r_member_social";
            case "followActivity":return Scope("sharing")+" r_member_social_feed";
            case "followBoth":return Scope("followStatus")+" r_member_social_feed";
            default:throw new InvalidOperationException();
        }
    }
    static void Require(bool value){if(!value)throw new InvalidOperationException();}
    static string Enc(string s){return Uri.EscapeDataString(s);}
    static string Form(params string[] pairs){
        var fields=new List<string>();
        for(int i=0;i<pairs.Length;i+=2)fields.Add(pairs[i]+"="+Enc(pairs[i+1]));
        return String.Join("&",fields);
    }
    static string B64(byte[] bytes){
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
    }
    internal static string RandomValue(){
        var data=new byte[32];
        using(var rng=RandomNumberGenerator.Create())rng.GetBytes(data);
        return B64(data);
    }
    internal sealed class Flow {
        readonly string service,client,redirect,state=RandomValue(),verifier=RandomValue();
        internal DateTime deadline=DateTime.UtcNow.AddMinutes(3);
        bool used;
        readonly bool offline;
        internal Flow(string kind,string id,int port,bool refresh=false){
            offline=refresh&&kind.StartsWith("gmail");
            Scope(kind);service=kind;client=id;
            redirect="http://127.0.0.1:"+port+(Linked?"":"/");
        }
        bool Linked{get{return service=="linkedin"||service=="sharing"||service.StartsWith("follow");}}
        internal string Url(){
            string challenge;
            using(var hash=SHA256.Create())challenge=B64(hash.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            return (Linked?"https://www.linkedin.com/oauth/native-pkce/authorization?":
                "https://accounts.google.com/o/oauth2/v2/auth?access_type="+(offline?"offline":"online")+"&prompt=select_account%20consent&")+
                Form("client_id",client,"redirect_uri",redirect,"response_type","code","scope",Scope(service),
                    "state",state,"code_challenge",challenge,"code_challenge_method","S256");
        }
        internal string Exchange(string query,string secret){
            Require(!used && DateTime.UtcNow<deadline);
            used=true;
            var fields=System.Web.HttpUtility.ParseQueryString(query);
            if(service.StartsWith("gmail")&&fields["state"]==state&&fields["error"]=="access_denied")throw new MailError("denied");
            Require(fields["state"]==state && fields["error"]==null &&
                !String.IsNullOrWhiteSpace(fields["code"]) && fields.GetValues("code").Length==1);
            if(fields["iss"]!=null)Require(fields["iss"]==(Linked?"https://www.linkedin.com":"https://accounts.google.com"));
            string form=Form("client_id",client,"grant_type","authorization_code","code",fields["code"],
                "redirect_uri",redirect,"code_verifier",verifier);
            if(!Linked&&!String.IsNullOrEmpty(secret))form+="&"+Form("client_secret",secret);
            return form;
        }
    }
    // Only fixed adapters below construct request URLs. No redirects, caches, logs or automatic retries.
    internal delegate D Transport(string url,string token,string form);
    internal Transport send=Send;
    static D Send(string url,string token,string form){
        var req=(HttpWebRequest)WebRequest.Create(url);
        Require(req.RequestUri.Scheme=="https");
        req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=15000;
        req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        if(token!=null)req.Headers["Authorization"]="Bearer "+token;
        if(form!=null){
            var data=Encoding.UTF8.GetBytes(form);
            req.Method="POST";req.ContentType="application/x-www-form-urlencoded";req.ContentLength=data.Length;
            using(var stream=req.GetRequestStream())stream.Write(data,0,data.Length);
        }
        using(var r=(HttpWebResponse)req.GetResponse()){
            Require(r.StatusCode==HttpStatusCode.OK);
            if(url==Revoke)return new D();
            var response=Parse(Read(r.GetResponseStream()));
            Require(!response.ContainsKey("error"));return response;
        }
    }
    internal sealed partial class Account {
        internal string service,subject,label;
        internal bool sharing;
        internal bool readPosts,readActivity;
        internal bool body,compose,trash;
        internal DateTime expires;
        byte[] sealedToken;
        byte[] Binding(){return Encoding.UTF8.GetBytes("Desk|"+service+"|"+subject+"|"+googleSub+"|"+mailMode);}
        internal void Seal(string token){
            var raw=Encoding.UTF8.GetBytes(token);
            try{sealedToken=ProtectedData.Protect(raw,Binding(),DataProtectionScope.CurrentUser);}
            finally{Array.Clear(raw,0,raw.Length);}
        }
        internal string Open(){
            Require(expires>DateTime.UtcNow && sealedToken!=null);
            var raw=ProtectedData.Unprotect(sealedToken,Binding(),DataProtectionScope.CurrentUser);
            try{return Encoding.UTF8.GetString(raw);}finally{Array.Clear(raw,0,raw.Length);}
        }
        internal void Forget(){if(sealedToken!=null)Array.Clear(sealedToken,0,sealedToken.Length);sealedToken=null;ForgetRefresh();}
    }
    internal readonly Dictionary<int,Account> accounts=new Dictionary<int,Account>();
    int serial;
    internal int Accept(string service,D grant){
        if(service=="linkedin" || service=="signin")Require(!accounts.Values.Any(x=>x.service==service));
        var scopes=Str(grant,"scope").Replace("https://www.googleapis.com/auth/userinfo.email","email")
            .Split(new[]{' ',','},StringSplitOptions.RemoveEmptyEntries);
        if(!new HashSet<string>(Scope(service).Split(' ')).SetEquals(scopes)){
            if(service.StartsWith("gmail"))throw new MailError("scope");
            throw new InvalidOperationException();
        }
        bool upgrade=service=="sharing"||service.StartsWith("follow");
        var mailMode=service;
        bool change=service.StartsWith("gmail")&&(service!="gmail"||mailUpgrade>0);
        if(change){Require(mailUpgrade>0&&accounts[mailUpgrade].service=="gmail");service="gmail";}
        if(upgrade)service="linkedin";
        string token=Str(grant,"access_token");
        Require(ValidToken(token));
        Require(String.Equals(Str(grant,"token_type"),"Bearer",StringComparison.OrdinalIgnoreCase));
        int seconds=Convert.ToInt32(grant["expires_in"]);
        Require(seconds>60);
        var a=new Account{service=service,expires=DateTime.UtcNow.AddSeconds(Math.Min(3600,seconds-60))};
        var profile=send(service=="gmail"?Gmail+"profile":service=="linkedin"?LinkedIdentity:GoogleIdentity,token,null);
        a.subject=Str(profile,service=="gmail"?"emailAddress":"sub");
        Require(!String.IsNullOrWhiteSpace(a.subject));
        if(service=="calendar"||service=="signin")Require(profile.ContainsKey("email_verified")&&Object.Equals(profile["email_verified"],true));
        a.label=service=="gmail"?a.subject:service=="linkedin"?Str(profile,"name"):Str(profile,"email");
        Require(!String.IsNullOrWhiteSpace(a.label));
        if(service=="gmail"){
            var identity=send(GoogleIdentity,token,null);
            a.googleSub=Str(identity,"sub");
            a.mailMode=mailMode;
            Require(System.Text.RegularExpressions.Regex.IsMatch(a.googleSub,@"\A[A-Za-z0-9_-]{1,255}\z")&&
                System.Text.RegularExpressions.Regex.IsMatch(a.subject,@"\A[^\s@\p{C}]+@[^\s@\p{C}]+\z")&&a.subject.Length<=254&&
                identity.ContainsKey("email_verified")&&Object.Equals(identity["email_verified"],true)&&
                String.Equals(Str(identity,"email"),a.subject,StringComparison.OrdinalIgnoreCase));
            if(accounts.Any(x=>x.Key!=mailUpgrade&&x.Value.service=="gmail"&&
                (x.Value.googleSub==a.googleSub||String.Equals(x.Value.subject,a.subject,StringComparison.OrdinalIgnoreCase))))throw new MailError("duplicate");
            if(change){
                var existing=accounts[mailUpgrade];
                if(existing.googleSub!=a.googleSub||!String.Equals(existing.subject,a.subject,StringComparison.OrdinalIgnoreCase))throw new MailError("wrongMailbox");
            }
            if(allowRefresh&&grant.ContainsKey("refresh_token"))a.SealRefresh(grant);
        }
        if(change){
            var old=accounts[mailUpgrade];
            a.trash=scopes.Contains(ModifyMail);
            a.body=a.trash||scopes.Contains(ReadMail);
            a.compose=mailMode.EndsWith("Send");
            a.Seal(token);
            old.Forget();accounts[mailUpgrade]=a;
            return mailUpgrade;
        }
        if(upgrade){
            var old=accounts.Single(x=>x.Value.service=="linkedin");
            Require(old.Value.subject==a.subject && old.Value.expires>DateTime.UtcNow);
            a.sharing=true;
            a.readPosts=scopes.Contains("r_member_social");
            a.readActivity=scopes.Contains("r_member_social_feed");
            a.Seal(token);
            old.Value.Forget();accounts[old.Key]=a;
            return old.Key;
        }
        Require(!accounts.Values.Any(x=>x.service==service&&String.Equals(x.subject,a.subject,StringComparison.OrdinalIgnoreCase)));
        a.Seal(token);accounts.Add(++serial,a);return serial;
    }
    static object[] Rows(D data,string key){return data.ContainsKey(key)?(object[])data[key]:new object[0];}
    internal string[] Preview(int id){
        var a=accounts[id];
        string token=a.Open();
        var result=new List<string>();
        if(a.service=="gmail"){
            var page=send(Gmail+"messages?labelIds=INBOX&maxResults=5&fields=messages(id)",token,null);
            foreach(D item in Rows(page,"messages").Take(5)){
                string messageId=Str(item,"id");
                Require(System.Text.RegularExpressions.Regex.IsMatch(messageId,@"^[A-Za-z0-9_-]+$"));
                var message=send(Gmail+"messages/"+messageId+"?format=metadata&metadataHeaders=From&metadataHeaders=Subject&metadataHeaders=Date&fields=payload(headers)",token,null);
                var headers=Rows((D)message["payload"],"headers");
                result.Add(String.Join(" | ",headers.Cast<D>().Where(h=>new[]{"from","subject","date"}.Contains(Str(h,"name").ToLowerInvariant())).Select(h=>Str(h,"value"))));
            }
        }else if(a.service=="calendar"){
            string url="https://www.googleapis.com/calendar/v3/calendars/primary/events?singleEvents=true&orderBy=startTime&maxResults=5&fields=items(start,summary)&timeMin="+Enc(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ",System.Globalization.CultureInfo.InvariantCulture));
            foreach(D item in Rows(send(url,token,null),"items").Take(5)){
                var start=(D)item["start"];
                result.Add(Str(start,"date")+Str(start,"dateTime")+" | "+Str(item,"summary"));
            }
        }else if(a.service=="linkedin"){
            var profile=send(LinkedIdentity,token,null);
            Require(Str(profile,"sub")==a.subject);result.Add(Str(profile,"name"));
        }else throw new InvalidOperationException();
        return result.ToArray();
    }
    internal void Disconnect(int id,bool revoke){
        var a=accounts[id];
        Require(!revoke||a.service!="linkedin");
        accounts.Remove(id);
        try{if(revoke)send(Revoke,null,Form("token",a.CanRenew?a.RefreshToken():a.Open()));}
        finally{a.Forget();}
    }

    static string Receive(Flow flow,TcpListener listener,int port,string secret){
        var wait=listener.AcceptTcpClientAsync();
        if(!wait.Wait(TimeSpan.FromMinutes(3)))throw new TimeoutException();
        using(var client=wait.Result){
            client.ReceiveTimeout=client.SendTimeout=5000;
            var stream=client.GetStream();
            var response=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nConnection: close\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'none'; base-uri 'none'; frame-ancestors 'none'\r\nContent-Type: text/plain\r\n\r\nReturn to Alpha X Personal AI to check the result. Close this tab.");
            try{return Callback(flow,Desk.Headers(stream),port,secret);}
            finally{try{stream.Write(response,0,response.Length);}catch(IOException){}}
        }
    }
    static string Callback(Flow flow,string headers,int port,string secret){
            string[] lines=headers.Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries);
            var first=lines[0].Split(' ');
            Require(first.Length==3 && first[0]=="GET" && first[1].StartsWith("/?") &&
                lines.Count(l=>l.StartsWith("Host:",StringComparison.OrdinalIgnoreCase))==1 &&
                lines.Contains("Host: 127.0.0.1:"+port,StringComparer.OrdinalIgnoreCase));
            return flow.Exchange(first[1].Substring(2),secret);
    }
    internal Func<string,bool> approve=Confirm;
    static bool Confirm(string details){
        Console.WriteLine(details+"\nType APPROVE for this action only. Anything else cancels.");
        return Console.ReadLine()=="APPROVE";
    }
    internal int Connect(string kind){
        if(kind=="linkedin")Require(!accounts.Values.Any(x=>x.service=="linkedin"));
        string scope=Scope(kind);
        bool linked=kind=="linkedin"||kind=="sharing"||kind.StartsWith("follow");
        string prefix=linked?"DESK_LINKEDIN_":kind=="signin"?"ALPHA_LOGIN_":"DESK_GOOGLE_";
        if(linked && !nativeLinkedIn){
            Console.WriteLine("Disconnected. Native PKCE enablement from LinkedIn is required.");return 0;
        }
        bool gmail=kind.StartsWith("gmail");
        string id=gmail?mailClientId:linked?linkedClientId:kind=="signin"?loginClientId:Environment.GetEnvironmentVariable(prefix+"CLIENT_ID");
        if(String.IsNullOrWhiteSpace(id)){Console.WriteLine("Disconnected. Missing client configuration.");return 0;}
        if(!approve("Connect "+kind+" for this session and read account identity. Requested scope: "+scope+
            (gmail?(mailUpgrade>0?" Same mailbox only: "+Clean(accounts[mailUpgrade].label):" New mailbox.")+
            (allowRefresh?" Request offline access for reviewed session renewal.":" No refresh storage."):""))){
            if(gmail)throw new MailError("cancelled");
            return 0;
        }
        string form;
        if(gmail&&fixtureCallback!=null){
            var sample=new Flow(kind,id,15321,allowRefresh);
            form=Callback(sample,fixtureCallback(sample),15321,null);
        }else{
        var listener=new TcpListener(IPAddress.Loopback,0);
        listener.ExclusiveAddressUse=true;
        try{
            listener.Start();
            int port=((IPEndPoint)listener.LocalEndpoint).Port;
            var flow=new Flow(kind,id,port,allowRefresh);
            Process.Start(new ProcessStartInfo(flow.Url()){UseShellExecute=true});
            form=Receive(flow,listener,port,linked?null:Secret(prefix+"CLIENT_SECRET"));
        }finally{listener.Stop();}
        }
        var result=send(linked?"https://www.linkedin.com/oauth/v2/accessToken":TokenUrl,null,form);
        return Accept(kind,result);
    }
    static string Clean(string s){
        return new string(s.Where(c=>!Char.IsControl(c)&&Char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).Take(240).ToArray());
    }
    internal void Command(string line){
        var parts=line.Split(' ');
        Require(parts.Length==2);
        if(parts[0]=="connect"){Require(parts[1]=="calendar");Connect(parts[1]);return;}
        int id=Int32.Parse(parts[1]);
        var a=accounts[id];
        string label="#"+id+" "+a.service+" "+Clean(a.label);
        if(parts[0]=="read"){
            string what=a.service=="gmail"?"up to five inbox headers":a.service=="calendar"?"up to five primary calendar entries":"your LinkedIn identity";
            if(!approve("Read "+what+" for "+label+" and display here?"))return;
            var rows=Preview(id);
            Console.WriteLine("Results: "+rows.Length);
            foreach(string row in rows)Console.WriteLine("  Data | "+Clean(row));
        }else if(parts[0]=="disconnect" || parts[0]=="revoke"){
            bool revoke=parts[0]=="revoke";
            if(revoke && a.service=="linkedin"){Console.WriteLine("Use LinkedIn settings to revoke. Use disconnect here.");return;}
            if(!approve((revoke?"Revoke Google grant (may affect other scopes and clients in this project) and forget ":"Forget locally only ")+label))return;
            Disconnect(id,revoke);
            Console.WriteLine(revoke?"Local session removed. Google accepted the revocation request.":"Disconnected locally. Provider consent may remain.");
        }else Console.WriteLine("Unsupported. No action taken.");
    }
    public static void Run(){
        Require(!Console.IsInputRedirected&&!Console.IsOutputRedirected&&!Console.IsErrorRedirected);
        var session=new Connections();
        session.CaptureSecrets(false);
        Console.WriteLine("Alpha X Personal AI private console | No web link, writes or automatic checks. Keep this screen private.");
        try{
            while(true){
                if(session.accounts.Count==0)Console.WriteLine("All accounts disconnected.");
                foreach(var entry in session.accounts){
                    var a=entry.Value;
                    Console.WriteLine("#{0} {1} {2} | {3}",entry.Key,a.service,Clean(a.label),
                        a.expires<=DateTime.UtcNow?"Expired - disconnect locally":"Connected locally until "+a.expires.ToLocalTime().ToString("t"));
                }
                Console.WriteLine("Calendar only: connect calendar | read N | disconnect N | revoke N | exit");
                var line=Console.ReadLine();
                if(line==null||line=="exit")break;
                try{session.Command(line.Trim());}
                catch(WebException ex){
                    using(var r=ex.Response as HttpWebResponse){
                        int status=r==null?0:(int)r.StatusCode;
                        if(status==401 || status==403){
                            int id;
                            var words=line.Trim().Split(' ');
                            if(words.Length==2 && words[0]=="read" && Int32.TryParse(words[1],out id) && session.accounts.ContainsKey(id))
                                session.Disconnect(id,false);
                            Console.WriteLine("Authorization rejected. Any affected read session has been removed.");
                        }else Console.WriteLine(status==429?"Quota limited. Wait before trying again.":"Provider unavailable or request rejected. No retry.");
                    }
                    Console.WriteLine("Check provider settings if grant or revocation status is uncertain.");
                }catch{Console.WriteLine("Action unavailable or could not be verified. No retry. Verify any grant in provider settings.");}
            }
        }finally{foreach(var a in session.accounts.Values)a.Forget();}
    }
}

