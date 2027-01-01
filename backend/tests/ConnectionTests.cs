using System;
using System.Net;
using D=System.Collections.Generic.Dictionary<string,object>;

class ConnectionTests:Connections {
    static void Check(bool result,string name){
        if(!result)throw new Exception();
        Console.WriteLine("PASS "+name);
    }
    static void Deny(Action fn,string name){
        try{fn();}catch{Check(true,name);return;}
        throw new Exception();
    }
    static D Grant(string scope,string fixture){
        return new D{{"scope",scope},{"token_type","Bearer"},{"access_token",fixture},{"expires_in",3600}};
    }
    internal static new void Run(){
        var f=new Flow("gmail","demo",15321);
        var fields=System.Web.HttpUtility.ParseQueryString(new Uri(f.Url()).Query);
        Check(fields["code_challenge_method"]=="S256" && fields["scope"]==Scope("gmail") && fields["code_verifier"]==null,"PKCE and metadata scope");
        string callback="code=example&state="+fields["state"];
        Check(f.Exchange(callback,null).Contains("code_verifier="),"One-time exchange");
        Deny(()=>f.Exchange(callback,null),"Reject callback replay");
        Deny(()=>new Flow("gmail","demo",15321).Exchange(callback,null),"Reject mismatched state");
        var stale=new Flow("calendar","demo",15321);
        string state=System.Web.HttpUtility.ParseQueryString(new Uri(stale.Url()).Query)["state"];
        stale.deadline=DateTime.UtcNow.AddSeconds(-1);
        Deny(()=>stale.Exchange("state="+state+"&code=demo",null),"Reject expired callback");
        Deny(()=>Scope("publish"),"No publication scope");
        var c=new Connections();
        int requests=0;
        c.send=(url,token,body)=>{
            requests++;
            if(url==Revoke && token==null && body=="token=fixture-A")return new D();
            if(body!=null)throw new Exception();
            if(url==Gmail+"profile")return new D{{"emailAddress",token+"@example.org"}};
            if(url.StartsWith(Gmail+"messages?labelIds=INBOX"))return Parse("{\"messages\":[{\"id\":\"abc\"}]}");
            if(url.StartsWith(Gmail+"messages/abc?format=metadata"))return Parse("{\"payload\":{\"headers\":[{\"name\":\"Subject\",\"value\":\""+token.Substring(8)+"\"}]}}");
            if(url=="https://openidconnect.googleapis.com/v1/userinfo"&&token!="fixture-C")return new D{{"sub",token},{"email_verified",true},{"email",token+"@example.org"}};
            if(url=="https://openidconnect.googleapis.com/v1/userinfo")return Parse("{\"sub\":\"one\",\"email_verified\":true,\"email\":\"calendar@example.org\"}");
            if(url.StartsWith("https://www.googleapis.com/calendar/v3/calendars/primary/events?"))return Parse("{\"items\":[{\"summary\":\"test\",\"start\":{\"date\":\"2030-01-01\"}}]}");
            if(url=="https://api.linkedin.com/v2/userinfo")return Parse("{\"sub\":\"two\",\"name\":\"Sample\"}");
            throw new Exception();
        };
        Deny(()=>c.Accept("gmail",Grant(Scope("gmail")+" extra","fixture-A")),"Overbroad grant refused");
        Deny(()=>c.Accept("calendar",Grant("openid email","fixture-A")),"Missing scope refused");
        Check(requests==0,"No API call with invalid scope");
        int a=c.Accept("gmail",Grant(Scope("gmail"),"fixture-A"));
        int b=c.Accept("gmail",Grant(Scope("gmail"),"fixture-B"));
        int before=requests,reviewed=0;
        c.approve=details=>{if(details.Contains("fixture-A@example.org"))reviewed++;return false;};
        c.Command("read "+a);
        c.Command("revoke "+a);
        Check(reviewed==2 && before==requests && c.accounts.Count==2,"Account-bound cancellation before API calls");
        Check(c.Preview(a)[0]=="A" && c.Preview(b)[0]=="B","Two isolated Gmail header reads");
        Deny(()=>c.Accept("gmail",Grant(Scope("gmail"),"fixture-A")),"Duplicate account refused");
        int cal=c.Accept("calendar",Grant(Scope("calendar"),"fixture-C"));
        Check(c.Preview(cal)[0]=="2030-01-01 | test","Owned primary calendar read");
        int li=c.Accept("linkedin",Grant("openid,profile","fixture-D"));
        int count=requests;
        Deny(()=>c.Accept("linkedin",Grant("openid,profile","fixture-E")),"Single LinkedIn identity");
        Check(count==requests,"Second LinkedIn identity blocked before lookup");
        Check(c.Preview(li)[0]=="Sample","LinkedIn identity only");
        Deny(()=>c.Disconnect(li,true),"Unsupported LinkedIn revoke denied");
        c.Disconnect(li,false);
        Deny(()=>c.Preview(li),"Disconnected session cannot read");
        c.Disconnect(a,true);
        Check(!c.accounts.ContainsKey(a)&&c.Preview(b)[0]=="B","Revocation preserves other mailbox");
        c.accounts[b].expires=DateTime.MinValue;
        Deny(()=>c.Preview(b),"Expired access refused");
        int calls=0;
        c.send=(url,token,body)=>{calls++;throw new WebException();};
        Deny(()=>c.Disconnect(cal,true),"Revocation outage reported");
        Check(!c.accounts.ContainsKey(cal)&&calls==1,"Local removal despite outage, no retry");
        SessionChecks();LifecycleTests();GmailOwnerChecks();
        Check(!GmailPermissionDenied("{\"error\":{\"errors\":[{\"reason\":\"userRateLimitExceeded\"}]}}"),"Quota 403 leaves mailbox available");
        Check(GmailPermissionDenied("{\"error\":{\"errors\":[{\"reason\":\"insufficientPermissions\"}]}}"),"Permission 403 requires reauthorization");
    }
    static void GmailOwnerChecks(){
        var gate=new AccountGate{ownerEmail="owner.fixture@gmail.com"};
        string subject="1001",email="other.fixture@gmail.com";
        bool verified=true;
        gate.client.send=(url,token,form)=>new D{{"sub",subject},{"email",email},{"email_verified",verified}};
        gate.authorize=service=>gate.client.Accept(service,Grant(Scope(service),"fixture"));
        Action signin=()=>{
            string header;
            gate.Handle(new D{{"action","signin"},{"confirm","signin"}},null,out header);
        };
        Deny(signin,"Wrong Gmail owner address rejected");
        email="owner.fixture@gmail.com";verified=false;
        Deny(signin,"Unverified Gmail address rejected");
        verified=true;
        signin();
        Check(gate.owner=="1001","Verified Gmail sign-in pins the Google subject");
        gate.Close();subject="1002";
        Deny(signin,"Changed Google subject rejected in the same process");
    }
    static void SessionChecks(){
        var g=new AccountGate();
        string cookie=null;
        string active="one";
        int hits=0;
        g.client.send=(url,credential,body)=>{
            if(url.Contains("userinfo")&&credential!="login")return new D{{"sub",credential},{"email_verified",true},{"email",credential+"@example.org"}};
            if(url=="https://openidconnect.googleapis.com/v1/userinfo")
                return Parse("{\"sub\":\"owner\",\"email_verified\":true,\"email\":\"test@example.org\"}");
            if(url==Gmail+"profile")return new D{{"emailAddress",credential+"@example.org"}};
            if(url.StartsWith(Gmail+"messages?")){
                hits++;
                if(credential!="two")throw new Exception();
                return new D();
            }
            throw new Exception();
        };
        Func<string,string,string,D> call=(action,id,review)=>{
            string header;
            var response=g.Handle(new D{{"action",action},{"account",id},{"confirm",action},{"operation","read"},{"review",review}},cookie,out header);
            if(header.StartsWith("Set-Cookie: __Host-alpha=")){
                Check(header.Contains("HttpOnly")&&header.Contains("SameSite=Strict")&&header.Contains("Secure"),"Protected session cookie");
                cookie=header.Substring(12).Split(';')[0];
            }
            return Parse(Json(response));
        };
        Deny(()=>call("signin","",""),"Default mode blocks sign-in");
        g.gmailReady=true;
        g.authorize=kind=>g.client.Accept(kind,Grant(Scope(kind),kind=="signin"?"login":active));
        Deny(()=>call("add","",""),"Deny mailbox before app login");
        g.owner="wrong";
        Deny(()=>call("signin","",""),"Wrong owner refused");
        g.owner="owner";
        call("signin","","");
        Check(((object[])call("status","","")["accounts"]).Length==0,"App login does not grant mail");
        string first=call("add","","")["selected"].ToString();
        string old=Str(call("review",first,""),"review");
        active="two";
        string second=call("add","","")["selected"].ToString();
        Deny(()=>call("approve",first,old),"Reject cross-account approval");
        call("select",first,"");
        Deny(()=>call("approve",first,old),"Switching back does not revive stale review");
        call("select",second,"");
        string pending=Str(call("review",second,""),"review");
        Check(hits==0,"No header reads before approval");
        call("approve",second,pending);
        Deny(()=>call("approve",second,pending),"No replay of approved read");
        Check(hits==1,"Exactly one selected-mailbox read");
        string previous=cookie;cookie="wrong";
        Deny(()=>call("review",second,""),"Wrong session cannot review");
        cookie=previous;call("logout","","");
        Check(!g.Auth(previous)&&g.client.accounts.Count==0,"Logout removes all grants locally");
    }
}



