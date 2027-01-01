using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Linq;
partial class Desk {
    static string paired;
    // Public generation marker. Stale tabs cannot reuse a later session's ambient cookies.
    static string pageGeneration;
    static DateTime pairExpiry;
    static bool Paired(string cookie){
        if(paired==null||DateTime.UtcNow>=pairExpiry){paired=null;gate.Close();return false;}
        return cookie!=null&&cookie.Split(';').Count(p=>p.Trim()=="__Host-alphaLocal="+paired)==1;
    }
    static string Pair(string code,Func<string,bool> confirm){
        if(paired!=null||!System.Text.RegularExpressions.Regex.IsMatch(code,@"\A[0-9]{8}\z")||!confirm(code))
            throw new UnauthorizedAccessException();
        paired=Connections.RandomValue();
        pageGeneration=Guid.NewGuid().ToString("N");
        pairExpiry=DateTime.UtcNow.AddHours(1);
        return "Set-Cookie: __Host-alphaLocal="+paired+"; Max-Age=3600; Path=/; Secure; HttpOnly; SameSite=Strict\r\n";
    }
    static void ValidateLocal(string host,string origin,string mime){
        if(host!="localhost:8732"||origin!=Base.TrimEnd('/')||mime!="application/json")throw new FormatException();
    }
    public static string Headers(Stream s){
        var timer=System.Diagnostics.Stopwatch.StartNew();
        var b=new StringBuilder();
        while(b.Length<16384){
            int n=s.ReadByte();
            if(n<0||timer.ElapsedMilliseconds>5000||n>126||n==0) break;
            b.Append((char)n);
            if(n==10 && b.ToString().EndsWith("\r\n\r\n")) return b.ToString();
        }
        throw new IOException();
    }
    static void Http(TcpClient client){
        using(client){
            client.ReceiveTimeout=client.SendTimeout=5000;
            Exchange(client.GetStream());
        }
    }
    static void Exchange(Stream s){
            byte[] data;
            string sessionHeader="";
            string type="application/json",status="200 OK";
            try {
                var lines=Headers(s).Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries);
                var h=new System.Collections.Generic.Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                foreach(var line in lines.Skip(1)){
                    int k=line.IndexOf(':');
                    h.Add(line.Substring(0,k),line.Substring(k+1).Trim());
                }
                if(h["Host"]!="localhost:8732" || h.ContainsKey("Transfer-Encoding")) throw new FormatException();
                string cookie;
                h.TryGetValue("Cookie",out cookie);
                bool unlocked=Paired(cookie);
                if(lines[0]=="POST /api HTTP/1.1"){
                    ValidateLocal(h["Host"],h["Origin"],h["Content-Type"]);
                    int n=int.Parse(h["Content-Length"]);
                    if(n<1||n>(unlocked?700000:128)) throw new FormatException();
                    if(h.ContainsKey("Expect") && h["Expect"].Equals("100-continue",StringComparison.OrdinalIgnoreCase)){
                        var accept=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                        s.Write(accept,0,accept.Length);
                    }
                    var buf=new byte[n];
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    for(int offset=0;offset<n;){
                        int got=s.Read(buf,offset,n-offset);
                        if(got==0||timer.ElapsedMilliseconds>10000)throw new IOException();
                        offset+=got;
                    }
                    var request=Parse(strict.GetString(buf));
                    if(!unlocked){
                        if(Str(request,"mode")!="pair"||request.Count!=2||Console.IsInputRedirected||Console.IsOutputRedirected)throw new UnauthorizedAccessException();
                        sessionHeader=Pair(Str(request,"code"),code=>new SessionAI().Confirm(code,true));
                        data=Encoding.ASCII.GetBytes("{}");
                    }else{
                    if(!Paired(cookie)||!h.ContainsKey("X-Alpha-View")||h["X-Alpha-View"]!=pageGeneration)
                        throw new UnauthorizedAccessException();
                    if(Str(request,"mode")=="lock"){
                        paired=null;gate.Close();
                        sessionHeader="Set-Cookie: __Host-alphaLocal=; Max-Age=0; Path=/; Secure; HttpOnly; SameSite=Strict\r\n";
                        data=Encoding.ASCII.GetBytes("{}");
                    }else{
                    if(gate.authorize!=null && Str(request,"mode")!="accounts" && Str(request,"mode")!="status" && !gate.Auth(cookie))throw new UnauthorizedAccessException();
                    data=Encoding.UTF8.GetBytes(Json(Str(request,"mode")=="accounts"?
                        gate.Handle(request,cookie,out sessionHeader):Route(request)));
                    if(sessionHeader!="")pageGeneration=Guid.NewGuid().ToString("N");
                    }
                    }
                } else {
                    string file;
                    switch(lines[0]){
                        case "GET / HTTP/1.1":file=unlocked?"index.html":"pair.html";type="text/html";break;
                        case "GET /pair.js HTTP/1.1":file="pair.js";type="application/javascript";break;
                        case "GET /app.js HTTP/1.1":file="app.js";type="application/javascript";break;
                        case "GET /style.css HTTP/1.1":file="style.css";type="text/css";break;
                        default:throw new FormatException();
                    }
                    string dir=Path.Combine(ProjectRoot,"frontend");
                    string fixtures=Path.Combine(dir,"fixtures");
                    data=File.ReadAllBytes(Path.Combine(dir,file));
                    if(file=="index.html")data=strict.GetBytes(strict.GetString(data).Replace("ALPHA_VIEW_GENERATION",pageGeneration));
                    if(audit && file=="index.html")data=Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(data).Replace("<!-- audit-mail -->",File.ReadAllText(Path.Combine(fixtures,"mail-fixture.html"))));
                    if(audit && file=="app.js")data=Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(data).Replace("desk.plans.v1","desk.audit.plans")+"\n"+File.ReadAllText(Path.Combine(fixtures,"mail-fixture.js"))+"\n"+File.ReadAllText(Path.Combine(fixtures,"audit.js")));
                }
            } catch(Connections.MailError error){status="400 Bad Request";data=Encoding.UTF8.GetBytes(Json(new {mailError=error.code}));}
            catch(UnauthorizedAccessException){status="403 Forbidden";data=Encoding.ASCII.GetBytes("{}");}
            catch {status="400 Bad Request";data=Encoding.ASCII.GetBytes("{}");}
            byte[] head=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+"\r\nConnection: close\r\nReferrer-Policy: no-referrer\r\nCross-Origin-Resource-Policy: same-origin\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nContent-Security-Policy: default-src 'none'; img-src blob:; script-src 'self'; style-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'\r\nContent-Type: "+type+"; charset=utf-8\r\nContent-Length: "+data.Length+"\r\n\r\n");
            if(sessionHeader!=""&&status=="200 OK")head=Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(head).Replace("Connection: close",sessionHeader+"Connection: close"));
            s.Write(head,0,head.Length);s.Write(data,0,data.Length);
    }
}
