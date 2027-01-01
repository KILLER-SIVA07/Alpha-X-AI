using System;
using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;
using D=System.Collections.Generic.Dictionary<string,object>;

sealed class InboxWatch:Mcp {
    internal Connections.Account account;
    internal Func<DateTime> clock=()=>DateTime.UtcNow;
    internal bool paused;
    string cursor,status="Off";
    DateTime due,lastChecked;
    int newCount;
    internal void Stop(){
        account=null;cursor=null;status="Off";newCount=0;lastChecked=default(DateTime);
    }
    internal void Start(Connections.Account mailbox){
        if(account==mailbox)return;
        Stop();account=mailbox;due=clock();status="Waiting for baseline";
    }
    static string Cursor(D data){
        string value=Str(data,"historyId");
        if(!Regex.IsMatch(value,@"\A[0-9]{1,32}\z"))throw new FormatException();
        return value;
    }
    static object[] Rows(D row,string name){
        return row.ContainsKey(name)?(object[])row[name]:new object[0];
    }
    internal object Check(Connections client,Connections.Account selected,bool tick){
        if(account!=selected)Stop();
        if(account!=null&&!account.Usable){
            Stop();status="Access unavailable. Renew or reconnect, then enable checks again.";
        }
        if(tick&&account!=null&&!paused&&clock()>=due){
            due=clock().AddMinutes(5);
            try{
                if(cursor==null){
                    cursor=Cursor(client.send(Connections.Gmail+"profile",account.Open(),null));
                    status="Baseline set. Checking for new arrivals from now.";
                }else{
                    var ids=new HashSet<string>(StringComparer.Ordinal);
                    string next="";
                    for(int page=0;page<3;page++){
                        string url=Connections.Gmail+"history?startHistoryId="+cursor+
                            "&labelId=INBOX&historyTypes=messageAdded&maxResults=100&fields=historyId,nextPageToken,history(messagesAdded(message(id)))";
                        if(next!="")url+="&pageToken="+Uri.EscapeDataString(next);
                        var result=client.send(url,account.Open(),null);
                        foreach(D entry in Rows(result,"history"))
                            foreach(D added in Rows(entry,"messagesAdded")){
                                string id=Str((D)added["message"],"id");
                                if(!Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{1,128}\z"))throw new FormatException();
                                ids.Add(id);
                            }
                        next=Str(result,"nextPageToken");
                        if(next==""){
                            cursor=Cursor(result);
                            newCount=ids.Count;
                            status=newCount==0?"No new Inbox arrivals in this check.":"New Inbox arrivals detected. Review inbox headers to see messages.";
                            break;
                        }
                    }
                    if(next!=""){Stop();status="History exceeded the local check limit. Review Gmail and enable checks again.";return Snapshot();}
                }
                lastChecked=clock();
            }catch(WebException ex){
                using(var response=ex.Response as HttpWebResponse){
                    int code=response==null?0:(int)response.StatusCode;
                    bool denied=false;
                    if(code==403){
                        try{denied=Connections.GmailPermissionDenied(Read(response.GetResponseStream()));}
                        catch(System.IO.IOException){}
                    }
                    if(code==401||denied||code==404){
                        if(code!=404)account.RejectAccess();
                        Stop();
                        status=code==404?"Gmail history expired. Review Gmail and enable checks again.":"Google rejected access. Renew or reconnect and enable checks again.";
                    }else{
                        if(code==429||code==403){
                            var retry=Providers.Retry(response.Headers["Retry-After"],clock());
                            if(retry>due)due=retry;
                        }
                        status="Check unavailable. Will wait until the next allowed check.";
                    }
                }
            }catch{status="History could not be verified. Will wait until the next allowed check.";}
        }
        return Snapshot();
    }
    object Snapshot(){
        return new {enabled=account!=null,paused,status,newCount,last=lastChecked==default(DateTime)?"":lastChecked.ToString("u")};
    }
    internal static void Test(){
        Action<bool,string> check=(ok,label)=>{
            if(!ok)throw new InvalidOperationException(label);
            Console.WriteLine("PASS "+label);
        };
        var client=new Connections();
        var first=new Connections.Account{service="gmail",subject="one",expires=DateTime.UtcNow.AddHours(1)};
        first.Seal("synthetic-one");
        var second=new Connections.Account{service="gmail",subject="two",expires=DateTime.UtcNow.AddHours(1)};
        second.Seal("synthetic-two");
        var now=DateTime.UtcNow;
        var watch=new InboxWatch{clock=()=>now};
        int calls=0;
        bool broken=false;
        client.send=(url,token,form)=>{
            calls++;
            if(token!="synthetic-one"||form!=null)throw new InvalidOperationException();
            if(url==Connections.Gmail+"profile")return new D{{"historyId","10"}};
            if(!url.Contains("startHistoryId=10"))throw new InvalidOperationException();
            if(!url.Contains("pageToken="))return Parse("{\"nextPageToken\":\"p\",\"history\":[{\"messagesAdded\":[{\"message\":{\"id\":\"a\"}}]}]}");
            if(broken)throw new FormatException();
            return Parse("{\"historyId\":\"11\",\"history\":[{\"messagesAdded\":[{\"message\":{\"id\":\"a\"}},{\"message\":{\"id\":\"b\"}}]}]}");
        };
        Func<Connections.Account,D> tick=mailbox=>Parse(Json(watch.Check(client,mailbox,true)));
        tick(first);
        check(calls==0,"Inbox checking off by default");
        watch.Start(first);
        var baseline=tick(first);
        check(calls==1&&(int)baseline["newCount"]==0,"Initial profile sets baseline without counting old mail");
        now=now.AddMinutes(4);tick(first);
        check(calls==1,"No checks before five minutes");
        now=now.AddMinutes(1);watch.paused=true;tick(first);
        check(calls==1,"Paused watcher sends no requests");
        watch.paused=false;broken=true;
        check((int)tick(first)["newCount"]==0&&calls==3,"Partial history does not report arrivals");
        broken=false;now=now.AddMinutes(5);
        check((int)tick(first)["newCount"]==2&&calls==5,"Retry from original cursor and deduplicate across pages");
        tick(first);
        check(calls==5,"Another tab cannot repeat a due check");
        check(!(bool)tick(second)["enabled"]&&calls==5,"Switching mailbox stops checks");
        watch.Start(first);first.RejectAccess();
        check(!(bool)tick(first)["enabled"]&&calls==5,"Expired access stops checks");
        first.Forget();second.Forget();
    }
}
