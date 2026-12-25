using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

internal static class AudioInput {
    internal sealed class Choice {
        public string name {get;set;}
        public string hostapi {get;set;}
        public int index {get;set;}
        public bool fallback {get;set;}
        public bool Same(Choice b){return b!=null&&name==b.name&&hostapi==b.hostapi;}
    }
    internal sealed class Catalog {
        public string @default {get;set;}
        public List<Choice> devices {get;set;}
    }
    static string Root {get{return AppDomain.CurrentDomain.BaseDirectory;}}
    static string Config {get{return Path.Combine(Root,"microphone.json");}}
    static JavaScriptSerializer Json {get{return new JavaScriptSerializer();}}
    internal static Choice Read(){try{return Json.Deserialize<Choice>(File.ReadAllText(Config));}catch{return null;}}
    internal static void Save(Choice selected){
        if(selected==null&&!File.Exists(Config))return;
        string temp=Config+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            string data=selected==null?"null":Json.Serialize(new{name=selected.name,hostapi=selected.hostapi,fallback=selected.fallback});
            File.WriteAllText(temp,data,new UTF8Encoding(false));
            if(File.Exists(Config))File.Replace(temp,Config,null);else File.Move(temp,Config);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static Catalog Enumerate(){
        string exe=Path.Combine(Root,"DotWakeListener.exe");
        if(!File.Exists(exe)||!File.Exists(Path.Combine(Root,@".venv\Scripts\python312.dll")))return new Catalog{devices=new List<Choice>()};
        var info=new ProcessStartInfo{FileName=exe,Arguments="--list-inputs",UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Root,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        using(var p=Process.Start(info)){
            var data=p.StandardOutput.ReadToEndAsync();var err=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(4000)){try{p.Kill();}catch{}throw new Exception("Microphone list timed out.");}
            if(p.ExitCode!=0)throw new Exception("Could not list microphones.");
            var result=Json.Deserialize<Catalog>(data.GetAwaiter().GetResult());
            return result??new Catalog{devices=new List<Choice>()};
        }
    }
}