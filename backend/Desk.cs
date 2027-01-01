using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Xml.Linq;
using System.Diagnostics;
using D=System.Collections.Generic.Dictionary<string,object>;

partial class Desk:Providers {
    const string Base="http://localhost:8732/";
    internal static string ProjectRoot{get{return ProjectPaths.Root;}}
    static class ProjectPaths {
        internal static readonly string Root=LocateProjectRoot();
    }
    static string LocateProjectRoot(){
        var binaryDirectory=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        var backendDirectory=binaryDirectory.Parent;
        return binaryDirectory.Name.Equals("bin",StringComparison.OrdinalIgnoreCase)&&
            backendDirectory!=null&&backendDirectory.Name.Equals("backend",StringComparison.OrdinalIgnoreCase)&&
            backendDirectory.Parent!=null?backendDirectory.Parent.FullName:binaryDirectory.FullName;
    }
    static readonly string[][] feeds={
        new[]{"https://feeds.bbci.co.uk/news/rss.xml","bbc.com","General news","BBC News"},
        new[]{"https://feeds.bbci.co.uk/news/technology/rss.xml","bbc.com","Technology","BBC Technology"},
        new[]{"https://public.govdelivery.com/topics/USNIHNIDCR_4/feed.rss","nih.gov","Health & life","NIH NIDCR"},
        new[]{"https://www.nasa.gov/feed/","nasa.gov","Science","NASA"},
        new[]{"https://www.jpl.nasa.gov/feeds/news/","nasa.gov","Science","NASA JPL"}
    };
    sealed class FeedCache {
        internal string xml;
        internal DateTime retrieved;
    }
    sealed class NewsBrief {
        internal string text,checkedUtc;
        internal object[] sources;
        internal string[] failed,empty;
        internal Posts.Story[] eligible;
        internal object Open(Posts posts){
            return new {text,checkedUtc,sources,failed,empty,daily=posts.Prepare(eligible)};
        }
    }
    static readonly DailyNewsSchedule<NewsBrief> newsSchedule=new DailyNewsSchedule<NewsBrief>(
        Path.Combine(ProjectRoot,".desk-local","news-schedule.json"),()=>CollectNews());
    static readonly System.Collections.Generic.Dictionary<string,FeedCache> feedCache=
        new System.Collections.Generic.Dictionary<string,FeedCache>();
    internal static Posts.Story[] Feed(string xml,string host,string category){
        if(xml.IndexOf("<!DOCTYPE",StringComparison.OrdinalIgnoreCase)>=0)throw new FormatException();
        return XDocument.Parse(xml).Descendants("item").Select(i=>{
            DateTimeOffset dt;Uri u;
            string title=Regex.Replace((string)i.Element("title")??"",@"\s+"," ").Trim();
            if(title.Length==0 || title.Length>240 || !Uri.TryCreate((string)i.Element("link"),UriKind.Absolute,out u) ||
                u.Scheme!="https" || !u.IsDefaultPort || u.UserInfo!="" || u.AbsoluteUri.Length>600 ||
                !(u.Host==host || u.Host.EndsWith("."+host,StringComparison.Ordinal) || (host=="bbc.com" && u.Host.EndsWith(".bbc.co.uk",StringComparison.Ordinal))) ||
                !DateTimeOffset.TryParse((string)i.Element("pubDate"),out dt) ||
                dt>DateTimeOffset.UtcNow || dt<DateTimeOffset.UtcNow.AddDays(-14)) return null;
            return new Posts.Story{published=dt.UtcDateTime,title=title,url=u.AbsoluteUri,category=category,date=dt.UtcDateTime.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)};
        }).Where(i=>i!=null).OrderByDescending(i=>i.published).Take(2).ToArray();
    }
    public static string Stories(string xml,string host){
        return string.Join("\n\n",Feed(xml,host,"News").Select(i=>i.title+"\n"+host+" · "+i.Citation));
    }
    static string FetchFeed(string url){
        var r=(HttpWebRequest)WebRequest.Create(url);
        r.AllowAutoRedirect=false;r.Timeout=r.ReadWriteTimeout=9000;r.UserAgent="AlphaX/1.0";
        using(var res=r.GetResponse())return Read(res.GetResponseStream());
    }
    static object News(Func<string,string> fetch=null){
        return CollectNews(fetch).Open(gate.posts);
    }
    static NewsBrief CollectNews(Func<string,string> fetch=null){
        var items=new System.Collections.Generic.List<Posts.Story>();
        var failed=new System.Collections.Generic.List<string>();
        var empty=new System.Collections.Generic.List<string>();
        var seen=new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        var sources=new System.Collections.Generic.List<object>();
        var now=DateTime.UtcNow;
        foreach(var source in feeds){
            string url=source[0],host=source[1],category=source[2],publisher=source[3];
            try{
                FeedCache cached=null;
                if(fetch==null)lock(feedCache){feedCache.TryGetValue(url,out cached);}
                if(cached==null||now-cached.retrieved>=TimeSpan.FromHours(1)){
                    cached=new FeedCache{xml=(fetch??FetchFeed)(url),retrieved=DateTime.UtcNow};
                    if(fetch==null)lock(feedCache){feedCache[url]=cached;}
                }
                var batch=Feed(cached.xml,host,category);
                if(batch.Length==0)empty.Add(publisher);
                sources.Add(new {publisher,retrieved=cached.retrieved.ToString("u"),
                    state=batch.Length==0?"No eligible stories":batch.Any(item=>item.published>=now.AddHours(-48))?"Current":"Stale"});
                foreach(var item in batch){
                    item.publisher=publisher;
                    item.draftEligible=host=="nasa.gov"||host=="nih.gov";
                    if(seen.Add(item.url.Split('#')[0]))items.Add(item);
                }
            }catch{
                failed.Add(publisher);
                sources.Add(new {publisher,retrieved="",state="Unavailable"});
            }
        }
        var groups=items.GroupBy(i=>StoryKey(i.title)).ToArray();
        var draft=string.Join("\n\n",groups.Select(group=>string.Join("\n",group.Select(i=>i.publisher+" — "+i.title+
            (i.published<now.AddHours(-48)?" [Stale]":"")+"\n"+i.Citation))));
        var eligible=groups.Select(group=>group.Where(i=>i.draftEligible).OrderByDescending(i=>i.published).FirstOrDefault()).Where(i=>i!=null);
        return new NewsBrief{text=draft==""?"":"Recent headlines\n\n"+draft,eligible=eligible.ToArray(),
            checkedUtc=DateTime.UtcNow.ToString("u"),failed=failed.ToArray(),empty=empty.ToArray(),sources=sources.ToArray()};
    }
    internal static string StoryKey(string title){
        // Conservative grouping. Preserve names, word order and numbers.
        return Regex.Replace(title.Normalize(NormalizationForm.FormC).ToLowerInvariant(),@"[^\p{L}\p{M}\p{N}]+"," ").Trim();
    }
    public static string Extract(byte[] bytes) {
        if(bytes.Length>500000) throw new FormatException();
        string raw=Encoding.GetEncoding(28591).GetString(bytes);
        if(!raw.StartsWith("%PDF-")) {
            string plain=new UTF8Encoding(false,true).GetString(bytes);
            if(plain.Contains("\0")) throw new FormatException();
            return plain;
        }
        if(raw.Contains("/Encrypt")||raw.Contains("/Filter")) throw new FormatException();
        var b=new StringBuilder();
        foreach(Match m in Regex.Matches(raw,@"\(([^()\\\r\n]{1,2000})\)\s*Tj\b")) b.AppendLine(m.Groups[1].Value);
        if(b.Length==0) throw new FormatException();
        return b.ToString();
    }
    static bool audit;
    static object Route(D d) {
        var q=Str(d,"text").Trim();
        if(audit){
            if(Str(d,"mode")=="news") return new {text="Synthetic feed\n\nSpace experiment\nExample · 2030-01-01 UTC\nhttps://example.org/demo"};
            if(Str(d,"mode")=="wiki") return new {text="Synthetic lookup"};
        }
        switch(Str(d,"mode")) {
            case "chat":return Chat(q);
            case "calendar":return CalendarRequest(d);
            case "status":return new {names=Approved().Select(p=>p.name).ToArray(),ineligible=all.Length>0&&!Approved().Any(),consoleApproval=SessionAI.active,audit,imageReady=SessionAI.active&&ImageProvider.credential!=null,
                aiContext=true,dailySchedule=true,pairSeconds=Math.Max(0,(int)(pairExpiry-DateTime.UtcNow).TotalSeconds)};
            case "news":return News();
            case "newsSchedule":
                if(audit)return new {enabled=false,paused=false,time="09:00",lastDay="",phase="Audit mode",ready=false};
                switch(Str(d,"action")){
                    case "status":return newsSchedule.Status();
                    case "save":
                        if(!d.ContainsKey("enabled")||!(d["enabled"] is bool))throw new FormatException();
                        newsSchedule.Save((bool)d["enabled"],Str(d,"time"));
                        return newsSchedule.Status();
                    case "pause":
                        if(!d.ContainsKey("paused")||!(d["paused"] is bool))throw new FormatException();
                        newsSchedule.Pause((bool)d["paused"]);
                        return newsSchedule.Status();
                    case "latest":
                        var brief=newsSchedule.Latest;
                        return brief==null?new {text="",message="No scheduled result is available in this session."}:(object)brief.Open(gate.posts);
                    default:throw new FormatException();
                }
            case "image":
                if(!SessionAI.active||audit)throw new InvalidOperationException();
                return ImageProvider.Generate(q,()=>new SessionAI().Confirm(Str(d,"turn"),image:true));
            case "file":
                var s=Extract(Convert.FromBase64String(q)).Trim();
                if(s.Length==0) throw new FormatException();
                return new {text=s.Substring(0,Math.Min(s.Length,12000)),truncated=s.Length>12000};
            case "wiki":if(q.Length>0 && q.Length<=180) return Call(q,false); break;
            case "ai":
                if(q.Length<1||q.Length>17000)throw new FormatException();
                var history=Conversation(d.ContainsKey("history")?d["history"]:null);
                if(SessionAI.active&&!new SessionAI().Confirm(Str(d,"turn")))
                    return new {text="Console approval missing, declined or expired. Nothing sent."};
                return Ask(q,history:history);
        }
        throw new FormatException();
    }
    static int Main(string[] args) {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        try {
            if(args.Length==1&&args[0]=="mcp") Serve();
            else if(args.Length==1&&args[0]=="security-test")SecurityChecks();
            else if(args.Length==1&&args[0]=="hosting-test")TestHosting();
            else if(args.Length==1&&new[]{"calendar-migrate","calendar-restore","calendar-rollback"}.Contains(args[0]))Maintenance(args[0]);
            else if(args.Length==1 && args[0]=="connections") Connections.Run();
            else if(args.Length==1 && args[0]=="connection-test") ConnectionTests.Run();
            else if(args.Length==1 && args[0]=="agent-test") TestAgent();
            else if(args.Length==1 && args[0]=="post-test") Posts.Test();
            else if(args.Length==1 && args[0]=="session-test") SessionAI.Test();
            else if(args.Length==1 && args[0]=="mail-test") GmailActions.Test();
            else if(args.Contains("calendar-test")) TestCalendar();
            else if(args.Length==2 && args[0]=="calendar-fixture") CalendarFixture(args);
            else if(args.Contains("test")) Tests.Run();
            else {
                audit=args.Length==1&&args[0]=="audit";
                if(!args.SequenceEqual(new[]{"private"})){
                    Environment.SetEnvironmentVariable("ALPHA_LOGIN_CLIENT_SECRET",null);
                    Environment.SetEnvironmentVariable("DESK_GOOGLE_CLIENT_SECRET",null);
                    if(args.Length>0)Environment.SetEnvironmentVariable("DESK_PROVIDERS",null);
                }
                bool guided=args.SequenceEqual(new[]{"private-setup"});
                bool desktop=guided||args.SequenceEqual(new[]{"desktop"})||args.SequenceEqual(new[]{"desktop","no-browser"});
                if(args.Length==1 && args[0]=="session-ai"){
                    if(Console.IsInputRedirected||Console.IsOutputRedirected){
                        Console.Error.WriteLine("Private AI requires an interactive Windows console.");
                        return 1;
                    }
                    if(!new SessionAI().Setup())return 0;
                }
                else if(args.Length==1 && args[0]=="private")gate.Enable();
                else if(guided){
                    if(Console.IsInputRedirected||Console.IsOutputRedirected)throw new InvalidOperationException();
                    if(!new SessionAI().SetupAccounts(gate))return 0;
                }
                else if(!audit && !desktop){
                    if(args.Length!=0)throw new ArgumentException();
                    Load();
                }
                var listener=new System.Net.Sockets.TcpListener(IPAddress.Loopback,8732);
                listener.ExclusiveAddressUse=true;
                try { listener.Start(); }
                catch(System.Net.Sockets.SocketException){
                    Console.Error.WriteLine("Alpha X Personal AI could not start. Local port 8732 is busy or unavailable.");
                    Console.Error.WriteLine("Look for an existing Alpha X window. No program was stopped.");
                    return 2;
                }
                Console.WriteLine("Alpha X Personal AI running at "+Base);
                Console.WriteLine("Click Pair on this PC and enter the browser digits HERE when prompted. Never enter a key.");
                if(SessionAI.active){
                    Console.WriteLine("Use Chat to request AI. When idle press S for caps or Q to clear keys and stop.");
                    try{Process.Start(new ProcessStartInfo(Base){UseShellExecute=true});}
                    catch{Console.WriteLine("Open the local address above.");}
                }else if(desktop){
                    Console.WriteLine("Keep this window open. Return here and press ENTER to stop Alpha X Personal AI.");
                    if(!args.Contains("no-browser")){
                        try {Process.Start(new ProcessStartInfo(Base){UseShellExecute=true});}
                        catch {Console.WriteLine("Open the address above in your browser.");}
                    }
                    if(Console.IsInputRedirected){
                    var stop=new System.Threading.Thread(()=>{
                        Console.ReadLine();
                        listener.Stop();
                    });
                    stop.IsBackground=true;
                    stop.Start();
                    }
                }else Console.WriteLine("Ctrl+C to stop");
                using(var newsTimer=audit?null:new System.Threading.Timer(_=>newsSchedule.Tick(DateTime.Now),null,0,30000))
                try{
                    while(true){
                        if(paired!=null&&DateTime.UtcNow>=pairExpiry){paired=null;gate.Close();}
                        gate.Auth(null);
                        if(SessionAI.active||desktop&&!Console.IsInputRedirected){
                            if(SessionAI.active?SessionAI.Stop():Console.KeyAvailable&&Console.ReadKey(true).Key==ConsoleKey.Enter)break;
                        }
                        if(!listener.Pending()){System.Threading.Thread.Sleep(60);continue;}
                        var client=listener.AcceptTcpClient();
                        try {Http(client);} catch(IOException){} catch(System.Net.Sockets.SocketException){}
                    }
                }catch(ObjectDisposedException){if(!desktop)throw;}
                catch(InvalidOperationException){if(!desktop)throw;}
                catch(System.Net.Sockets.SocketException){if(!desktop)throw;}
                finally{listener.Stop();}
                Console.WriteLine("Alpha X Personal AI stopped.");
            }
            return 0;
        } catch(Exception e) {Console.Error.WriteLine(e.GetType().Name);return 1;}
        finally{gate.Close();gate.client.ClearClientSecrets();SessionAI.Clear();}
    }
}

