using System;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using D=System.Collections.Generic.Dictionary<string,object>;

class ImageProvider:Mcp {
    internal const string Model="@cf/black-forest-labs/flux-1-schnell";
    internal static Provider credential;
    static int attempts;
    static DateTime next;
    internal static string State{
        get{return credential==null?"unconfigured":attempts>=2?"session limit reached":"configured, "+(2-attempts)+" attempts left";}
    }
    internal static string Endpoint(string account){
        if(!Regex.IsMatch(account??"", @"\A[a-fA-F0-9]{32}\z"))throw new FormatException();
        return "https://api.cloudflare.com/client/v4/accounts/"+account+"/ai/run/"+Model;
    }
    internal static void Clear(){
        if(credential!=null)credential.Forget();
        credential=null;attempts=0;next=default(DateTime);
    }
    static D Send(Provider target,string prompt){
        var req=(HttpWebRequest)WebRequest.Create(target.url);
        req.Method="POST";
        req.ContentType="application/json";
        req.AllowAutoRedirect=false;
        req.Timeout=req.ReadWriteTimeout=30000;
        req.Headers["Authorization"]="Bearer "+target.Credential();
        var bytes=Encoding.UTF8.GetBytes(Json(new {prompt,steps=4}));
        req.ContentLength=bytes.Length;
        using(var stream=req.GetRequestStream())stream.Write(bytes,0,bytes.Length);
        using(var response=req.GetResponse())return Parse(Read(response.GetResponseStream()));
    }
    internal static object Generate(string prompt,Func<bool> approve,Func<Provider,string,D> send=null){
        if(credential==null)return new {message="Image generation needs Cloudflare setup in Start Private AI."};
        if(prompt.Length<1||prompt.Length>1000||prompt.IndexOf('\0')>=0)return new {message="Enter an image prompt of 1 to 1,000 characters."};
        if(attempts>=2||DateTime.UtcNow<next)return new {message="Image limit reached or cooling down. No request was sent."};
        if(!approve())return new {message="Image request declined or expired."};
        attempts++;
        next=DateTime.UtcNow.AddMinutes(1);
        try{
            var response=(send??Send)(credential,prompt);
            var result=response.ContainsKey("result")?response["result"] as D:null;
            if(!response.ContainsKey("success")||!Object.Equals(response["success"],true)||result==null)throw new FormatException();
            var image=Str(result,"image");
            if(image.Length>500000)throw new FormatException();
            var bytes=Convert.FromBase64String(image);
            if(bytes.Length<4||bytes[0]!=255||bytes[1]!=216||bytes[2]!=255||bytes[bytes.Length-2]!=255||bytes[bytes.Length-1]!=217)
                throw new FormatException();
            return new {image=Convert.ToBase64String(bytes),message="Cloudflare returned a JPEG preview."};
        }catch(WebException error){
            using(var response=error.Response as HttpWebResponse){
                if(response!=null){
                    int code=(int)response.StatusCode;
                    if(code==429||code==401||code==403)attempts=2;
                }
            }
            return new {message="Image request failed or was limited. Check the free allowance and token. No automatic retry."};
        }catch{return new {message="No supported image received. No automatic retry."};}
    }
    internal static void Test(){
        Action<bool,string> check=(ok,label)=>{
            if(!ok)throw new InvalidOperationException(label);
            Console.WriteLine("PASS "+label);
        };
        int sent=0;
        Func<Provider,string,D> response=(p,q)=>{
            sent++;
            if(q=="invalid")return new D{{"success",true},{"result",new D{{"image",Convert.ToBase64String(Encoding.ASCII.GetBytes("not JPEG"))}}}};
            using(var image=new System.Drawing.Bitmap(1,1))
            using(var buffer=new System.IO.MemoryStream()){
                image.Save(buffer,System.Drawing.Imaging.ImageFormat.Jpeg);
                return new D{{"success",true},{"result",new D{{"image",Convert.ToBase64String(buffer.ToArray())}}}};
            }
        };
        Clear();
        try{
            Generate("draft",()=>true,response);
            check(sent==0,"Image generation off without configuration");
            credential=new Provider{url=Endpoint(new string('a',32))};
            Generate("draft",()=>false,response);
            Generate(new string('a',1001),()=>true,response);
            check(sent==0,"No image transmission without approval and valid input");
            check(Parse(Json(Generate("draft",()=>true,response))).ContainsKey("image")&&sent==1,"Synthetic JPEG accepted");
            Generate("draft",()=>true,response);
            check(sent==1,"Image requests enforce cooldown");
            next=DateTime.MinValue;
            check(!Parse(Json(Generate("invalid",()=>true,response))).ContainsKey("image")&&sent==2,"Reject non-image response");
            next=DateTime.MinValue;
            Generate("draft",()=>true,response);
            check(sent==2,"Image attempt limit enforced");
        }finally{Clear();}
    }
}
