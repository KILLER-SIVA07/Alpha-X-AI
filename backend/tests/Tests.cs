using System;
using System.Net;
using System.Text;
using System.Threading;
class Tests:Providers {
    static void Check(bool ok,string name) {
        Console.WriteLine((ok?"PASS ":"FAIL ")+name);
        if(!ok) throw new Exception();
    }
    public static void Run(){
        Check(Call("",true).ContainsKey("tools"),"MCP stdio handshake and discovery");
        Check(Handle("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"send\"}}").Contains("-32602"),"Reject other tools");
        Check(Desk.Extract(Encoding.UTF8.GetBytes("Synthetic note"))=="Synthetic note","Text");
        Check(Desk.Extract(Encoding.ASCII.GetBytes("%PDF-1.4\nstream\nBT (Synthetic report) Tj ET\nendstream\n%%EOF")).Trim()=="Synthetic report","PDF stream fragment");
        bool failed=false;
        try {Desk.Extract(Encoding.ASCII.GetBytes("%PDF-1.7 /Filter"));}catch(FormatException){failed=true;}
        Check(failed,"Reject compressed PDF");
        string rss="<rss><channel><item><title>Test story</title><pubDate>"+DateTime.UtcNow.AddHours(-2).ToString("R")+"</pubDate><link>https://www.nasa.gov/test</link></item></channel></rss>";
        Check(Desk.Stories(rss,"nasa.gov").Contains("Test story") && Desk.Stories(rss,"bbc.com")=="","RSS dates and domain");
        var now=DateTime.UtcNow;
        Check(Retry("120",now)==now.AddSeconds(120),"Retry-After");
        Check(Json(Ask("test")).Contains("unconfigured"),"Offline default");
        var probe=new Provider();
        Check(PauseForFallback(probe,503,Json(new {error=new {code="service_unavailable"}}),"100")
            && probe.until>DateTime.UtcNow.AddSeconds(90) && probe.reason=="temporary outage","Explicit outage cooldown");
        Check(!PauseForFallback(probe,503,"{}",null)&&!PauseForFallback(probe,503,Json(new {error=new {code="service_unavailable",message="region blocked"}}),null),"Ambiguous or restricted outage stops routing");
        Check(PauseForFallback(probe,401,Json(new {error=new {code="invalid_api_key"}}),null)
            && probe.until==DateTime.MaxValue,"Invalid key disabled until restart");
        foreach(var reason in new[]{"policy","safety","regional restriction","access denied","insufficient_scope","account suspended"}){
            probe=new Provider();
            Check(!PauseForFallback(probe,401,Json(new {error=new {code="invalid_api_key",message=reason}}),null)
                && probe.until==DateTime.MinValue,"Stop on "+reason);
        }
        Check(!PauseForFallback(probe,401,"{}",null) && !PauseForFallback(probe,429,"{}",null) && !PauseForFallback(probe,401,"not JSON",null)
            && !PauseForFallback(probe,403,Json(new {error=new {code="insufficient_quota"}}),null)
            && !PauseForFallback(probe,429,Json(new {error=new {code="content_policy_violation"}}),null),"Reject ambiguous or restricted failures");
        var server=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);
        server.Start();
        try {
            string url="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port+"/";
            var worker=new Thread(()=>{
                for(int i=0;i<12;i++){
                    using(var c=server.AcceptTcpClient()){
                        var stream=c.GetStream();
                        var headers=Desk.Headers(stream);
                        if(headers.Contains("100-continue")){
                            var cont=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                            stream.Write(cont,0,cont.Length);
                        }
                        new System.IO.BinaryReader(stream).ReadBytes(int.Parse(System.Text.RegularExpressions.Regex.Match(headers,@"Content-Length: (\d+)").Groups[1].Value));
                        string body=i==0?"{\"error\":{\"code\":\"rate_limit_exceeded\"}}":i==2?"{\"error\":{\"code\":\"insufficient_quota\"}}":"{\"choices\":[{\"message\":{\"content\":\"success\"}}]}";
                        string header=i==0||i==2?"429 Limited\r\nRetry-After: 90":"200 OK";
                        if(i>=3 && i!=4 && i<8){
                            header="401 Unauthorized";
                            body=Json(new {error=new {code="expired_api_key",message=i==7?"access denied":"synthetic-private-detail"}});
                        }
                        if(i==8||i==10){
                            header="429 Too Many Requests\r\nRetry-After: 90";
                            body=i==8?
                                "{\"error\":{\"code\":429,\"status\":\"RESOURCE_EXHAUSTED\",\"details\":[{\"@type\":\"type.googleapis.com/google.rpc.RetryInfo\",\"retryDelay\":\"180.5s\"}]}}":
                                "{\"error\":{\"code\":\"rate_limit_exceeded\",\"type\":\"tokens\",\"message\":\"synthetic quota detail\"}}";
                        }
                        var bytes=Encoding.ASCII.GetBytes("HTTP/1.1 "+header+"\r\nContent-Length: "+body.Length+"\r\nConnection: close\r\n\r\n"+body);
                        stream.Write(bytes,0,bytes.Length);
                        Thread.Sleep(100);
                    }
                }
            });
            worker.IsBackground=true; worker.Start();
            all=new[]{new Provider{name="A",url=url,rpm=3,daily=5},new Provider{name="B",url=url,rpm=1,daily=2,fallbackApproved=true}};
            Check(Json(Ask("fixture")).Contains("success") && all[0].until>DateTime.UtcNow.AddSeconds(75),"HTTP 429 fallback");
            Check(Json(Ask("fixture",(p,b)=>"unexpected")).Contains("No AI"),"Cooldown and RPM");
            all[0].until=DateTime.MinValue;
            Check(Json(Ask("fixture")).Contains("No AI") && all[0].until==DateTime.MaxValue,"Hard quota pause");
            all[1].rpm=3;all[1].daily=1;
            Check(Json(Ask("fixture",(p,b)=>"unexpected")).Contains("No AI"),"Daily cap");
            Func<Provider[]> fixtures=()=>new[]{
                new Provider{name="First",url=url,rpm=5,daily=5},
                new Provider{name="Unapproved",url=url,rpm=5,daily=5},
                new Provider{name="Next",url=url,rpm=5,daily=5,fallbackApproved=true},
                new Provider{name="Last",url=url,rpm=5,daily=5,fallbackApproved=true}};
            all=fixtures();
            string reply=Json(Ask("synthetic"));
            Check(reply.Contains("Next") && reply.Contains("success") && all[1].calls.Count==0
                && all[0].until==DateTime.MaxValue,"401 uses only approved fallback");
            Check(Json(Ask("new prompt",(p,b)=>p.name)).Contains("Next") && all[0].calls.Count==1,"No repeated credential attempts");
            all=fixtures();
            reply=Json(Ask("synthetic"));
            Check(reply.Contains("No AI")&&!reply.Contains("synthetic-private-detail")&&all[3].calls.Count==0
                && all[0].calls.Count==1 && all[2].calls.Count==1,"Two attempts maximum and redacted failure");
            all=fixtures();
            Check(Json(Ask("synthetic")).Contains("No AI")&&all[2].calls.Count==0&&all[0].until==DateTime.MinValue,"Restricted 401 stops routing");
            all[0].until=DateTime.MaxValue;
            all[2].fallbackApproved=all[3].fallbackApproved=false;
            Check(Json(Ask("synthetic",(p,b)=>"unexpected")).Contains("No AI"),"No approved alternative");
            Provider gemini=new Provider{name="Gemini",url=Gemini,model="fixture",rpm=3,daily=4,maxTokens=51};
            Provider groq=new Provider{name="Groq",url=Groq,model="fixture",rpm=3,daily=4,maxTokens=61};
            all=new[]{gemini,groq};
            Check(!Eligible(gemini)&&!Eligible(groq),"Remote free-only confirmation required");
            gemini.freeOnlyConfirmed=groq.freeOnlyConfirmed=true;
            Check(!Eligible(gemini)&&!Eligible(groq),"No credential means unavailable");
            // In-memory non-secret sentinel for eligibility only. Never sent or persisted.
            gemini.key=groq.key="fixture";
            var seen=new System.Collections.Generic.List<string>();
            Func<Provider,string,string> local=(p,request)=>{
                var data=Parse(request);
                Check(Convert.ToInt32(data[p.url==Gemini?"max_tokens":"max_completion_tokens"])==p.maxTokens
                    && ((object[])data["messages"]).Length==2,"Bounded "+p.name+" payload");
                seen.Add(p.name);
                return Send(new Provider{url=url},request);
            };
            groq.fallbackApproved=true;
            var unapproved=new Provider{url=url,rpm=1,daily=1};
            all=new[]{gemini,unapproved,groq};
            reply=Json(Ask("fixture",local));
            Check(reply.Contains("Groq")&&reply.Contains("quota")&&gemini.until>DateTime.UtcNow.AddSeconds(175)
                &&unapproved.calls.Count==0,"Gemini numeric quota with RetryInfo to approved Groq");
            gemini.until=DateTime.MinValue;gemini.fallbackApproved=true;
            all=new[]{groq,gemini};
            reply=Json(Ask("fixture",local));
            Check(reply.Contains("Gemini")&&groq.until>DateTime.UtcNow.AddSeconds(80)&&!reply.Contains("synthetic quota detail")
                &&String.Join(",",seen)=="Gemini,Groq,Groq,Gemini","Groq 429 to approved Gemini, no raw error");
            gemini.daily=gemini.calls.Count;
            Check(Json(Ask("fixture",(p,b)=>"unexpected")).Contains("No AI"),"Exhausted fallback denied");
            gemini.daily=4;gemini.fallbackApproved=false;
            Check(Json(Ask("fixture",(p,b)=>"unexpected")).Contains("No AI"),"No implicit fallback during cooldown");
            Check(!PauseForFallback(gemini,429,"{\"error\":{\"status\":\"RESOURCE_EXHAUSTED\",\"message\":\"country blocked\"}}",null),"Restricted Gemini response stops");
            Check(PauseForFallback(gemini,429,"[{\"error\":{\"code\":429,\"status\":\"RESOURCE_EXHAUSTED\",\"details\":[{\"quotaDimensions\":{\"location\":\"global\"},\"quotaId\":\"GenerateRequestsPerDay\"}]}}]",null)
                && gemini.until>DateTime.UtcNow.AddHours(23),"Gemini daily quota in array with global dimension");
            Check(worker.Join(3000),"Loopback fixture completed");
        } finally {server.Stop();}
    }
}

