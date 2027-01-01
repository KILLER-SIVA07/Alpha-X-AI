using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;
using D=System.Collections.Generic.Dictionary<string,object>;

partial class GmailActions:Mcp {
    const string Root=Connections.Gmail+"messages";
    static void Need(bool ok){if(!ok)throw new InvalidOperationException();}
    class Row {
        internal Connections.Account account;
        internal string id,history,summary,labels,thread,messageId,subject,sender;
        internal string folder;
        internal DateTime expiry;
    }
    class Ticket {
        internal string key,op,raw,hash,details,ruleBefore,ruleAfter;
        internal Connections.Account account;
        internal Row row;
        internal DateTime expiry;
    }
    readonly Dictionary<string,Row> rows=new Dictionary<string,Row>();
    internal SenderRules senderRules=new SenderRules(Path.Combine(Desk.ProjectRoot,".desk-local","sender-rules.dpapi"));
    Ticket pending;
    internal void Cancel(){pending=null;}
    internal void Clear(){Cancel();rows.Clear();}
    internal Func<string,string,string,D> post=Post;
    internal Action<string> reserve=Reserve;
    static void Reserve(string hash){
        ReserveIn(Path.Combine(Desk.ProjectRoot,".desk-local","mail-attempts"),hash);
    }
    static void ReserveIn(string dir,string hash){
        Directory.CreateDirectory(dir);
        using(var f=new FileStream(Path.Combine(dir,hash),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            f.WriteByte(1);f.Flush(true);
        }
    }
    static D Post(string url,string token,string json){
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.AllowAutoRedirect=false;req.AllowWriteStreamBuffering=false;req.KeepAlive=false;
        req.Timeout=req.ReadWriteTimeout=20000;
        req.Headers["Authorization"]="Bearer "+token;
        req.Method="POST";req.ContentType="application/json";
        byte[] data=Encoding.UTF8.GetBytes(json);
        req.ContentLength=data.Length;
        using(var s=req.GetRequestStream())s.Write(data,0,data.Length);
        using(var r=(HttpWebResponse)req.GetResponse()){
            Need(r.StatusCode==HttpStatusCode.OK);
            var response=Parse(Read(r.GetResponseStream()));
            Need(!response.ContainsKey("error"));
            return response;
        }
    }
    static string Hash(byte[] data){
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(data)).Replace("-","");
    }
    static readonly UTF8Encoding Utf=new UTF8Encoding(false,true);
    static string Enc(string s){return Convert.ToBase64String(Utf.GetBytes(s));}
    static string Address(string address){
        Need(address.Length<=254&&Regex.IsMatch(address,@"\A[A-Za-z0-9_+%-]+(?:\.[A-Za-z0-9_+%-]+)*@[a-zA-Z0-9-]+(?:\.[a-zA-Z0-9-]+)+\z"));
        return address;
    }
    static string Part(string type,byte[] bytes){
        return "Content-Type: "+type+"\r\nContent-Transfer-Encoding: base64\r\n\r\n"+Convert.ToBase64String(bytes,Base64FormattingOptions.InsertLineBreaks)+"\r\n";
    }
    static void Compose(Ticket t,D d){
        string from=Address(t.account.subject),to=Address(Str(d,"to")),subject=Str(d,"subject"),body=Str(d,"body");
        Need(!String.IsNullOrWhiteSpace(subject)&&subject.Length<=150&&!Regex.IsMatch(subject,@"[\p{Cc}\p{Cf}]"));
        Need(!String.IsNullOrWhiteSpace(body)&&body.Length<=12000&&!Regex.IsMatch(body,@"[\x00-\x08\x0B-\x1F\x7F\u202A-\u202E\u2066-\u2069]"));
        string file=Str(d,"filename"),attachment=Str(d,"attachment");
        string mime="From: "+from+"\r\nTo: "+to+"\r\nSubject: ";
        // Fold only between complete UTF-8 encoded words.
        for(int i=0;i<subject.Length;){
            int n=Math.Min(14,subject.Length-i);
            if(Char.IsHighSurrogate(subject[i+n-1]))n--;
            Need(n>0);
            mime+=(i==0?"":"\r\n ")+"=?UTF-8?B?"+Enc(subject.Substring(i,n))+"?=";
            i+=n;
        }
        mime+="\r\nMIME-Version: 1.0\r\n";
        if(t.row!=null){
            Need(subject==t.row.subject);
            mime+="In-Reply-To: "+t.row.messageId+"\r\nReferences: "+t.row.messageId+"\r\n";
        }
        var text=Part("text/plain; charset=UTF-8",Utf.GetBytes(body.Replace("\n","\r\n")));
        var fileInfo="None";
        if(file!=""||attachment!=""){
            Need(Regex.IsMatch(file,@"\A[A-Za-z0-9_-][A-Za-z0-9_ .-]{0,70}\.(txt|png|jpg|jpeg|pdf)\z",RegexOptions.IgnoreCase));
            byte[] bytes=Convert.FromBase64String(attachment);
            Need(bytes.Length>0&&bytes.Length<=300000&&attachment==Convert.ToBase64String(bytes));
            string type=file.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)?"text/plain":
                file.EndsWith(".png",StringComparison.OrdinalIgnoreCase)?"image/png":
                file.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)?"application/pdf":"image/jpeg";
            if(type=="text/plain")Need(bytes.Length<=12000&&!Utf.GetString(bytes).Contains("\0"));
            else if(type=="image/png")Need(bytes.Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}));
            else if(type=="application/pdf")Need(bytes.Take(5).SequenceEqual(Encoding.ASCII.GetBytes("%PDF-")));
            else Need(bytes.Length>3&&bytes[0]==255&&bytes[1]==216&&bytes[2]==255);
            var boundary="alpha_"+Connections.RandomValue();
            mime+="Content-Type: multipart/mixed; boundary=\""+boundary+"\"\r\n\r\n--"+boundary+"\r\n"+text+
                "--"+boundary+"\r\nContent-Disposition: attachment; filename=\""+file+"\"\r\n"+Part(type,bytes)+"--"+boundary+"--\r\n";
            fileInfo=file+" ("+type+", "+bytes.Length+" bytes) SHA-256 "+Hash(bytes);
        }else mime+=text;
        t.raw=Enc(mime).TrimEnd('=').Replace('+','-').Replace('/','_');
        var fingerprint=new[]{from.ToLowerInvariant(),to.ToLowerInvariant(),subject,body,file,attachment};
        if(t.row!=null)fingerprint=fingerprint.Concat(new[]{t.row.thread,t.row.messageId}).ToArray();
        t.hash=Hash(Utf.GetBytes(Json(fingerprint)));
        t.details="From: "+from+"\nTo: "+to+"\nSubject: "+subject+
            (t.row==null?"":"\nReply in thread "+t.row.thread+"\nOriginal "+t.row.summary)+
            "\nAttachment: "+fileInfo+"\n\n"+body;
    }
    static object[] Items(D d,string key){return d.ContainsKey(key)?(object[])d[key]:new object[0];}
    static bool Label(D d,string label){return Items(d,"labelIds").Contains(label);}
    static string Labels(D message){return Json(Items(message,"labelIds").Cast<string>().OrderBy(l=>l,StringComparer.Ordinal).ToArray());}
    const string Metadata="?format=metadata&metadataHeaders=From&metadataHeaders=Subject&metadataHeaders=Date&metadataHeaders=Message-ID&fields=id,threadId,historyId,labelIds,payload(headers)";
    static string Header(D item,string name){
        var matches=Items((D)item["payload"],"headers").Cast<D>()
            .Where(h=>String.Equals(Str(h,"name"),name,StringComparison.OrdinalIgnoreCase)).ToArray();
        return matches.Length==1?Str(matches[0],"value"):"";
    }
    static string Summary(D item){
        var headers=Items((D)item["payload"],"headers").Cast<D>();
        return String.Join("\n",headers.Where(h=>new[]{"from","subject","date"}.Contains(Str(h,"name").ToLowerInvariant())).Select(h=>
            Str(h,"name")+": "+Regex.Replace(Str(h,"value"),@"[\p{Cc}\p{Cf}]"," ")));
    }
    static D Advice(D item){
        var header=Items((D)item["payload"],"headers").Cast<D>().FirstOrDefault(h=>String.Equals(Str(h,"name"),"subject",StringComparison.OrdinalIgnoreCase));
        var subject=header==null?"":Regex.Replace(Str(header,"value"),@"[\p{Cc}\p{Cf}]"," ").Trim();
        var urgent=Regex.IsMatch(subject,@"\b(urgent|deadline|due today|action required|asap)\b",RegexOptions.IgnoreCase);
        var question=Regex.IsMatch(subject,@"\?|\b(confirm|please reply|response requested|rsvp)\b",RegexOptions.IgnoreCase);
        var reason=Label(item,"IMPORTANT")?"Gmail marked important.":urgent?"The subject suggests a deadline.":"Importance undecided.";
        var suggestion=question?"Check the request and decide whether to reply.":urgent?"Verify the deadline with the sender.":"Review the sender and subject first.";
        var draft=question?"Thanks for your message. Could you confirm what you need from me and by when?":
            urgent?"Thanks for flagging this. Could you confirm the deadline and the most important next step?":"Thanks for getting in touch. I’ve received your message.";
        return new D{{"hint",reason+" "+suggestion},{"subject",subject.Length>0&&subject.Length<=146?"Re: "+subject:""},{"draft",draft}};
    }
    static string Sender(D item){
        var headers=Items((D)item["payload"],"headers").Cast<D>()
            .Where(h=>String.Equals(Str(h,"name"),"From",StringComparison.OrdinalIgnoreCase)).ToArray();
        if(headers.Length!=1)return "";
        try{return Address(new System.Net.Mail.MailAddress(Str(headers[0],"value")).Address);}
        catch(FormatException){return "";}
        catch(InvalidOperationException){return "";}
        catch(ArgumentException){return "";}
    }
    static string Plain(D part,int depth){
        if(depth>6||Str(part,"filename")!="")return null;
        if(Str(part,"mimeType")=="text/plain"){
            string data=Str((D)part["body"],"data").Replace('-','+').Replace('_','/');
            if(data.Length==0||data.Length>64000)return null;
            return Utf.GetString(Convert.FromBase64String(data.PadRight((data.Length+3)/4*4,'=')));
        }
        if(Str(part,"mimeType").StartsWith("multipart/"))
            foreach(D child in Items(part,"parts")){
                string s=Plain(child,depth+1);
                if(s!=null)return s;
            }
        return null;
    }
    static string FolderFor(string op){
        switch(op){
            case "inbox":case "trash":case "spam":return "INBOX";
            case "bin":case "restore":return "TRASH";
            case "spamList":case "unspam":return "SPAM";
            default:return null;
        }
    }
    object List(Connections c,Connections.Account a,string folder){
        rows.Clear();
        var token=a.Open();
        var page=c.send(Root+"?labelIds="+folder+"&includeSpamTrash="+(folder=="INBOX"?"false":"true")+"&maxResults=5&fields=messages(id)",token,null);
        var result=new List<object>();
        foreach(D entry in Items(page,"messages").Take(5)){
            string id=Str(entry,"id");
            Need(Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{1,128}\z"));
            var item=c.send(Root+"/"+id+Metadata,a.Open(),null);
            Need(Str(item,"id")==id&&Label(item,folder)&&(folder=="TRASH")==Label(item,"TRASH")&&(folder=="SPAM")==Label(item,"SPAM"));
            string summary=Summary(item);
            var handle=Connections.RandomValue();
            var row=new Row{account=a,id=id,history=Str(item,"historyId"),summary=summary,labels=Labels(item),
                folder=folder,expiry=DateTime.UtcNow.AddMinutes(10),thread=Str(item,"threadId"),
                messageId=Header(item,"Message-ID"),subject=Header(item,"Subject"),sender=Sender(item)};
            rows.Add(handle,row);
            string rule="";
            bool rulesAvailable=folder=="INBOX"&&a.trash&&row.sender!=""&&!String.IsNullOrEmpty(a.googleSub);
            if(rulesAvailable){
                try{rule=senderRules.Get(a.googleSub,row.sender);}
                catch(IOException){rulesAvailable=false;}
                catch(InvalidDataException){rulesAvailable=false;}
                catch(CryptographicException){rulesAvailable=false;}
                catch(UnauthorizedAccessException){rulesAvailable=false;}
                catch(ArgumentException){rulesAvailable=false;}
            }
            result.Add(new {handle,summary,folder,sender=row.sender,rule,rulesAvailable,
                replySubject=CanReply(row)?row.subject:"",advice=folder=="INBOX"?Advice(item):null});
        }
        return new {rows=result};
    }
    static bool CanReply(Row row){
        return row.folder=="INBOX"&&Regex.IsMatch(row.thread,@"\A[A-Za-z0-9_-]{1,128}\z")&&
            Regex.IsMatch(row.messageId,@"\A<[A-Za-z0-9.!#$%&'*+\-/=?^_\x60{|}~]+@[A-Za-z0-9.-]+>\z")&&
            row.messageId.Length<=254&&!String.IsNullOrWhiteSpace(row.subject)&&row.subject.Length<=150&&
            !Regex.IsMatch(row.subject,@"[\p{Cc}\p{Cf}]");
    }
    internal object Handle(Connections c,int id,D d,bool enabled,Func<bool> signed){
        var a=c.accounts[id];
        Need(a.service=="gmail"&&a.expires>DateTime.UtcNow);
        string action=Str(d,"action"),op=Str(d,"operation");
        if(action=="mailCancel"){
            if(pending!=null&&pending.key==Str(d,"review"))Cancel();
            return new {cancelled=true};
        }
        string folder=FolderFor(op);
        bool list=op=="inbox"||op=="bin"||op=="spamList";
        Need(op=="inbox"||enabled&&(op=="send"&&a.compose||op=="body"&&a.body||a.trash&&(folder!=null||op=="senderRule")));
        if(action=="mailReview"){
            Cancel();
            var t=new Ticket{account=a,op=op,key=Connections.RandomValue(),expiry=DateTime.UtcNow.AddMinutes(2)};
            if(op=="send"){
                string reply=Str(d,"reply");
                if(reply!=""){
                    var row=rows[reply];
                    Need(row.account==a&&row.expiry>DateTime.UtcNow&&CanReply(row));
                    t.row=row;
                }
                Compose(t,d);
            }
            else if(op=="senderRule"){
                var row=rows[Str(d,"handle")];
                Need(row.account==a&&row.folder=="INBOX"&&row.expiry>DateTime.UtcNow&&row.sender!=""&&!String.IsNullOrEmpty(a.googleSub));
                t.row=row;
                t.ruleAfter=Str(d,"destination");
                Need(t.ruleAfter=="Trash"||t.ruleAfter=="Spam"||t.ruleAfter=="remove");
                if(t.ruleAfter=="remove")t.ruleAfter="";
                t.ruleBefore=senderRules.Get(a.googleSub,row.sender);
                t.details="Mailbox: "+a.label+"\nFrom address: "+row.sender+"\n"+
                    (t.ruleAfter==""?"Remove this sender suggestion.":"Suggest "+t.ruleAfter+" next time this address appears.")+
                    "\nThis only changes your local suggestions. No mail will move.";
            }else{
                t.details="Mailbox: "+a.label+"\n";
                if(list)t.details+="Read up to five "+folder+" message headers.";
                else{
                    var row=rows[Str(d,"handle")];
                    Need(row.account==a&&row.expiry>DateTime.UtcNow&&(op=="body"||row.folder==folder));
                    t.row=row;
                    string effect=op=="body"?"Read full message to display plain text. Gmail may include inline files.":
                        op=="spam"?"Move this message from Inbox to Spam. Gmail retention applies.":
                        op=="unspam"?"Remove the Spam label and return this message to Inbox.":
                        op=="trash"?"Move to Trash (Gmail retention applies)":"Remove from Trash";
                    t.details+=effect+
                        "\nMessage "+row.id+"\n"+row.summary;
                }
            }
            pending=t;
            return new {review=t.key,details=t.details};
        }
        var ticket=pending;
        Need(action=="mailApprove"&&ticket!=null&&ticket.account==a&&ticket.op==op&&ticket.key==Str(d,"review"));
        Cancel();
        Need(ticket.expiry>DateTime.UtcNow&&signed());
        if(list)return List(c,a,folder);
        if(op=="senderRule"){
            Need(ticket.row.expiry>DateTime.UtcNow);
            bool saved=senderRules.Change(a.googleSub,ticket.row.sender,ticket.ruleBefore,ticket.ruleAfter);
            return new {ok=saved,sender=ticket.row.sender,rule=ticket.ruleAfter,
                message=saved?"Local sender suggestion updated.":"This sender rule changed. Refresh the Inbox and review again."};
        }
        if(op=="send"){
            if(ticket.row!=null){
                var parent=ticket.row;
                Need(parent.expiry>DateTime.UtcNow);
                var latest=c.send(Root+"/"+parent.id+Metadata,a.Open(),null);
                Need(Str(latest,"id")==parent.id&&Str(latest,"threadId")==parent.thread&&
                    Header(latest,"Message-ID")==parent.messageId&&Header(latest,"Subject")==parent.subject&&
                    Summary(latest)==parent.summary&&Labels(latest)==parent.labels&&
                    (parent.history==""||Str(latest,"historyId")==parent.history));
                Need(ticket.expiry>DateTime.UtcNow&&signed());
            }
            try{reserve(ticket.hash);}catch{return new {ok=false,message="Duplicate or reservation unavailable. Nothing submitted this time. Check Sent before proceeding."};}
            try{
                var payload=new D{{"raw",ticket.raw}};
                if(ticket.row!=null)payload["threadId"]=ticket.row.thread;
                var sent=post(Root+"/send",a.Open(),Json(payload));
                Need(!String.IsNullOrWhiteSpace(Str(sent,"id")));
                return new {ok=true,message="Gmail accepted the message. Delivery is unverified."};
            }catch(Exception ex){a.CheckFailure(ex);return new {ok=false,reconnect=!a.Usable,message="Send outcome unknown. Check Sent. Do not resend."};}
        }
        var target=ticket.row;
        Need(target.expiry>DateTime.UtcNow);
        var path=Root+"/"+target.id;
        var current=c.send(path+(op=="body"?"?format=full&fields=id,historyId,labelIds,payload":Metadata),a.Open(),null);
        Need(Str(current,"id")==target.id&&Labels(current)==target.labels&&Summary(current)==target.summary);
        Need(target.history==""||Str(current,"historyId")==target.history);
        if(op=="body")return new {text=Plain((D)current["payload"],0)??"No supported inline plain text."};
        Need(ticket.expiry>DateTime.UtcNow&&signed());
        rows.Clear();
        try{
            if(op=="spam"||op=="unspam"){
                bool marking=op=="spam";
                var reply=post(path+"/modify",a.Open(),Json(new{
                    addLabelIds=new[]{marking?"SPAM":"INBOX"},
                    removeLabelIds=new[]{marking?"INBOX":"SPAM"}
                }));
                Need(Str(reply,"id")==target.id&&Label(reply,"SPAM")==marking&&Label(reply,"INBOX")!=marking);
                return new {ok=true,message=marking?"Moved to Spam. Review Spam headers to return it to Inbox.":"Returned to Inbox."};
            }
            var result=post(path+(op=="trash"?"/trash":"/untrash"),a.Open(),null);
            Need(Str(result,"id")==target.id&&result.ContainsKey("labelIds")&&Label(result,"TRASH")== (op=="trash"));
            return new {ok=true,message=op=="trash"?"Moved to Trash. Review Trash to restore.":"Removed from Trash. Check Gmail for its current folder."};
        }catch(Exception ex){a.CheckFailure(ex);return new {ok=false,reconnect=!a.Usable,message="Change unconfirmed. Check Gmail before another action."};}
    }
}
