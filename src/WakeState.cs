using System;
using System.Diagnostics;
using UIA=System.Windows.Automation;
static class WakeState {
 static UIA.Condition Names(params string[] names){var a=new UIA.Condition[names.Length];for(int i=0;i<names.Length;i++)a[i]=new UIA.PropertyCondition(UIA.AutomationElement.NameProperty,names[i]);return a.Length==1?a[0]:new UIA.OrCondition(a);}
 static UIA.AutomationElement Unique(UIA.AutomationElement w,params string[] names){var list=w.FindAll(UIA.TreeScope.Descendants,new UIA.AndCondition(new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty,UIA.ControlType.Button),Names(names)));return list.Count==1?list[0]:null;}
 static string Read(){
  try{
   UIA.AutomationElement target=null;
   foreach(UIA.AutomationElement w in UIA.AutomationElement.RootElement.FindAll(UIA.TreeScope.Children,Names("ChatGPT"))){
    using(var proc=Process.GetProcessById(w.Current.ProcessId)){if(!String.Equals(proc.ProcessName,"ChatGPT",StringComparison.OrdinalIgnoreCase))continue;}
    if(target!=null)return "unknown";target=w;
   }
   if(target==null)return "missing";
   if(Unique(target,"Завершить звонок","End call")!=null||Unique(target,"Звонок в процессе","Call in progress")!=null)return "active";
   var start=Unique(target,"Начать звонок","Start call");
   if(start==null)return "unknown";
   object p;
   if(start.TryGetCurrentPattern(UIA.TogglePattern.Pattern,out p)){
    var state=((UIA.TogglePattern)p).Current.ToggleState;
    if(state==UIA.ToggleState.On)return "active";
    if(state==UIA.ToggleState.Off&&start.Current.IsEnabled)return "ready";
   }
   return "unknown";
  }catch{return "unknown";}
 }
 [MTAThread]static void Main(string[] args){
  if(args.Length==1&&args[0]=="--once"){Console.WriteLine(Read());return;}
  string line;while((line=Console.ReadLine())!=null){if(line!="state")break;Console.WriteLine(Read());Console.Out.Flush();}
 }
}