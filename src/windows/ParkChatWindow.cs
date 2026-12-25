using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
static class ParkChatWindow {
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
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW",SetLastError=true)]static extern IntPtr Style(IntPtr h,int n);
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW",SetLastError=true)]static extern IntPtr SetStyle(IntPtr h,int n,IntPtr v);
 [DllImport("user32.dll")]static extern bool SetLayeredWindowAttributes(IntPtr h,uint color,byte alpha,uint flags);
 [DllImport("user32.dll")]static extern bool GetLayeredWindowAttributes(IntPtr h,out uint color,out byte alpha,out uint flags);
 const int EX=-20;const long LAYERED=0x80000,TOOL=0x80,APP=0x40000;const uint FRAME=0x0001|0x0002|0x0010|0x0004|0x0020;
 static long Parked(long old){return (old|TOOL)&~APP;}
 static void Note(string s){try{File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"diagnostics","park-window.log"),DateTime.Now.ToString("s")+" "+s+Environment.NewLine);}catch{}}
 static bool Verify(IntPtr h,uint expected){uint pid;GetWindowThreadProcessId(h,out pid);if(pid!=expected||!IsWindow(h))return false;try{using(var p=Process.GetProcessById((int)pid))return p.ProcessName.Equals("ChatGPT",StringComparison.OrdinalIgnoreCase)&&p.MainModule.FileName.IndexOf(@"\WindowsApps\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)>=0;}catch{return false;}}
 static IntPtr Find(){IntPtr match=IntPtr.Zero;int count=0;EnumWindows(delegate(IntPtr h,IntPtr d){if(IsWindowVisible(h)||IsIconic(h)||GetWindow(h,4)!=IntPtr.Zero)return true;var t=new StringBuilder(256);var c=new StringBuilder(256);GetWindowText(h,t,256);GetClassName(h,c,256);if(t.ToString()!="ChatGPT"||c.ToString()!="Chrome_WidgetWin_1")return true;uint id;GetWindowThreadProcessId(h,out id);if(Verify(h,id)){match=h;count++;}return true;},IntPtr.Zero);return count==1?match:IntPtr.Zero;}
 static bool Apply(IntPtr h,long value){SetStyle(h,EX,new IntPtr(value));SetWindowPos(h,IntPtr.Zero,0,0,0,0,FRAME);return Style(h,EX).ToInt64()==value;}
 static void Rollback(IntPtr h,uint pid,long old){if(!Verify(h,pid))return;long now=Style(h,EX).ToInt64();if(now==(Parked(old)|LAYERED)||now==Parked(old)){if((now&LAYERED)!=0){if(IsIconic(h)){ShowWindowAsync(h,4);for(int j=0;j<20&&IsIconic(h);j++)Thread.Sleep(20);}ShowWindowAsync(h,0);for(int j=0;j<20&&IsWindowVisible(h);j++)Thread.Sleep(20);if(!IsWindowVisible(h))SetLayeredWindowAttributes(h,0,255,2);}Apply(h,old);}}
 static int Watch(string[] args){var h=new IntPtr(long.Parse(args[1]));uint pid=uint.Parse(args[2]);long old=long.Parse(args[3]);using(var done=EventWaitHandle.OpenExisting(args[4])){if(!done.WaitOne(6500)){Rollback(h,pid,old);return 1;}}while(Verify(h,pid)){long style=Style(h,EX).ToInt64();if(style==old)break;if(style==Parked(old)&&(!IsIconic(h)||!IsWindowVisible(h))){Apply(h,old);Note("Normal style restored on open/close");break;}if(style!=Parked(old)&&style!=(Parked(old)|LAYERED))break;Thread.Sleep(350);}return 0;}
 static int RestorePark(string[] args){try{var h=new IntPtr(long.Parse(args[1]));uint pid=uint.Parse(args[2]);long old=long.Parse(args[3]);if(!Verify(h,pid))return 0;long current=Style(h,EX).ToInt64();if(current==Parked(old)||current==(Parked(old)|LAYERED)){Rollback(h,pid,old);return Style(h,EX).ToInt64()==old?0:6;}return 0;}catch{return 6;}}
 static int Main(string[] args){if(args.Length==4&&args[0]=="restore")return RestorePark(args);if(args.Length==5&&args[0]=="watch"){try{return Watch(args);}catch{return 90;}}if(args.Length!=1||args[0]!="park")return 2;var h=Find();if(h==IntPtr.Zero){Console.WriteLine("NO WINDOW");return 3;}uint pid;GetWindowThreadProcessId(h,out pid);long old=Style(h,EX).ToInt64();if((old&LAYERED)!=0){Console.WriteLine("ERROR");return 4;}var fg=GetForegroundWindow();var signal="Local\\DotWake.Park."+Guid.NewGuid().ToString("N");bool success=false;try{using(var done=new EventWaitHandle(false,EventResetMode.ManualReset,signal)){using(var guard=Process.Start(new ProcessStartInfo{FileName=Process.GetCurrentProcess().MainModule.FileName,Arguments="watch "+h.ToInt64()+" "+pid+" "+old+" "+signal,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})){try{if(!Apply(h,Parked(old)|LAYERED)||!SetLayeredWindowAttributes(h,0,0,2))return 4;uint color,flags;byte alpha;if(!GetLayeredWindowAttributes(h,out color,out alpha,out flags)||alpha!=0||(flags&2)==0)return 4;ShowWindowAsync(h,7);for(int i=0;i<40&&!IsIconic(h);i++)Thread.Sleep(25);if(!IsIconic(h))return 4;if(!SetLayeredWindowAttributes(h,0,255,2)||!Apply(h,Parked(old)))return 4;success=IsIconic(h)&&Style(h,EX).ToInt64()==Parked(old);if(success){done.Set();Note("Parked minimized; focusUnchanged="+(GetForegroundWindow()==fg));Console.WriteLine("PARKED");return 0;}}finally{if(!success)Rollback(h,pid,old);}}}}catch(Exception e){Note(e.GetType().Name);}Console.WriteLine("ERROR");return 5;}
}