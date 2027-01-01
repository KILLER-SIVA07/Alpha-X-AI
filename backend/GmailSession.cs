using System;
using System.Net;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using D=System.Collections.Generic.Dictionary<string,object>;

partial class Connections {
    internal sealed class MailError:Exception {
        internal readonly string code;
        internal MailError(string reason){code=reason;}
    }
    internal const string TokenUrl="https://oauth2.googleapis.com/token";
    internal string mailClientId;
    internal bool allowRefresh;
    internal Func<Flow,string> fixtureCallback;
    static bool ValidToken(string token){
        return token.Length>0&&token.Length<8192&&token.All(ch=>ch>32&&ch<127);
    }
    internal sealed partial class Account {
        internal string googleSub,mailMode;
        byte[] refresh;
        internal DateTime renewUntil;
        internal bool CanRenew {get{return service=="gmail"&&refresh!=null&&DateTime.UtcNow<renewUntil;}}
        internal bool Usable {get{return sealedToken!=null&&expires>DateTime.UtcNow;}}
        byte[] RefreshBinding(){return Encoding.UTF8.GetBytes("AlphaX.Gmail.Refresh.v1|"+googleSub+"|"+subject+"|"+mailMode);}
        internal void SealRefresh(D grant){
            string value=Str(grant,"refresh_token");
            Require(ValidToken(value));
            var seconds=grant.ContainsKey("refresh_token_expires_in")?Convert.ToInt64(grant["refresh_token_expires_in"]):3600;
            Require(seconds>0);
            renewUntil=DateTime.UtcNow.AddSeconds(Math.Min(3600L,seconds));
            var bytes=Encoding.UTF8.GetBytes(value);
            try{refresh=ProtectedData.Protect(bytes,RefreshBinding(),DataProtectionScope.CurrentUser);}
            finally{Array.Clear(bytes,0,bytes.Length);}
        }
        internal string RefreshToken(){
            Require(CanRenew);
            var bytes=ProtectedData.Unprotect(refresh,RefreshBinding(),DataProtectionScope.CurrentUser);
            try{return Encoding.UTF8.GetString(bytes);}finally{Array.Clear(bytes,0,bytes.Length);}
        }
        internal void ForgetRefresh(){
            if(refresh!=null)Array.Clear(refresh,0,refresh.Length);
            refresh=null;
        }
        internal void RejectAccess(){
            expires=DateTime.MinValue;
            if(sealedToken!=null)Array.Clear(sealedToken,0,sealedToken.Length);
            sealedToken=null;
        }
        internal void CheckFailure(Exception ex){
            var web=ex as WebException;
            using(var response=web==null?null:web.Response as HttpWebResponse){
                if(response==null)return;
                if(response.StatusCode==HttpStatusCode.Unauthorized){RejectAccess();return;}
                if(response.StatusCode==HttpStatusCode.Forbidden){
                    try{if(GmailPermissionDenied(Read(response.GetResponseStream())))RejectAccess();}
                    catch(System.IO.IOException){}
                }
            }
        }
    }
    internal static bool GmailPermissionDenied(string body){
        try{
            var error=(D)Parse(body)["error"];
            if(!error.ContainsKey("errors"))return false;
            var failures=(object[])error["errors"];
            return failures.Length>0&&failures.All(entry=>{
                var reason=Str((D)entry,"reason");
                return reason=="insufficientPermissions"||reason=="authError";
            });
        }catch{return false;}
    }
    internal bool Renew(int slot){
        var a=accounts[slot];
        Require(a.CanRenew&&!String.IsNullOrWhiteSpace(mailClientId)&&mailUpgrade==0);
        var before=a.renewUntil;
        try{
            var old=a.RefreshToken();
            string request=Form("client_id",mailClientId,"grant_type","refresh_token","refresh_token",old);
            var secret=Secret("DESK_GOOGLE_CLIENT_SECRET");
            if(!String.IsNullOrEmpty(secret))request+="&"+Form("client_secret",secret);
            var grant=send(TokenUrl,null,request);
            Require(grant!=null&&!grant.ContainsKey("error")&&a.CanRenew);
            bool retained=!grant.ContainsKey("refresh_token");
            if(retained)grant["refresh_token"]=old;
            mailUpgrade=slot;allowRefresh=true;
            Require(Accept(a.mailMode,grant)==slot);
            if(retained&&accounts[slot].renewUntil>before)accounts[slot].renewUntil=before;
            return true;
        }catch(Exception ex){
            var web=ex as WebException;
            if(web!=null&&web.Response!=null)web.Response.Close();
            // Ambiguous rotation, outage and invalid_grant all require a fresh consent.
            a.RejectAccess();a.ForgetRefresh();
            return false;
        }finally{mailUpgrade=0;allowRefresh=false;}
    }
}

partial class Connections {
    internal static void LifecycleTests(){
        Action<bool,string> check=(ok,label)=>{Console.WriteLine((ok?"PASS ":"FAIL ")+label);Require(ok);};
        Action<Action,string> deny=(attempt,label)=>{bool refused=false;try{attempt();}catch{refused=true;}check(refused,label);};
        var g=new AccountGate{gmailReady=true,owner="owner"};
        var c=g.client;
        c.mailClientId="synthetic-client";
        string cookie="",selected="",ticket="",user="first",scenario="",renewal="session",previous="",lastForm="";
        int calls=0,revokes=0,apiReads=0;
        bool unique=true,offline=false;
        c.approve=details=>scenario!="cancel";
        c.fixtureCallback=f=>{
            var query=System.Web.HttpUtility.ParseQueryString(new Uri(f.Url()).Query);
            Require(query["client_id"]=="synthetic-client"&&query["scope"]==Scope("gmail")&&query["prompt"]=="select_account consent");
            offline=query["access_type"]=="offline";
            unique=unique&&query["state"]!=previous;
            previous=query["state"];
            string result=scenario=="denied"?"error=access_denied":"code=synthetic-code";
            return "GET /?"+result+"&state="+previous+" HTTP/1.1\r\nHost: 127.0.0.1:"+(scenario=="host"?"1":"15321")+"\r\n\r\n";
        };
        c.send=(url,key,form)=>{
            if(url==TokenUrl){
                calls++;lastForm=form;
                var p=System.Web.HttpUtility.ParseQueryString(form);
                Require(p["client_id"]=="synthetic-client"&&key==null);
                bool refresh=p["grant_type"]=="refresh_token";
                if(!refresh)Require(p["code_verifier"].Length==43&&p["code"]=="synthetic-code"&&p["redirect_uri"]=="http://127.0.0.1:15321/");
                if(scenario=="invalid")return new D{{"error","invalid_grant"}};
                if(scenario=="outage")throw new WebException();
                var grant=new D{{"scope",Scope("gmail").Replace(" email "," https://www.googleapis.com/auth/userinfo.email ")+(scenario=="scope"?" extra":"")},
                    {"token_type","Bearer"},{"access_token","access-"+user},{"expires_in",3600}};
                if(scenario!="omit")grant["refresh_token"]=(refresh?"rotated-":"refresh-")+user;
                return grant;
            }
            if(url==GoogleIdentity){
                if(key=="login")return new D{{"sub","owner"},{"email_verified",true},{"email","owner@example.org"}};
                return new D{{"sub",scenario=="different"?"changed":user},{"email_verified",scenario!="unverified"},{"email",user+"@example.org"}};
            }
            if(url==Gmail+"profile"){
                Require(key=="access-"+user);
                return new D{{"emailAddress",(scenario=="mismatch"?"other":user)+"@example.org"}};
            }
            if(url==Revoke){
                revokes++;lastForm=form;
                if(scenario=="outage")throw new WebException();
                return new D();
            }
            apiReads++;throw new Exception();
        };
        g.authorize=kind=>kind=="signin"?c.Accept(kind,new D{{"scope","openid email"},{"token_type","Bearer"},{"access_token","login"},{"expires_in",3600}}):c.Connect(kind);
        Func<string,string,D> run=(action,op)=>{
            string header;
            var res=g.Handle(new D{{"action",action},{"confirm",action=="reconnect"?"gmail":action},{"account",selected},
                {"review",ticket},{"operation",op},{"renewal",renewal}},cookie,out header);
            if(action=="signin")cookie=header.Substring(12).Split(';')[0];
            return Parse(Json(res));
        };
        Action<string> review=op=>ticket=Str(run("review",op),"review");
        Func<string,D> approve=op=>run("approve",op);
        run("signin","");
        foreach(string bad in new[]{"cancel","denied","host","scope","unverified","mismatch"}){
            scenario=bad;deny(()=>run("add",""),"Add emails rejects "+bad);
        }
        check(calls==3&&c.accounts.Count==1&&!c.allowRefresh,"No exchange after cancelled or invalid callback and no partial account");
        scenario="";
        var first=run("add","");selected=first["selected"].ToString();
        int id=int.Parse(selected);
        check(offline&&c.accounts[id].CanRenew&&c.accounts[id].googleSub==user,"Opt-in refresh and verified stable identity");
        check(!Json(first).Contains("refresh-first")&&!Json(first).Contains("access-first")&&!Json(first).Contains("synthetic-client"),"Status contains no grants or client ID");
        deny(()=>run("add",""),"Duplicate mailbox rejected");
        user="second";renewal="";
        int second=Convert.ToInt32(run("add","")["selected"]);
        check(!offline&&!c.accounts[second].CanRenew&&unique,"Independent consent, no unsolicited refresh storage");
        deny(()=>review("renew"),"No renewal for unselected mailbox");
        run("select","");
        deny(()=>run("reconnect",""),"Reconnect cannot change account");
        user="first";scenario="different";
        deny(()=>run("reconnect",""),"Same address with different Google subject refused");
        scenario="";renewal="session";
        var old=c.accounts[id];old.expires=DateTime.MinValue;
        deny(()=>run("mailReview","inbox"),"Expired access cannot read");
        review("renew");approve("renew");
        check(lastForm.Contains("refresh_token=refresh-first")&&c.accounts[id].RefreshToken()=="rotated-first"&&!old.CanRenew,"Renew selected account and rotate protected refresh token");
        deny(()=>approve("renew"),"No renewal replay");
        scenario="omit";review("renew");approve("renew");
        check(c.accounts[id].RefreshToken()=="rotated-first","Missing rotation retains only same-slot refresh");
        foreach(string bad in new[]{"different","invalid","scope","outage"}){
            scenario=bad;review("renew");var result=approve("renew");
            check(Str(result,"notice").Contains("Reconnect")&&!c.accounts[id].Usable&&!c.accounts[id].CanRenew&&c.accounts[second].Usable,"Renewal fails closed for "+bad);
            scenario="";run("reconnect","");
        }
        review("revoke");run("select","");
        deny(()=>approve("revoke"),"Switch cancels revocation");
        check(revokes==0,"No unapproved revocation");
        review("revoke");var revoked=approve("revoke");
        check(revokes==1&&lastForm=="token=refresh-first"&&!c.accounts.ContainsKey(id)&&c.accounts[second].Usable&&Str(revoked,"notice").Contains("accepted"),"Revoke selected grant only");
        selected=second.ToString();run("select","");scenario="outage";review("revoke");
        check(Str(approve("revoke"),"notice").Contains("unconfirmed")&&!c.accounts.ContainsKey(second)&&revokes==2,"Failed remote revoke drops local slot");
        check(apiReads==0,"No mailbox operations during consent or renewal");
        scenario="";int final=Convert.ToInt32(run("add","")["selected"]);
        var last=c.accounts[final];run("logout","");
        check(!last.CanRenew&&!last.Usable,"Logout clears both protected tokens");
    }
}

