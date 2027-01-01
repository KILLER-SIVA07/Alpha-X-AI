using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Web.Script.Serialization;

// Local, account-scoped suggestions. They never change Gmail settings.
sealed class SenderRules {
    readonly string path;
    static readonly byte[] purpose=Encoding.ASCII.GetBytes("AlphaX.Gmail.SenderSuggestions.v1");
    static readonly UTF8Encoding utf=new UTF8Encoding(false,true);
    internal SenderRules(string path){this.path=path;}

    FileStream Lock(){
        string directory=Path.GetDirectoryName(path);
        if(!Desk.Exists(directory))Directory.CreateDirectory(directory);
        Desk.Exists(path+".lock");
        return new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    }
    Dictionary<string,string> Read(){
        if(!Desk.Exists(path)){
            if(Desk.Exists(path+".previous"))throw new IOException();
            return new Dictionary<string,string>();
        }
        byte[] data=ProtectedData.Unprotect(Desk.Bytes(path),purpose,DataProtectionScope.CurrentUser);
        try{
            var rules=new JavaScriptSerializer{RecursionLimit=6}.Deserialize<Dictionary<string,string>>(utf.GetString(data));
            if(rules==null||rules.Count>500)throw new InvalidDataException();
            foreach(var rule in rules){
                if(rule.Key.Length>520||(rule.Value!="Trash"&&rule.Value!="Spam"))throw new InvalidDataException();
            }
            return rules;
        }finally{Array.Clear(data,0,data.Length);}
    }
    static string Key(string account,string sender){
        if(String.IsNullOrWhiteSpace(account)||String.IsNullOrWhiteSpace(sender))throw new FormatException();
        return account+"|"+sender.ToLowerInvariant();
    }
    internal string Get(string account,string sender){
        // Skip creating a lock or directory for untouched stores with no backup.
        if(!Desk.Exists(path)&&!Desk.Exists(path+".previous"))return "";
        using(Lock()){
            string value;
            return Read().TryGetValue(Key(account,sender),out value)?value:"";
        }
    }
    internal bool Change(string account,string sender,string prior,string next){
        if(next!=""&&next!="Trash"&&next!="Spam")throw new FormatException();
        using(Lock()){
            string key=Key(account,sender);
            var rules=Read();
            string current;
            if(!rules.TryGetValue(key,out current))current="";
            if(current!=prior)return false;
            if(current==next)return true;
            if(next=="")rules.Remove(key);
            else rules[key]=next;
            if(rules.Count>500)throw new IOException();
            var plaintext=utf.GetBytes(new JavaScriptSerializer().Serialize(rules));
            try{Desk.SaveBlob(path,ProtectedData.Protect(plaintext,purpose,DataProtectionScope.CurrentUser),true);}
            finally{Array.Clear(plaintext,0,plaintext.Length);}
            return true;
        }
    }
}
