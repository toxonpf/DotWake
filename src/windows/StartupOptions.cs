using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

internal static class StartupOptions {
    internal const string WatchMutex=@"Local\DotWake.StartupWatcher";
    const string StopEvent=@"Local\DotWake.StartupWatcher.Stop";
    internal enum Mode { Manual, Windows, ChatGPT }
    static string BasePath {get{return AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);}}
    internal static string Root {get{string d=BasePath;string parent=Path.GetDirectoryName(d);return Path.GetFileName(d)=="app"&&File.Exists(Path.Combine(parent,".dotwake-install"))?parent:d;}}
    static string Link {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"DotWake.lnk");}}
    static string Launcher(string root){return Path.Combine(root,"DotWake.exe");}
    static string Marker(string root){return Path.Combine(root,"app","autostart-requested");}
    static string Args(Mode mode){return mode==Mode.ChatGPT?"--watch-chatgpt":"--startup";}
    static object Get(object o,string n){return o.GetType().InvokeMember(n,BindingFlags.GetProperty,null,o,null);}
    static void Set(object o,string n,string v){o.GetType().InvokeMember(n,BindingFlags.SetProperty,null,o,new object[]{v});}
    static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    static bool Owned(string root,string target,string args){
        return Same(target,Launcher(root))&&(args=="--startup"||args=="--watch-chatgpt")||
            (Same(target,Path.Combine(root,@".venv\Scripts\pythonw.exe"))||Same(target,Path.Combine(root,@"app\.venv\Scripts\pythonw.exe")))&&args.IndexOf("WakeBackground.pyw",StringComparison.OrdinalIgnoreCase)>=0;
    }
    static string[] ReadLink(string link){
        object shell=null,shortcut=null;
        try{shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));shortcut=shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{link});return new[]{(string)Get(shortcut,"TargetPath"),(string)Get(shortcut,"Arguments")};}
        finally{if(shortcut!=null)Marshal.FinalReleaseComObject(shortcut);if(shell!=null)Marshal.FinalReleaseComObject(shell);}
    }
    static void WriteLink(string link,string root,Mode mode){
        object shell=null,shortcut=null;
        try{shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));shortcut=shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{link});Set(shortcut,"TargetPath",Launcher(root));Set(shortcut,"Arguments",Args(mode));Set(shortcut,"WorkingDirectory",root);shortcut.GetType().InvokeMember("Save",BindingFlags.InvokeMethod,null,shortcut,null);}
        finally{if(shortcut!=null)Marshal.FinalReleaseComObject(shortcut);if(shell!=null)Marshal.FinalReleaseComObject(shell);}
    }
    internal static Mode Read(){try{return ReadAt(Root,Link);}catch{return Mode.Manual;}}
    static Mode ReadAt(string root,string link){
        if(!File.Exists(Path.Combine(root,".dotwake-install")))return Mode.Manual;
        if(File.Exists(link)){var current=ReadLink(link);if(Owned(root,current[0],current[1]))return current[1]=="--watch-chatgpt"?Mode.ChatGPT:Mode.Windows;return Mode.Manual;}
        return File.Exists(Marker(root))?Mode.Windows:Mode.Manual;
    }
    static void SaveAt(string root,string link,Mode mode){
        if(!File.Exists(Launcher(root))||!File.Exists(Path.Combine(root,".dotwake-install")))throw new InvalidOperationException("DotWake installation not found.");
        if(File.Exists(link)){var old=ReadLink(link);if(!Owned(root,old[0],old[1])){if(mode==Mode.Manual)return;throw new InvalidOperationException("The DotWake startup shortcut belongs to another installation.");}}
        if(mode==Mode.Manual){if(File.Exists(link))File.Delete(link);}
        else WriteLink(link,root,mode);
        if(File.Exists(Marker(root)))File.Delete(Marker(root));
    }
    internal static void Save(Mode mode){
        SaveAt(Root,Link,mode);
        if(mode!=Mode.ChatGPT){StopWatcher();return;}
        EnsureWatcher();
    }
    internal static void EnsureWatcher(){
        try{using(var mutex=Mutex.OpenExisting(WatchMutex))return;}catch(WaitHandleCannotBeOpenedException){}
        if(Read()!=Mode.ChatGPT)return;
        Process.Start(new ProcessStartInfo{FileName=Launcher(Root),Arguments="--watch-chatgpt",WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true});
    }
    internal static void StopWatcher(){try{using(var e=EventWaitHandle.OpenExisting(StopEvent))e.Set();}catch{}}
    internal static bool ListenerRunning(){try{using(var m=Mutex.OpenExisting(@"Local\DotWake.Listener"))return true;}catch(WaitHandleCannotBeOpenedException){return false;}}
    static bool ChatGPTStarted(){
        int session;using(var self=Process.GetCurrentProcess())session=self.SessionId;
        foreach(var p in Process.GetProcessesByName("ChatGPT"))using(p){try{string path=p.MainModule.FileName;if(p.SessionId==session&&path.IndexOf(@"\WindowsApps\OpenAI.",StringComparison.OrdinalIgnoreCase)>=0)return true;}catch{}}
        return false;
    }
    static bool OnStartEdge(bool previous,bool current){return !previous&&current;}
    internal static void Watch(Action launch){
        bool created;
        using(var mutex=new Mutex(true,WatchMutex,out created)){
            if(!created)return;
            using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,StopEvent)){
                bool previous=false;DateTime stamp=DateTime.MinValue;Mode mode=Mode.Manual;
                while(true){
                    if(!File.Exists(Link))return;
                    DateTime next=File.GetLastWriteTimeUtc(Link);if(next!=stamp){stamp=next;mode=Read();}
                    if(mode!=Mode.ChatGPT)return;
                    bool now=ChatGPTStarted();
                    if(OnStartEdge(previous,now)&&!ListenerRunning())launch();
                    previous=now;
                    if(stop.WaitOne(3000))return;
                }
            }
        }
    }
    internal static void Test(){
        string root=Path.Combine(Path.GetTempPath(),"DotWake-startup-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);string link=Path.Combine(root,"test.lnk");
        try{
            File.WriteAllText(Path.Combine(root,".dotwake-install"),"installed");File.Copy(Process.GetCurrentProcess().MainModule.FileName,Launcher(root));
            if(ReadAt(root,link)!=Mode.Manual)throw new Exception("Default must be manual");
            SaveAt(root,link,Mode.Windows);if(ReadAt(root,link)!=Mode.Windows||ReadLink(link)[1]!="--startup")throw new Exception("Windows mode");
            SaveAt(root,link,Mode.ChatGPT);if(ReadAt(root,link)!=Mode.ChatGPT||ReadLink(link)[1]!="--watch-chatgpt")throw new Exception("ChatGPT mode");
            SaveAt(root,link,Mode.Manual);if(File.Exists(link)||ReadAt(root,link)!=Mode.Manual)throw new Exception("Manual mode");
            if(!OnStartEdge(false,true)||OnStartEdge(true,true)||OnStartEdge(true,false)||OnStartEdge(false,false))throw new Exception("Start transition");
        }finally{foreach(string f in new[]{link,Launcher(root),Path.Combine(root,".dotwake-install")})if(File.Exists(f))File.Delete(f);Directory.Delete(root);}
    }
}