using System;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Threading;
using D=System.Collections.Generic.Dictionary<string,object>;

class SessionAI:Providers {
    internal static bool active;
    internal Func<char> next=()=>Console.ReadKey(true).KeyChar;
    internal Action<string> write=s=>Console.Write(s);
    internal Func<bool> ready=()=>Console.KeyAvailable;
    internal Func<long> elapsed;
    // No ReadLine, shell arguments, redirected entry, clipboard integration or file storage.
    byte[] Input(int max,bool masked,bool timed=false){
        var bytes=new byte[max];
        int n=0;
        bool bad=false;
        try{
            while(true){
                if(timed){
                    if(elapsed()>=60000)return null;
                    if(!ready()){Thread.Sleep(60);continue;}
                }
                char c=next();
                if(c==27)return null;
                if(c=='\r'){
                    if(bad||n==0)return null;
                    var value=new byte[n];
                    Array.Copy(bytes,value,n);
                    return value;
                }
                if(c=='\b'){
                    if(n>0){bytes[--n]=0;write("\b \b");}
                    continue;
                }
                if(c<33||c>126||n==max){bad=true;continue;}
                bytes[n++]=(byte)c;
                write(masked?"*":c.ToString());
            }
        }finally{Array.Clear(bytes,0,bytes.Length);write("\n");}
    }
    string Field(string label,int max){
        write(label);
        var value=Input(max,false);
        return value==null?"":Encoding.ASCII.GetString(value);
    }
    bool Agree(string message){return Field(message+" Type YES and press Enter to approve: ",3)=="YES";}
    Provider Entry(bool google,bool backup){
        string name=google?"Gemini":"Groq";
        write("\n"+name+" "+(backup?"backup":"primary")+" - verify free tier, privacy and limits first.\n");
        if(!Agree("I verified no paid overage for this service and model."))return null;
        if(!Agree(backup?"Allow this backup to receive the same prompt and selected document preview on fallback?":
            "Allow this primary to receive my prompts and selected document previews?"))return null;
        var model=Field("Public model ID (visible, never a key): ",100);
        if(!Regex.IsMatch(model,@"^[a-zA-Z0-9][a-zA-Z0-9._:/-]{0,99}$"))return null;
        int daily,tokens;
        if(!int.TryParse(Field("Requests per 24 hours (1-5), 1 per minute: ",1),out daily)||daily<1||daily>5)return null;
        if(!int.TryParse(Field("Maximum output tokens per request (1-256): ",3),out tokens)||tokens<1||tokens>256)return null;
        var p=new Provider{name=name,url=google?Gemini:Groq,model=model,freeOnlyConfirmed=true,
            fallbackApproved=backup,rpm=1,daily=daily,maxTokens=tokens};
        write(name+" KEY (masked, session only). Enter to finish or Esc to cancel: ");
        var raw=Input(512,true);
        if(raw==null)return null;
        try{
            if(raw.Length<12)return null;
            p.protectedKey=ProtectedData.Protect(raw,p.Binding(),DataProtectionScope.CurrentUser);
            return p;
        }finally{Array.Clear(raw,0,raw.Length);}
    }
    internal static void Clear(){
        ImageProvider.Clear();
        active=false;
        foreach(var p in all)p.Forget();
        all=new Provider[0];
    }
    void Status(){
        write("\nSession only. Keys are unverified. Local caps reset on exit.\n");
        if(all.Length==0)write("No providers configured.\n");
        write("Cloudflare images: "+ImageProvider.State+"\n");
        var now=DateTime.UtcNow;
        foreach(var p in all){
            int day=p.calls.Count(t=>t>now.AddDays(-1)),minute=p.calls.Count(t=>t>now.AddMinutes(-1));
            write((p.fallbackApproved?"Approved backup ":"Primary ")+p.name+" | "+minute+"/1 minute, "+day+"/"+p.daily+
                " day, "+p.maxTokens+" output tokens | "+(now<p.until?p.reason:minute>=1||day>=p.daily?"local cap reached":"configured")+"\n");
        }
    }
    internal bool Setup(){
        write("Alpha X Personal AI - temporary keys on this PC only. No live validation.\nUse a trusted private console. All fields except KEY are visible.\n");
        while(true){
            Status();
            var choice=Field("G/R chat provider, B backup, D drop backup, I Cloudflare images, U remove image token, X clear all, S start, Q quit. Press Enter: ",1).ToUpperInvariant();
            if(choice=="Q"){Clear();return false;}
            if(choice=="X"){Clear();continue;}
            if(choice=="D"&&all.Length==2){all[1].Forget();all=new[]{all[0]};continue;}
            if(choice=="I"){ConfigureImage();continue;}
            if(choice=="U"){ImageProvider.Clear();continue;}
            if(choice=="S"&&(all.Length>0||ImageProvider.credential!=null)){active=true;return true;}
            bool backup=choice=="B"&&all.Length>0;
            if(!backup&&choice!="G"&&choice!="R")continue;
            var p=Entry(backup?all[0].url==Groq:choice=="G",backup);
            if(p==null){write("Cancelled or invalid field. Existing configuration unchanged.\n");continue;}
            if(backup){
                if(all.Length==2)all[1].Forget();
                all=new[]{all[0],p};
            }else{
                foreach(var old in all)old.Forget();
                all=new[]{p};
            }
        }
    }
    void ConfigureImage(){
        if(!Agree("I verified Workers Free and approve sending reviewed image prompts to Cloudflare."))return;
        var account=Field("Public Cloudflare account ID: ",32);
        string url;
        try{url=ImageProvider.Endpoint(account);}catch(FormatException){write("Invalid account ID.\n");return;}
        write("Workers AI TOKEN (masked, session only). Enter to finish or Esc to cancel: ");
        var raw=Input(512,true);
        if(raw==null)return;
        try{
            if(raw.Length<12)return;
            var target=new Provider{url=url};
            target.protectedKey=ProtectedData.Protect(raw,target.Binding(),DataProtectionScope.CurrentUser);
            ImageProvider.Clear();
            ImageProvider.credential=target;
        }finally{Array.Clear(raw,0,raw.Length);}
    }
    internal bool Confirm(string code,bool pairing=false,bool image=false){
        if(!Regex.IsMatch(code??"",@"\A[0-9]{8}\z"))return false;
        var timer=Stopwatch.StartNew();
        if(elapsed==null)elapsed=()=>timer.ElapsedMilliseconds;
        write(pairing?"Pair this browser only if you clicked Pair on this PC. Type the 8 digits displayed there within 60s or Esc to decline: ":(image?"Image prompt for Cloudflare":"AI request for "+string.Join(" then ",Approved().Select(p=>p.name)))+
            ". Only approve your own pending turn. Enter its 8 digits from Chat within 60s or Esc to refuse: ");
        var entered=Input(8,true,true);
        bool ok=entered!=null&&Encoding.ASCII.GetString(entered)==code;
        write(ok?"Approved. Wait for completion.\n":"Declined or timed out. Nothing sent.\n");
        return ok;
    }
    internal static bool Stop(){
        if(!Console.KeyAvailable)return false;
        char c=Console.ReadKey(true).KeyChar;
        if(c=='s'||c=='S')new SessionAI().Status();
        return c=='q'||c=='Q';
    }
    internal bool SetupAccounts(AccountGate gate){
        write("Alpha X private account setup. Enter only approved OAuth client details. Press Esc to cancel a field.\n");
        string owner=Field("Your Gmail address for Alpha X sign-in, or a verified Google subject: ",255);
        string login=Field("Google Desktop client ID for app sign-in: ",150);
        bool gmailOwner=AccountGate.ValidOwnerGmail(owner);
        if((!gmailOwner&&!Regex.IsMatch(owner,@"\A[0-9]{1,64}\z"))||!GoogleClientId(login)){
            write("Setup stopped. Enter a Gmail address or verified Google subject and a Desktop client ID.\n");
            return false;
        }
        string gmail=Field("Separate Gmail Desktop client ID (Enter to skip): ",150);
        if(gmail!=""&&(!GoogleClientId(gmail)||gmail==login)){
            write("Setup stopped. Gmail needs a different Desktop client.\n");
            return false;
        }
        string linked=Field("Approved LinkedIn native PKCE client ID (Enter to skip): ",80);
        if(linked!=""&&!Regex.IsMatch(linked,@"\A[a-zA-Z0-9_-]{1,80}\z"))return false;
        if(!Agree("Start a local session with these clients? Gmail starts with header access. LinkedIn starts with identity access."))return false;
        ReadClientSecret(gate.client,"ALPHA_LOGIN_CLIENT_SECRET","Google app sign-in");
        if(gmail!="")ReadClientSecret(gate.client,"DESK_GOOGLE_CLIENT_SECRET","Gmail");
        gate.owner=gmailOwner?null:owner;
        gate.ownerEmail=gmailOwner?owner:null;
        gate.client.loginClientId=login;
        gate.client.mailClientId=gmail;
        gate.client.linkedClientId=linked;
        gate.client.nativeLinkedIn=linked!="";
        gate.EnableConfiguredClients();
        return true;
    }
    static bool GoogleClientId(string value){
        return Regex.IsMatch(value,@"\A[a-zA-Z0-9_-]+\.apps\.googleusercontent\.com\z");
    }
    void ReadClientSecret(Connections client,string key,string label){
        write(label+" client secret (masked. Enter to skip if none was issued): ");
        var raw=Input(512,true);
        if(raw==null)return;
        try{client.SealClientSecret(key,raw);}
        finally{Array.Clear(raw,0,raw.Length);}
    }
    internal static void Test(){
        Clear();
        var log=new StringBuilder();
        Func<string,SessionAI> fixture=input=>{
            int i=0;
            return new SessionAI{next=()=>input[i++],ready=()=>true,write=s=>log.Append(s)};
        };
        Action<bool,string> check=(ok,label)=>{
            if(!ok)throw new Exception();
            Console.WriteLine("PASS "+label);
        };
        const string first="dummy-first-only",second="dummy-other-only";
        const string setup="YES\rYES\rmodel-test\r2\r128\r";
        check(!fixture("G\rNO\rQ\r").Setup()&&all.Length==0,"Free confirmation required");
        check(!fixture("G\rYES\rNO\rQ\r").Setup()&&all.Length==0,"Prompt consent required");
        check(!fixture("G\rYES\rYES\rmodel\r6\rQ\r").Setup(),"Daily cap rejects excess");
        check(!fixture("G\rYES\rYES\rmodel\r3\r257\rQ\r").Setup(),"Output cap rejects excess");
        check(fixture("G\r"+setup+first+"x\b\rB\rYES\rNO\rS\r").Setup()&&active&&all.Length==1,"Unapproved backup absent");
        check(all[0].key==null&&all[0].Credential()==first&&Eligible(all[0]),"Masked correction and DPAPI round trip");
        var old=all[0].protectedKey;
        check(fixture("R\r"+setup+second+"\rB\r"+setup+first+"\rS\r").Setup()&&old.All(b=>b==0)&&
            Approved().Count()==2&&all[0].url==Groq&&all[1].url==Gemini,"Replace primary, erase buffer and approve backup");
        var backup=all[1].protectedKey;
        check(fixture("B\r"+setup+"\u001bD\rS\r").Setup()&&all.Length==1&&backup.All(b=>b==0),"Cancel edit and remove backup");
        var p=all[0];
        check(p.rpm==1&&p.daily==2&&p.maxTokens==128&&p.Credential()==second,"Selected caps and provider");
        int calls=0;
        Func<Provider,string,string> local=(entry,body)=>{calls++;return "synthetic";};
        Ask("fixture",local);Ask("fixture",local);
        check(calls==1,"Minute cap before transport");
        p.calls.Clear();p.calls.Enqueue(DateTime.UtcNow.AddHours(-2));p.calls.Enqueue(DateTime.UtcNow.AddHours(-1));
        Ask("fixture",local);
        check(calls==1,"Daily cap before transport");
        var console=fixture("12345678\r");
        check(!console.Confirm("")&&console.Confirm("12345678"),"Only matching turn accepted");
        check(!fixture("00000000\r").Confirm("12345678")&&!fixture("\u001b").Confirm("12345678"),"Mismatch and escape refuse");
        console=fixture("");console.elapsed=()=>60000;
        check(!console.Confirm("12345678"),"Timed out turn refused");
        console.Status();
        check(!log.ToString().Contains(first)&&!log.ToString().Contains(second)&&log.ToString().Contains("****************")&&
            !Payload(p,"fixture").Contains(second),"No key in console output or request body");
        var last=p.protectedKey;
        check(!fixture("X\rQ\r").Setup()&&last.All(b=>b==0)&&!active&&all.Length==0,"Clear and quit");
        TestPrivateAccountSetup(fixture,check,log);
        ImageProvider.Test();
        TestConversation(check);
    }
    static void TestConversation(Action<bool,string> check){
        var input=Parse("{\"history\":[{\"role\":\"user\",\"content\":\"Explain gravity\"},{\"role\":\"assistant\",\"content\":\"Gravity attracts matter.\"}]}");
        var turns=Conversation(input["history"]);
        var provider=new Provider{url=Gemini,model="example",maxTokens=64};
        var payload=(object[])Parse(Payload(provider,"Give another example.",turns))["messages"];
        check(payload.Length==4&&Str((D)payload[1],"content")=="Explain gravity"&&
            Str((D)payload[2],"role")=="assistant"&&Str((D)payload[3],"content")=="Give another example.",
            "Ordered follow-up context");
        bool rejected=false;
        var invalid=Parse("{\"history\":[{\"role\":\"system\",\"content\":\"fixture\"},{\"role\":\"assistant\",\"content\":\"fixture\"}]}");
        try{Conversation(invalid["history"]);}catch(FormatException){rejected=true;}
        check(rejected,"Untrusted roles rejected");
        rejected=false;
        turns[0]["content"]=new string('a',1801);
        try{Conversation(turns);}catch(FormatException){rejected=true;}
        check(rejected,"Context length bounded");
    }
    static void TestPrivateAccountSetup(Func<string,SessionAI> fixture,Action<bool,string> check,StringBuilder log){
        const string login="test-login.apps.googleusercontent.com";
        const string gmail="test-mail.apps.googleusercontent.com";
        const string secret="synthetic-client-secret";
        var gate=new AccountGate();
        try{
            check(!fixture("123456\r"+login+"\r"+login+"\r").SetupAccounts(gate)&&gate.authorize==null,
                "Private setup rejects a shared client");
            check(fixture("123456\r"+login+"\r"+gmail+"\rtest-linkedin\rYES\r"+secret+"\r\r").SetupAccounts(gate),
                "Private setup accepts separate synthetic clients");
            check(gate.gmailReady&&gate.linkedReady&&!gate.mailEnabled&&!gate.posts.Enabled&&gate.client.accounts.Count==0,
                "Private setup leaves mail writes and publishing off and creates no grants");
            check(!log.ToString().Contains(secret),"Private setup masks the client secret");
        }finally{gate.Close();gate.client.ClearClientSecrets();}
    }
}

