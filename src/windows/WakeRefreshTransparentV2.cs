using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using UIA=System.Windows.Automation;
static class WakeRefreshTransparent{
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW",SetLastError=true)]static extern IntPtr GetStyle(IntPtr h,int n);
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW",SetLastError=true)]static extern IntPtr SetStyle(IntPtr h,int n,IntPtr v);
 [DllImport("user32.dll",SetLastError=true)]static extern bool SetLayeredWindowAttributes(IntPtr h,uint color,byte alpha,uint flags);
 [DllImport("user32.dll",SetLastError=true)]static extern bool GetLayeredWindowAttributes(IntPtr h,out uint color,out byte alpha,out uint flags);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 const int EXSTYLE=-20;const long LAYERED=0x80000;const uint NO_MOVE_SIZE_ACTIVATE=0x0001|0x0002|0x0010;
 static UIA.Condition Names(params string[] names){var a=new UIA.Condition[names.Length];for(int i=0;i<names.Length;i++)a[i]=new UIA.PropertyCondition(UIA.AutomationElement.NameProperty,names[i]);return a.Length==1?a[0]:new UIA.OrCondition(a);}
 static UIA.AutomationElement Find(){
  UIA.AutomationElement result=null;
  foreach(UIA.AutomationElement w in UIA.AutomationElement.RootElement.FindAll(UIA.TreeScope.Children,Names("ChatGPT"))){
   try{using(var proc=Process.GetProcessById(w.Current.ProcessId)){if(!String.Equals(proc.ProcessName,"ChatGPT",StringComparison.OrdinalIgnoreCase))continue;}}catch{continue;}
   if(result!=null)return null;result=w;
  }return result;
 }
 static bool Button(UIA.AutomationElement w,params string[] names){try{return w.FindAll(UIA.TreeScope.Descendants,new UIA.AndCondition(new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty,UIA.ControlType.Button),Names(names))).Count==1;}catch{return false;}}
 static bool Controls(IntPtr h){try{var w=UIA.AutomationElement.FromHandle(h);return Button(w,"Завершить звонок","End call")&&Button(w,"Отключить микрофон","Включить микрофон","Выключить микрофон","Включить звук микрофона","Mute microphone","Unmute microphone","Mute mic","Unmute mic");}catch{return false;}}
 static bool Ready(IntPtr h){
  try{
   var w=UIA.AutomationElement.FromHandle(h);
   if(Button(w,"Завершить звонок","End call")||Button(w,"Звонок в процессе","Call in progress"))return false;
   var list=w.FindAll(UIA.TreeScope.Descendants,new UIA.AndCondition(new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty,UIA.ControlType.Button),Names("Начать звонок","Start call")));
   if(list.Count!=1||!list[0].Current.IsEnabled)return false;
   object pattern;if(list[0].TryGetCurrentPattern(UIA.TogglePattern.Pattern,out pattern))return ((UIA.TogglePattern)pattern).Current.ToggleState==UIA.ToggleState.Off;
   return list[0].TryGetCurrentPattern(UIA.InvokePattern.Pattern,out pattern);
  }catch{return false;}
 }
 static bool Desired(IntPtr h,bool ending){return ending?Ready(h):Controls(h);}
 static bool Verified(IntPtr h,uint pid){uint actual;GetWindowThreadProcessId(h,out actual);if(actual!=pid)return false;try{using(var proc=Process.GetProcessById((int)pid))return String.Equals(proc.ProcessName,"ChatGPT",StringComparison.OrdinalIgnoreCase);}catch{return false;}}
 static void Restore(IntPtr h,long old){
  ShowWindowAsync(h,7);for(int i=0;i<15&&!IsIconic(h);i++)Thread.Sleep(35);
  if(GetStyle(h,EXSTYLE).ToInt64()==(old|LAYERED)){
   SetLayeredWindowAttributes(h,0,255,2);
   SetStyle(h,EXSTYLE,new IntPtr(old));
   SetWindowPos(h,IntPtr.Zero,0,0,0,0,NO_MOVE_SIZE_ACTIVATE|0x0004|0x0020);
  }
 }
 static int Guard(string[] args){
  if(args.Length!=5)return 90;IntPtr h=new IntPtr(long.Parse(args[1]));uint pid=uint.Parse(args[2]);long old=long.Parse(args[4]);
  using(var done=EventWaitHandle.OpenExisting(args[3])){
   if(done.WaitOne(6500))return 0;
   if(Verified(h,pid)&&GetStyle(h,EXSTYLE).ToInt64()==(old|LAYERED))Restore(h,old);
   return 0;
  }
 }
 static void Note(string s){try{File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"diagnostics","transparent-refresh.log"),DateTime.Now.ToString("s")+" "+s+Environment.NewLine);}catch{}}
 [MTAThread]static int Main(string[] args){
  if(args.Length>0&&args[0]=="--guard"){try{return Guard(args);}catch{return 91;}}
  bool test=args.Length==1&&args[0]=="--test";bool ending=args.Length==1&&args[0]=="--ending";
  try{
   var w=Find();if(w==null)return 2;var h=new IntPtr(w.Current.NativeWindowHandle);
   uint pid;GetWindowThreadProcessId(h,out pid);if(!Verified(h,pid))return 2;
   bool before=Desired(h,ending);if(!test&&before)return 0;if(!IsIconic(h))return 3;
   long old=GetStyle(h,EXSTYLE).ToInt64();
   if((old&LAYERED)!=0){Note("Existing layered style; skipped.");return 6;}
   var fg=GetForegroundWindow();string signal="Local\\DotWake.TransparentRestore."+Guid.NewGuid().ToString("N");
   using(var done=new EventWaitHandle(false,EventResetMode.ManualReset,signal)){
    using(var guard=Process.Start(new ProcessStartInfo{FileName=Process.GetCurrentProcess().MainModule.FileName,Arguments=String.Join(" ",new[]{"--guard",h.ToInt64().ToString(),pid.ToString(),signal,old.ToString()}),UseShellExecute=false,CreateNoWindow=true})){
     bool changed=false,ok=false;
     try{
      SetStyle(h,EXSTYLE,new IntPtr(old|LAYERED));changed=GetStyle(h,EXSTYLE).ToInt64()==(old|LAYERED);
      if(!changed||!SetLayeredWindowAttributes(h,0,0,2)){Note("Cannot set transparency; skipped restore.");return 6;}
      uint color,flags;byte alpha;if(!GetLayeredWindowAttributes(h,out color,out alpha,out flags)||alpha!=0||(flags&2)==0){Note("Transparency not verified; skipped restore.");return 6;}
      Note("Transparency verified; ending="+ending+" before desired="+before);
      SetWindowPos(h,new IntPtr(1),0,0,0,0,NO_MOVE_SIZE_ACTIVATE);ShowWindowAsync(h,4);SetWindowPos(h,new IntPtr(1),0,0,0,0,NO_MOVE_SIZE_ACTIVATE);
      for(int i=0;i<16;i++){Thread.Sleep(150);if(Desired(h,ending)){ok=true;break;}}
      Note("Restored invisibly; iconic="+IsIconic(h)+" controls="+ok);
     }finally{if(changed)Restore(h,old);done.Set();}
     Thread.Sleep(200);bool restored=IsIconic(h)&&GetStyle(h,EXSTYLE).ToInt64()==old;bool after=Desired(h,ending);
     Note("After: restored="+restored+" focusUnchanged="+(GetForegroundWindow()==fg)+" controls="+after);
     return ok&&after&&restored?0:4;
    }
   }
  }catch(Exception e){Note(e.GetType().Name);return 5;}
 }
}