using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using UIA=System.Windows.Automation;
static class HiddenCallControl {
 delegate bool EnumProc(IntPtr h,IntPtr data);
 [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc cb,IntPtr data);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint cmd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int count);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int count);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW",SetLastError=true)]static extern IntPtr GetStyle(IntPtr h,int n);
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW",SetLastError=true)]static extern IntPtr SetStyle(IntPtr h,int n,IntPtr v);
 [DllImport("user32.dll",SetLastError=true)]static extern bool SetLayeredWindowAttributes(IntPtr h,uint color,byte alpha,uint flags);
 [DllImport("user32.dll",SetLastError=true)]static extern bool GetLayeredWindowAttributes(IntPtr h,out uint color,out byte alpha,out uint flags);
 const int EXSTYLE=-20;const long LAYERED=0x80000;static long Temporary(long old){return (old|LAYERED|0x80L)&~0x40000L;}const uint NO_ACTIVATE=0x0001|0x0002|0x0010;
 static void Note(string s){try{File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"diagnostics","hidden-control.log"),DateTime.Now.ToString("s")+" "+s+Environment.NewLine);}catch{}}
 static bool Verify(IntPtr h,uint expected){uint id;GetWindowThreadProcessId(h,out id);if(id!=expected||!IsWindow(h))return false;try{using(var p=Process.GetProcessById((int)id)){if(!String.Equals(p.ProcessName,"ChatGPT",StringComparison.OrdinalIgnoreCase))return false;var path=p.MainModule.FileName;return path.IndexOf(@"\WindowsApps\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)>=0;}}catch{return false;}}
 static IntPtr FindHidden(){IntPtr found=IntPtr.Zero;int count=0;EnumWindows(delegate(IntPtr h,IntPtr data){if(IsWindowVisible(h)||IsIconic(h)||GetWindow(h,4)!=IntPtr.Zero)return true;var name=new StringBuilder(256);var cls=new StringBuilder(256);GetWindowText(h,name,256);GetClassName(h,cls,256);if(name.ToString()!="ChatGPT"||cls.ToString()!="Chrome_WidgetWin_1")return true;uint pid;GetWindowThreadProcessId(h,out pid);if(Verify(h,pid)){count++;found=h;}return true;},IntPtr.Zero);return count==1?found:IntPtr.Zero;}
 static UIA.AutomationElement Button(IntPtr h,params string[] names){try{var options=new UIA.Condition[names.Length];for(int i=0;i<names.Length;i++)options[i]=new UIA.PropertyCondition(UIA.AutomationElement.NameProperty,names[i]);var w=UIA.AutomationElement.FromHandle(h);var list=w.FindAll(UIA.TreeScope.Descendants,new UIA.AndCondition(new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty,UIA.ControlType.Button),options.Length==1?options[0]:new UIA.OrCondition(options)));return list.Count==1&&list[0].Current.IsEnabled?list[0]:null;}catch{return null;}}
 static UIA.AutomationElement End(IntPtr h){return Button(h,"Завершить звонок","End call");}
 static UIA.AutomationElement Mic(IntPtr h){return Button(h,"Отключить микрофон","Выключить микрофон","Включить микрофон","Включить звук микрофона","Mute microphone","Unmute microphone","Mute mic","Unmute mic");}
 static bool Ready(IntPtr h){var b=Button(h,"Начать звонок","Start call");object t;if(End(h)!=null||Button(h,"Звонок в процессе","Call in progress")!=null||b==null)return false;if(b.TryGetCurrentPattern(UIA.TogglePattern.Pattern,out t))return ((UIA.TogglePattern)t).Current.ToggleState==UIA.ToggleState.Off;return b.TryGetCurrentPattern(UIA.InvokePattern.Pattern,out t);}
 static bool ReadMic(UIA.AutomationElement m,out bool muted,out Action apply){
  muted=false;apply=null;object p;if(m==null)return false;
  if(m.TryGetCurrentPattern(UIA.TogglePattern.Pattern,out p)){var toggle=(UIA.TogglePattern)p;var state=toggle.Current.ToggleState;if(state==UIA.ToggleState.Indeterminate)return false;muted=state==UIA.ToggleState.On;apply=toggle.Toggle;return true;}
  if(!m.TryGetCurrentPattern(UIA.InvokePattern.Pattern,out p))return false;string name=m.Current.Name;muted=name=="Включить микрофон"||name=="Включить звук микрофона"||name=="Unmute microphone"||name=="Unmute mic";apply=((UIA.InvokePattern)p).Invoke;return true;
 }
 static void Restore(IntPtr h,uint pid,long old){if(!Verify(h,pid))return;if(IsIconic(h)){ShowWindowAsync(h,4);for(int j=0;j<20&&IsIconic(h);j++)Thread.Sleep(20);}ShowWindowAsync(h,0);for(int i=0;i<20&&IsWindowVisible(h);i++)Thread.Sleep(20);if(!IsWindowVisible(h)&&GetStyle(h,EXSTYLE).ToInt64()==Temporary(old)){SetLayeredWindowAttributes(h,0,255,2);SetStyle(h,EXSTYLE,new IntPtr(old));SetWindowPos(h,IntPtr.Zero,0,0,0,0,NO_ACTIVATE|0x0004|0x0020);}}
 static int Guard(string[] args){IntPtr h=new IntPtr(long.Parse(args[1]));uint pid=uint.Parse(args[2]);long old=long.Parse(args[3]);using(var done=EventWaitHandle.OpenExisting(args[4])){if(!done.WaitOne(18000))Restore(h,pid,old);}return 0;}
 static string Action(IntPtr h,string mode){
  if((mode=="status"||mode=="status-end")&&Ready(h))return "READY";
  if(mode=="start"){
   if(End(h)!=null&&Mic(h)!=null)return "ACTIVE";if(!Ready(h))return "ERROR";
   var start=Button(h,"Начать звонок","Start call");object pattern;if(start==null)return "ERROR";
   Action apply;if(start.TryGetCurrentPattern(UIA.TogglePattern.Pattern,out pattern))apply=((UIA.TogglePattern)pattern).Toggle;
   else if(start.TryGetCurrentPattern(UIA.InvokePattern.Pattern,out pattern))apply=((UIA.InvokePattern)pattern).Invoke;else return "ERROR";
   ShowWindowAsync(h,7);for(int j=0;j<15&&!IsIconic(h);j++)Thread.Sleep(30);if(!IsIconic(h))return "ERROR";apply();Thread.Sleep(180);ShowWindowAsync(h,4);SetWindowPos(h,new IntPtr(1),0,0,0,0,NO_ACTIVATE);for(int i=0;i<25;i++){Thread.Sleep(120);if(End(h)!=null&&Mic(h)!=null)return "OK start";}return "ACCEPTED start";
  }
  if(End(h)==null||Mic(h)==null)return "ERROR";if(mode=="probe")return "OK probe";object p;
  if(mode=="status"||mode=="status-active"){bool muted;Action apply;if(!ReadMic(Mic(h),out muted,out apply))return "ERROR";return "ACTIVE mute "+(muted?"1":"0");}
  if(mode=="mute"||mode=="mute0"||mode=="mute1"){
   bool current;Action apply;if(!ReadMic(Mic(h),out current,out apply))return "ERROR";bool target=mode=="mute1"||(mode=="mute"&&!current);
   Note("Mute before="+current+" requested="+target);
   if(current==target)return "ACCEPTED mute "+(target?"1":"0");apply();
   for(int i=0;i<4;i++){Thread.Sleep(50);try{bool read;Action unused;if(ReadMic(Mic(h),out read,out unused)&&read==target)return "ACCEPTED mute "+(target?"1":"0");}catch{}}
   return "PENDING mute "+(target?"1":"0");
  }
  if(mode=="end"){var e=End(h);if(e==null||!e.TryGetCurrentPattern(UIA.InvokePattern.Pattern,out p))return "ERROR";((UIA.InvokePattern)p).Invoke();return "ACCEPTED end";}return "ERROR";
 }
 [MTAThread]static int Main(string[] args){if(args.Length==5&&args[0]=="--guard"){try{return Guard(args);}catch{return 91;}}if(args.Length!=1)return 2;string mode=args[0];if(mode!="probe"&&mode!="status"&&mode!="status-active"&&mode!="status-end"&&mode!="start"&&mode!="mute"&&mode!="mute0"&&mode!="mute1"&&mode!="end")return 2;var h=FindHidden();if(h==IntPtr.Zero){Console.WriteLine("NO WINDOW");return 3;}uint pid;GetWindowThreadProcessId(h,out pid);long old=GetStyle(h,EXSTYLE).ToInt64();if((old&LAYERED)!=0){Console.WriteLine("ERROR");return 4;}var fg=GetForegroundWindow();string result="ERROR";string signal="Local\\DotWake.HiddenRestore."+Guid.NewGuid().ToString("N");try{using(var done=new EventWaitHandle(false,EventResetMode.ManualReset,signal)){using(var guard=Process.Start(new ProcessStartInfo{FileName=Process.GetCurrentProcess().MainModule.FileName,Arguments="--guard "+h.ToInt64()+" "+pid+" "+old+" "+signal,UseShellExecute=false,CreateNoWindow=true})) {bool changed=false;try{SetStyle(h,EXSTYLE,new IntPtr(Temporary(old)));changed=GetStyle(h,EXSTYLE).ToInt64()==Temporary(old);if(!changed||!SetLayeredWindowAttributes(h,0,0,2))return 4;uint color,flags;byte alpha;if(!GetLayeredWindowAttributes(h,out color,out alpha,out flags)||alpha!=0||(flags&2)==0)return 4;SetWindowPos(h,new IntPtr(1),0,0,0,0,NO_ACTIVATE);if(mode=="status-active"||mode=="status-end"||mode=="probe"){ShowWindowAsync(h,7);for(int j=0;j<15&&!IsIconic(h);j++)Thread.Sleep(30);Note("Transparent minimize="+IsIconic(h));}ShowWindowAsync(h,4);SetWindowPos(h,new IntPtr(1),0,0,0,0,NO_ACTIVATE);for(int i=0;i<44;i++){if(i>0)Thread.Sleep(50);if(mode=="status-end"){if(Ready(h)){result="READY";break;}}else if((End(h)!=null&&Mic(h)!=null)||((mode=="status"||mode=="start")&&Ready(h))){result=Action(h,mode);break;}}}finally{if(changed)Restore(h,pid,old);done.Set();}}} }catch(Exception e){Note(e.GetType().Name);result="ERROR";} bool hidden=!IsWindowVisible(h)&&GetStyle(h,EXSTYLE).ToInt64()==old;Note("mode="+mode+" result="+result+" hidden="+hidden+" focusUnchanged="+(fg==GetForegroundWindow()));Console.WriteLine(result);return result=="READY"||result.StartsWith("OK")||result.StartsWith("ACTIVE")||result.StartsWith("ACCEPTED")||result.StartsWith("PENDING")?0:5;}
}