using System;
using System.Diagnostics;
using System.Threading;
using UIA=System.Windows.Automation;
static class WakeState {
 static UIA.Condition Names(params string[] names){var a=new UIA.Condition[names.Length];for(int i=0;i<names.Length;i++)a[i]=new UIA.PropertyCondition(UIA.AutomationElement.NameProperty,names[i]);return a.Length==1?a[0]:new UIA.OrCondition(a);}
 static UIA.AutomationElement Unique(UIA.AutomationElement w,params string[] names){var list=w.FindAll(UIA.TreeScope.Descendants,new UIA.AndCondition(new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty,UIA.ControlType.Button),Names(names)));return list.Count==1?list[0]:null;}
 static string Read(string command="state"){
  try{
   UIA.AutomationElement target=null;
   foreach(UIA.AutomationElement w in UIA.AutomationElement.RootElement.FindAll(UIA.TreeScope.Children,Names("ChatGPT"))){
    using(var proc=Process.GetProcessById(w.Current.ProcessId)){if(!String.Equals(proc.ProcessName,"ChatGPT",StringComparison.OrdinalIgnoreCase))continue;}
    if(target!=null)return "unknown";target=w;
   }
   if(target==null)return command=="state"?"missing":"unavailable";
   if(command!="state")return Microphone(target,command);
   if(Unique(target,"Завершить звонок","End call")!=null||Unique(target,"Звонок в процессе","Call in progress")!=null)return "active";
   var start=Unique(target,"Начать звонок","Start call");
   if(start==null)return "unknown";
   object p;
   if(start.TryGetCurrentPattern(UIA.TogglePattern.Pattern,out p)){
    var state=((UIA.TogglePattern)p).Current.ToggleState;
    if(state==UIA.ToggleState.On)return "active";
    if(state==UIA.ToggleState.Off&&start.Current.IsEnabled)return "ready";
   }
   else if(start.Current.IsEnabled&&start.TryGetCurrentPattern(UIA.InvokePattern.Pattern,out p))return "ready";
   return "unknown";
  }catch{return command=="state"?"unknown":"unavailable";}
 }
 static readonly string[] MicNames={"Отключить микрофон","Выключить микрофон","Включить микрофон","Включить звук микрофона","Mute microphone","Unmute microphone","Mute mic","Unmute mic"};
 static bool Mic(UIA.AutomationElement w,out bool muted,out Action apply){
  muted=false;apply=null;var end=Unique(w,"Завершить звонок","End call");var mic=Unique(w,MicNames);if(end==null||!end.Current.IsEnabled||mic==null||!mic.Current.IsEnabled)return false;object p;
  if(mic.TryGetCurrentPattern(UIA.TogglePattern.Pattern,out p)){var toggle=(UIA.TogglePattern)p;var st=toggle.Current.ToggleState;if(st==UIA.ToggleState.Indeterminate)return false;muted=st==UIA.ToggleState.On;apply=toggle.Toggle;return true;}
  if(!mic.TryGetCurrentPattern(UIA.InvokePattern.Pattern,out p))return false;var n=mic.Current.Name;muted=n=="Включить микрофон"||n=="Включить звук микрофона"||n=="Unmute microphone"||n=="Unmute mic";apply=((UIA.InvokePattern)p).Invoke;return true;
 }
 static string Microphone(UIA.AutomationElement w,string command){
  bool muted;Action apply;if(!Mic(w,out muted,out apply))return "unavailable";bool desired=command=="mute1";if(muted==desired)return "confirmed";
  try{apply();}catch{return "pending";} // Never retry a potentially delivered toggle.
  for(int i=0;i<12;i++){Thread.Sleep(75);try{if(Mic(w,out muted,out apply)&&muted==desired)return "confirmed";}catch{}}
  return "pending";
 }
 [MTAThread]static void Main(string[] args){
  if(args.Length==1&&args[0]=="--once"){Console.WriteLine(Read());return;}
  string line;while((line=Console.ReadLine())!=null){if(line!="state"&&line!="mute0"&&line!="mute1")break;Console.WriteLine(Read(line));Console.Out.Flush();}
 }
}