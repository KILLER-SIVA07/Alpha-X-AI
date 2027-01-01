using System;
using System.IO;
using System.Net;
using System.Diagnostics;
using System.Text;
using System.Web.Script.Serialization;
using D = System.Collections.Generic.Dictionary<string,object>;

class Mcp {
    public static string Json(object o) { return new JavaScriptSerializer().Serialize(o); }
    public static D Parse(string s) { return (D)new JavaScriptSerializer{RecursionLimit=32,MaxJsonLength=800000}.DeserializeObject(s); }
    internal static void Isolate(ProcessStartInfo info){
        info.EnvironmentVariables.Clear();
        foreach(string name in new[]{"SystemRoot","WINDIR","TEMP","TMP"}){
            var value=Environment.GetEnvironmentVariable(name);
            if(!String.IsNullOrEmpty(value))info.EnvironmentVariables[name]=value;
        }
    }
    public static string Str(D d,string k) { return d.ContainsKey(k) ? d[k] as string ?? "" : ""; }
    public static string Read(Stream stream) {
        using(var r=new StreamReader(stream,Encoding.UTF8)) {
            char[] b=new char[512000];
            int n=r.ReadBlock(b,0,b.Length);
            if(n==b.Length) throw new IOException();
            return new string(b,0,n);
        }
    }
    static object Lookup(string q) {
        string url="https://en.wikipedia.org/w/api.php?action=query&format=json&formatversion=2&generator=search&gsrlimit=1&gsrnamespace=0&prop=extracts&exintro=1&explaintext=1&exchars=1500&gsrsearch="+Uri.EscapeDataString(q);
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="DeskChat/1.0 (local personal assistant; Windows)";
        req.AllowAutoRedirect=false;
        req.Timeout=req.ReadWriteTimeout=12000;
        D data;
        using(var response=req.GetResponse()) data=Parse(Read(response.GetResponseStream()));
        if(data.ContainsKey("error")) throw new IOException();
        if(!data.ContainsKey("query")) return new {text="No Wikipedia result found."};
        var page=(D)((object[])((D)data["query"])["pages"])[0];
        return new {text=Str(page,"title")+"\n\n"+Str(page,"extract"),source="https://en.wikipedia.org/?curid="+Convert.ToInt64(page["pageid"])};
    }
    const string Tool="wikipedia_lookup";
    static object Error(object id,int code,string message) {
        return new {jsonrpc="2.0",id,error=new {code,message}};
    }
    public static string Handle(string line) {
        if(line==null||line.Length>8192)return Json(Error(null,-32600,"Invalid request"));
        D m;
        try {m=Parse(line);} catch {return Json(Error(null,-32700,"Parse error"));}
        if(m==null || Str(m,"jsonrpc")!="2.0" || Str(m,"method")=="") return Json(Error(null,-32600,"Invalid request"));
        if(!m.ContainsKey("id")) return null;
        object id=m["id"],result;
        if(!(id is int)&&(!(id is string)||((string)id).Length>80))return Json(Error(null,-32600,"Invalid request"));
        switch(Str(m,"method")) {
            case "initialize": result=new {protocolVersion="2024-11-05",capabilities=new {tools=new {}},serverInfo=new {name="desk-wiki",version="1.0"}};break;
            case "ping": result=new {};break;
            case "tools/list":
                result=new {tools=new[]{new {name=Tool,description="Search English Wikipedia for one public topic and read its introduction.",inputSchema=new {type="object",properties=new {query=new {type="string",minLength=1,maxLength=180}},required=new[]{"query"},additionalProperties=false}}}};break;
            case "tools/call":
                var p=m.ContainsKey("params")?m["params"] as D:null;
                var a=p!=null && p.ContainsKey("arguments")?p["arguments"] as D:null;
                string q=a==null?"":Str(a,"query").Trim();
                if(q.Length<1 || q.Length>180 || a.Count!=1 || p.Count!=2 || Str(p,"name")!=Tool ||
                    System.Text.RegularExpressions.Regex.IsMatch(q,@"[\p{Cc}\u202A-\u202E\u2066-\u2069]")) return Json(Error(id,-32602,"Expected wikipedia_lookup and one topic (1-180 characters)"));
                try {result=new {content=new[]{new {type="text",text=Json(Lookup(q))}}};}
                catch {result=new {isError=true,content=new[]{new {type="text",text="Wikipedia lookup unavailable. Try again later."}}};}
                break;
            default:return Json(Error(id,-32601,"Method not found"));
        }
        return Json(new {jsonrpc="2.0",id,result});
    }
    public static void Serve() {
        Console.InputEncoding=Console.OutputEncoding=new UTF8Encoding(false);
        string line;
        while((line=Console.ReadLine())!=null) {
            string answer=Handle(line);
            if(answer!=null) Console.WriteLine(answer);
        }
    }
    public static D Call(string query,bool discoveryOnly) {
        var info=new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,"mcp"){
            UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,
            StandardOutputEncoding=new UTF8Encoding(false),CreateNoWindow=true};
        Isolate(info);
        using(var proc=Process.Start(info)) {
            try {
                var input=new StreamWriter(proc.StandardInput.BaseStream,new UTF8Encoding(false)){AutoFlush=true};
                int expected=0;
                Func<object,D> rpc=request=>{
                    input.WriteLine(Json(request));
                    var read=proc.StandardOutput.ReadLineAsync();
                    if(!read.Wait(18000)) throw new TimeoutException();
                    var reply=Parse(read.Result);
                    if(Str(reply,"jsonrpc")!="2.0"||!Object.Equals(reply["id"],++expected)||reply.ContainsKey("error"))throw new IOException();
                    return (D)reply["result"];
                };
                var init=rpc(new {jsonrpc="2.0",id=1,method="initialize",@params=new {protocolVersion="2024-11-05",capabilities=new {},clientInfo=new {name="Desk",version="1"}}});
                if(Str(init,"protocolVersion")!="2024-11-05") throw new IOException();
                input.WriteLine(Json(new {jsonrpc="2.0",method="notifications/initialized"}));
                var list=rpc(new {jsonrpc="2.0",id=2,method="tools/list"});
                if(((object[])list["tools"]).Length!=1||Str((D)((object[])list["tools"])[0],"name")!=Tool) throw new IOException();
                if(discoveryOnly) return list;
                var result=rpc(new {jsonrpc="2.0",id=3,method="tools/call",@params=new {name=Tool,arguments=new {query}}});
                string text=Str((D)((object[])result["content"])[0],"text");
                if(result.ContainsKey("isError"))return new D{{"text","Wikipedia lookup unavailable."}};
                var data=Parse(text);
                string source=Str(data,"source");
                if(source!=""&&!System.Text.RegularExpressions.Regex.IsMatch(source,@"\Ahttps://en\.wikipedia\.org/\?curid=[0-9]+\z"))throw new IOException();
                return new D{{"text",Str(data,"text")},{"source",source}};
            } finally {proc.StandardInput.Close();if(!proc.WaitForExit(500)) proc.Kill();}
        }
    }
}

