using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Web.Script.Serialization;

partial class Desk {
    static readonly byte[] magic=Encoding.ASCII.GetBytes("ALPHACAL1:");
    static byte[] Binding(){return Encoding.UTF8.GetBytes("AlphaX.Calendar.v1/"+Path.GetFileName(calendarPath));}
    static readonly UTF8Encoding strict=new UTF8Encoding(false,true);
    internal static bool Exists(string path){
        try{
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            return true;
        }catch(FileNotFoundException){return false;}catch(DirectoryNotFoundException){return false;}
    }
    internal static byte[] Bytes(string path){
        if(!Exists(path))throw new IOException();
        using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
            if(f.Length<1||f.Length>2000000)throw new InvalidDataException();
            byte[] data=new BinaryReader(f).ReadBytes((int)f.Length);
            if(data.Length!=f.Length)throw new IOException();
            return data;
        }
    }
    static byte[] Protect(byte[] data){
        return magic.Concat(ProtectedData.Protect(data,Binding(),DataProtectionScope.CurrentUser)).ToArray();
    }
    static byte[] Unprotect(byte[] data){
        if(!data.Take(magic.Length).SequenceEqual(magic))throw new InvalidDataException();
        return ProtectedData.Unprotect(data.Skip(magic.Length).ToArray(),Binding(),DataProtectionScope.CurrentUser);
    }
    static List<Plan> Decode(byte[] bytes){
        string json=strict.GetString(bytes).TrimStart('\uFEFF');
        var list=new JavaScriptSerializer{RecursionLimit=8}.Deserialize<List<Plan>>(json);
        Guid id;
        if(list==null||list.Count>1000||list.Any(p=>p==null||!Guid.TryParseExact(p.id,"N",out id)||!Valid(p.title,p.time))||
            list.Select(p=>p.id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=list.Count)throw new InvalidDataException();
        return list;
    }
    static List<Plan> OpenCalendar(){
        if(!Exists(calendarPath)){
            if(Exists(calendarPath+".previous")||Exists(calendarPath+".migration"))throw new IOException();
            return new List<Plan>();
        }
        var raw=Unprotect(Bytes(calendarPath));
        try{return Decode(raw);}finally{Array.Clear(raw,0,raw.Length);}
    }
    internal static void SaveBlob(string path,byte[] blob,bool rotate){
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            stream.Write(blob,0,blob.Length);stream.Flush(true);
        }
        try{
            if(!Bytes(tmp).SequenceEqual(blob))throw new IOException();
            if(!Exists(path)){File.Move(tmp,path);return;}
            if(rotate)Exists(path+".previous");
            for(int attempt=0;;attempt++){
                try{File.Replace(tmp,path,rotate?path+".previous":null);return;}
                catch(IOException ex){
                    int code=ex.HResult&65535;
                    if((code!=1175&&code!=32)||attempt>=4||!Exists(tmp)||!Exists(path))throw;
                    System.Threading.Thread.Sleep(50<<attempt);
                }
            }
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static FileStream CalendarLock(){
        string dir=Path.GetDirectoryName(calendarPath);
        if(!Exists(dir))Directory.CreateDirectory(dir);
        Exists(calendarPath+".lock");
        return new FileStream(calendarPath+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    }
    static void Store(List<Plan> list){
        if(list.Count>1000)throw new IOException();
        byte[] plain=strict.GetBytes(Json(list));
        try{
            Decode(plain);
            var encrypted=Protect(plain);
            SaveBlob(calendarPath,encrypted,true);
        }finally{Array.Clear(plain,0,plain.Length);}
    }
    static void Maintain(string operation){
        using(CalendarLock()){
            if(operation=="calendar-migrate"){
                byte[] original=Bytes(calendarPath);
                Decode(original);
                string backup=calendarPath+".migration";
                if(!Exists(backup))SaveBlob(backup,Protect(original),false);
                if(!Unprotect(Bytes(backup)).SequenceEqual(original)||!Bytes(calendarPath).SequenceEqual(original))throw new IOException();
                SaveBlob(calendarPath,Protect(original),false);
            }else{
                if(operation!="calendar-restore"&&operation!="calendar-rollback")throw new InvalidOperationException();
                var backup=Bytes(calendarPath+(operation=="calendar-restore"?".previous":".migration"));
                var recovered=Unprotect(backup);
                Decode(recovered);
                if(Exists(calendarPath)){
                    string rescue=calendarPath+".rescue-"+Guid.NewGuid().ToString("N");
                    byte[] before=Bytes(calendarPath);
                    SaveBlob(rescue,Protect(before),false);
                    if(!Unprotect(Bytes(rescue)).SequenceEqual(before))throw new IOException();
                }
                SaveBlob(calendarPath,Protect(recovered),false);
            }
            OpenCalendar();
        }
    }
    static void Maintenance(string op){
        if(Console.IsInputRedirected||Console.IsOutputRedirected)throw new InvalidOperationException();
        Console.WriteLine("Stop Alpha X first. "+op+" changes the local calendar after a protected backup. Type "+op+" to proceed.");
        if(Console.ReadLine()!=op){Console.WriteLine("Cancelled.");return;}
        Maintain(op);
        Console.WriteLine("Calendar verified. Keep the protected backups private.");
    }
}
