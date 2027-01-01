using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using D=System.Collections.Generic.Dictionary<string,object>;

partial class GmailActions {
    internal static void Test(){
        Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);};
        Action<Action,string> deny=(f,label)=>{bool blocked=false;try{f();}catch{blocked=true;}check(blocked,label);};
        var temp=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"AlphaMail-"+Guid.NewGuid().ToString("N"));
        var fingerprint=Hash(Utf.GetBytes("synthetic draft"));
        ReserveIn(temp,fingerprint);
        try{
            deny(()=>ReserveIn(temp,fingerprint),"Disk reservation rejects an existing send attempt");
        }finally{
            System.IO.File.Delete(System.IO.Path.Combine(temp,fingerprint));
            System.IO.Directory.Delete(temp);
        }
        var g=new AccountGate{owner="owner",gmailReady=true};
        var m=g.mailOps;
        var rulesPath=System.IO.Path.Combine(temp,"test-rules.dpapi");
        m.senderRules=new SenderRules(rulesPath);
        string cookie="",user="one",account="",history="1",handle="",ticket="",grant="gmailSend";
        string to="receiver@example.org",body="Hello, synthetic!",file="check.txt",bytes=Enc("demo");
        string last="",raw="",token="",reply="",submittedThread="",subject="Subject",destination="";
        int changes=0,reads=0;
        bool trash=false,spam=false,lost=false,changed=false;
        var hashes=new HashSet<string>();
        m.reserve=h=>Need(hashes.Add(h));
        m.post=(url,key,json)=>{
            changes++;last=url;token=key;
            if(lost)throw new TimeoutException();
            if(url==Root+"/send"){
                var payload=Parse(json);
                submittedThread=Str(payload,"threadId");
                var data=Str(payload,"raw").Replace('-','+').Replace('_','/');
                raw=Encoding.UTF8.GetString(Convert.FromBase64String(data.PadRight((data.Length+3)/4*4,'=')));
                return new D{{"id","sent"}};
            }
            if(url.EndsWith("/modify")){
                var edit=Parse(json);
                string add=(string)((object[])edit["addLabelIds"]).Single();
                string remove=(string)((object[])edit["removeLabelIds"]).Single();
                Need((add=="SPAM"&&remove=="INBOX"&&!spam)||(add=="INBOX"&&remove=="SPAM"&&spam));
                spam=add=="SPAM";
                return new D{{"id","msg"},{"labelIds",new object[]{add}}};
            }
            Need(json==null);
            trash=url.EndsWith("/trash");
            return new D{{"id","msg"},{"labelIds",new object[]{trash?"TRASH":"INBOX"}}};
        };
        g.client.send=(url,key,form)=>{
            if(url.Contains("userinfo"))return new D{{"sub",key},{"email_verified",true},{"email",key+"@example.org"}};
            if(url==Connections.Gmail+"profile")return new D{{"emailAddress",key+"@example.org"}};
            reads++;token=key;
            if(url.StartsWith(Root+"?"))return Parse("{\"messages\":[{\"id\":\"msg\"}]}");
            Need(url.StartsWith(Root+"/msg?"));
            var dto=Parse("{\"id\":\"msg\",\"threadId\":\"thread-demo\",\"payload\":{\"headers\":[{\"name\":\"From\",\"value\":\"Test <sender@example.org>\"},{\"name\":\"Subject\",\"value\":\"Synthetic\"},{\"name\":\"Message-ID\",\"value\":\"<test@example.org>\"}],\"mimeType\":\"text/plain\",\"body\":{\"data\":\"SGVsbG8\"}}}");
            dto["labelIds"]=changed?new object[]{"INBOX","STARRED"}:new object[]{trash?"TRASH":spam?"SPAM":"INBOX"};
            if(history!="")dto["historyId"]=history;
            return dto;
        };
        g.authorize=kind=>g.client.Accept(kind,new D{{"scope",Connections.Scope(kind)},{"access_token",kind=="signin"?"owner":user},{"token_type","Bearer"},{"expires_in",3600}});
        Func<string,string,D> run=(action,op)=>{
            string header;
            var result=g.Handle(new D{{"action",action},{"account",account},{"operation",op},{"review",ticket},{"handle",handle},
                {"confirm",action=="mailAccess"?grant:action},{"grant",grant},{"to",to},{"subject",subject},{"body",body},{"filename",file},{"attachment",bytes},{"reply",reply},{"destination",destination}},cookie,out header);
            if(action=="signin")cookie=header.Substring(12).Split(';')[0];
            return Parse(Json(result));
        };
        Action<string> review=op=>ticket=Str(run("mailReview",op),"review");
        Func<string,D> approve=op=>run("mailApprove",op);
        Func<string,D> list=op=>{review(op);return (D)((object[])approve(op)["rows"])[0];};
        run("signin","");
        string first=account=run("add","")["selected"].ToString();
        deny(()=>run("mailAccess",""),"Additional permissions disabled by default");
        g.mailEnabled=true;
        deny(()=>review("send"),"Metadata cannot send");
        deny(()=>review("body"),"Metadata cannot read bodies");
        deny(()=>review("bin"),"Metadata cannot list Trash");
        var item=list("inbox");handle=Str(item,"handle");
        check(reads==2&&token=="one"&&Str(item,"summary").Contains("Synthetic"),"Approved header read");
        check(Str((D)item["advice"],"hint").Contains("undecided"),"Neutral mail stays unclassified");
        var signal=Parse("{\"labelIds\":[\"IMPORTANT\"],\"payload\":{\"headers\":[{\"name\":\"Subject\",\"value\":\"Please confirm?\"}]}}");
        var advice=Advice(signal);
        check(Str(advice,"hint").Contains("Gmail marked")&&Str(advice,"draft").Contains("confirm")&&!advice.ContainsKey("to"),"Local reply suggestion never selects a recipient");
        var urgent=Advice(Parse("{\"payload\":{\"headers\":[{\"name\":\"Subject\",\"value\":\"Deadline today\"}]}}"));
        check(Str(urgent,"hint").Contains("suggests")&&reads==2&&changes==0,"Deadline hint without extra API calls");
        user="two";
        deny(()=>run("mailAccess",""),"Reject mismatched consent identity");
        string second=account=run("add","")["selected"].ToString();
        grant="gmailRead";run("mailAccess","");
        deny(()=>review("body"),"No handle transfer between accounts");
        handle=Str(list("inbox"),"handle");
        review("body");check(Str(approve("body"),"text")=="Hello"&&token=="two","Selected plain text read");
        deny(()=>review("send"),"Read only cannot send");
        account=first;run("select","");
        grant="gmailSend";user="one";run("mailAccess","");
        deny(()=>review("trash"),"Send grant cannot trash");
        deny(()=>review("spamList"),"Send grant cannot review Spam");
        to="x@example.org\r\nBcc: bad@example.org";deny(()=>review("send"),"Header injection rejected");
        to="receiver@example.org";file="bad.exe";deny(()=>review("send"),"Unsupported attachment rejected");file="check.txt";
        review("send");run("mailCancel","");deny(()=>approve("send"),"Cancel consumes server review");
        review("send");m.pending.expiry=DateTime.MinValue;deny(()=>approve("send"),"Expired send blocked");
        review("send");account=second;run("select","");account=first;run("select","");
        deny(()=>approve("send"),"Switch back cannot revive send");
        var preview=run("mailReview","send");ticket=Str(preview,"review");
        check(changes==0&&Str(preview,"details").Contains(body)&&Str(preview,"details").Contains(file)&&Str(preview,"details").Contains(to),"Review before write");
        body="tampered";to="changed@example.org";bytes=Enc("changed");
        check((bool)approve("send")["ok"]&&token=="one"&&last==Root+"/send"&&raw.Contains("To: receiver@example.org")&&raw.Contains(Enc("Hello, synthetic!"))&&raw.Contains(Enc("demo"))&&raw.Contains("check.txt"),"Immutable approved MIME and selected credential");
        deny(()=>approve("send"),"No replay");
        review("send");lost=true;check(!(bool)approve("send")["ok"]&&changes==2,"Timeout unknown, no retry");
        lost=false;review("send");check(!(bool)approve("send")["ok"]&&changes==2,"New review of uncertain duplicate blocked");
        file="photo.png";deny(()=>review("send"),"Reject non-image bytes with image name");
        bytes="iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=";
        review("send");
        check(m.pending.details.Contains("image/png")&&m.pending.details.Contains(Hash(Convert.FromBase64String(bytes))),"Image review bound to exact bytes");
        run("mailCancel","");
        file="";bytes="";
        grant="gmailTrash";run("mailAccess","");
        deny(()=>review("send"),"Modify alone cannot enable app sends");
        handle=Str(list("inbox"),"handle");review("trash");history="2";
        deny(()=>approve("trash"),"Changed message blocks Trash");
        history="";handle=Str(list("inbox"),"handle");review("trash");changed=true;
        deny(()=>approve("trash"),"Changed labels without history block Trash");
        changed=false;
        handle=Str(list("inbox"),"handle");review("trash");
        check((bool)approve("trash")["ok"]&&last==Root+"/msg/trash"&&changes==3&&token=="one","Approved message Trash");
        deny(()=>approve("trash"),"No repeated Trash");
        handle=Str(list("bin"),"handle");review("restore");
        check((bool)approve("restore")["ok"]&&last==Root+"/msg/untrash"&&!trash&&changes==4,"Separate reviewed restore");
        handle=Str(list("inbox"),"handle");
        deny(()=>review("unspam"),"Inbox message cannot use Spam restore action");
        review("spam");
        check((bool)approve("spam")["ok"]&&last==Root+"/msg/modify"&&spam&&changes==5,"Reviewed Spam applies the expected labels");
        deny(()=>approve("spam"),"Spam approval cannot be replayed");
        handle=Str(list("spamList"),"handle");review("unspam");
        check((bool)approve("unspam")["ok"]&&!spam&&changes==6&&token=="one","Reviewed undo returns selected message to Inbox");
        check(Sender(Parse("{\"payload\":{\"headers\":[{\"name\":\"From\",\"value\":\"Synthetic <sender@example.org>\"}]}}"))=="sender@example.org","Sender rules use a parsed address");
        try{
            handle=Str(list("inbox"),"handle");destination="Spam";
            deny(()=>approve("senderRule"),"Sender suggestion requires a fresh review");
            review("senderRule");destination="Trash";
            var saved=approve("senderRule");
            check((bool)saved["ok"]&&Str(saved,"rule")=="Spam"&&changes==6,"Reviewed sender suggestion uses frozen destination and makes no external write");
            var reopened=new SenderRules(rulesPath);
            check(reopened.Get("one","SENDER@example.org")=="Spam"&&reopened.Get("two","sender@example.org")=="",
                "Protected sender file survives reopening and isolates accounts");
            check(!Encoding.ASCII.GetString(System.IO.File.ReadAllBytes(rulesPath)).Contains("sender@example.org"),
                "Stored rule is protected");
            review("senderRule");
            check(reopened.Change("one","sender@example.org","Spam",""),"Separate local change succeeds");
            check(!(bool)approve("senderRule")["ok"]&&reopened.Get("one","sender@example.org")=="","Stale rule review rejected");
        }finally{
            foreach(var suffix in new[]{"",".previous",".lock"})System.IO.File.Delete(rulesPath+suffix);
            if(System.IO.Directory.Exists(temp))System.IO.Directory.Delete(temp);
        }
        deny(()=>review("delete"),"No permanent deletion");
        grant="gmailReadSend";run("mailAccess","");
        reply=Str(list("inbox"),"handle");
        deny(()=>review("send"),"Threaded reply requires matching subject");
        subject="Synthetic";
        file="report.pdf";bytes=Enc("wrong file");
        deny(()=>review("send"),"Invalid PDF attachment blocked");
        bytes=Enc("%PDF-1.4\n%%EOF");
        review("send");
        changed=true;
        deny(()=>approve("send"),"Changed parent rejects reviewed reply");
        check(changes==6,"No send after parent changes");
        changed=false;
        review("send");reply="";
        check((bool)approve("send")["ok"]&&submittedThread=="thread-demo"&&token=="one"&&
            raw.Contains("In-Reply-To: <test@example.org>")&&raw.Contains("Content-Type: application/pdf")&&
            raw.Contains(bytes)&&changes==7,"Threaded reply uses frozen MIME and PDF bytes");
        review("send");
        run("logout","");deny(()=>approve("send"),"Logout drops pending send");
    }
}

