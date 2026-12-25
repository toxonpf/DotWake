using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using Timer=System.Windows.Forms.Timer;
static class DotWakeTray {
 static readonly string Root=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
 static readonly string StatePath=Path.Combine(Root,"tray-status.txt");
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  bool preview=args.Length==1&&args[0]=="--preview";
  Process owner=null;
  if(!preview){int pid;if(args.Length!=2||args[0]!="--owner"||!Int32.TryParse(args[1],out pid))return 1;try{owner=Process.GetProcessById(pid);if(!OwnPython(owner))return 2;}catch{return 2;}}
  using(var context=new TrayContext(owner,preview)){Application.Run(context);}return 0;
 }
 static bool OwnPython(Process p){try{string path=Path.GetFullPath(p.MainModule.FileName);return (p.ProcessName=="DotWakeListener"&&String.Equals(path,Path.Combine(Root,"DotWakeListener.exe"),StringComparison.OrdinalIgnoreCase))||((p.ProcessName=="python"||p.ProcessName=="pythonw")&&path.StartsWith(Path.Combine(Root,".venv")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase));}catch{return false;}}
 static bool OwnHelper(Process p){try{string path=Path.GetFullPath(p.MainModule.FileName);return String.Equals(Path.GetDirectoryName(path),Root,StringComparison.OrdinalIgnoreCase);}catch{return false;}}
 sealed class TrayContext:ApplicationContext{
  readonly Process owner;readonly bool preview;readonly NotifyIcon icon;readonly ContextMenuStrip menu=new ContextMenuStrip();
  readonly ToolStripMenuItem status=new ToolStripMenuItem(),settings=new ToolStripMenuItem(),updateNotice=new ToolStripMenuItem(),calibrate=new ToolStripMenuItem(),debug=new ToolStripMenuItem(),openPanel=new ToolStripMenuItem(),quit=new ToolStripMenuItem();
  readonly Timer timer=new Timer{Interval=1000};volatile bool exiting,closed;DateTime stopAt;bool english;volatile string availableUpdate;bool notified;
  string T(string ru,string en){return english?en:ru;}
  public TrayContext(Process listener,bool demo){
   owner=listener;preview=demo;english=WakeSettings.PhraseLanguage(WakeSettings.Read().Phrase)!="ru";
   menu.BackColor=Color.FromArgb(32,32,32);menu.ForeColor=Color.FromArgb(244,244,244);menu.ShowImageMargin=false;menu.RenderMode=ToolStripRenderMode.Professional;menu.Renderer=new TrayRenderer();
   status.Enabled=false;menu.Items.Add(status);menu.Items.Add(new ToolStripSeparator());menu.Items.Add(settings);menu.Items.Add(updateNotice);updateNotice.Visible=false;menu.Items.Add(calibrate);menu.Items.Add(debug);menu.Items.Add(openPanel);menu.Items.Add(new ToolStripSeparator());menu.Items.Add(quit);
   settings.Click+=delegate{if(!preview)Launch("CallPanelV39.exe","--settings");};updateNotice.Click+=delegate{if(!preview)Launch("CallPanelV39.exe","--settings");};
   calibrate.Click+=delegate{if(!preview)Launch("powershell.exe","-NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File \""+Path.Combine(Root,"CallButton.ps1")+"\" -Mode Calibrate -Language "+(english?"en":"ru"));};
   debug.Click+=delegate{if(!preview)Launch("CallPanelV39.exe","--debug");};
   openPanel.Click+=delegate{if(!preview)Launch("CallPanelV39.exe","--initiated");};
   quit.Click+=delegate{RequestExit();};
   menu.Opening+=delegate{RefreshLabels();};
   icon=new NotifyIcon{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),Visible=true,ContextMenuStrip=menu};
   icon.DoubleClick+=delegate{if(!exiting&&!preview)Launch("CallPanelV39.exe","--settings");};
   icon.BalloonTipClicked+=delegate{if(!preview&&!exiting)Launch("CallPanelV39.exe","--settings");};RefreshLabels();timer.Tick+=delegate{Tick();};timer.Start();
   if(!preview)ThreadPool.QueueUserWorkItem(delegate{
    for(int attempt=0;attempt<2&&!closed&&!exiting;attempt++){
     try{availableUpdate=UpdateClient.CheckAtStartup(Root);break;}
     catch{if(attempt==0)for(int i=0;i<15&&!closed&&!exiting;i++)Thread.Sleep(1000);}
    }
   });

  }
  void RefreshLabels(){
   var current=WakeSettings.Read();english=WakeSettings.PhraseLanguage(current.Phrase)!="ru";if(icon.Visible!=(preview||current.TrayVisible))icon.Visible=preview||current.TrayVisible;
   string raw="starting";if(preview)raw="listening";else try{raw=File.ReadAllText(StatePath).Trim();}catch{}
   string state=exiting?T("Завершение","Stopping"):raw=="listening"?T("Ожидание фразы","Listening for wake phrase"):raw=="call"?T(current.VoiceMic?"Звонок · голосовые команды":"Звонок · микрофон свободен",current.VoiceMic?"Call · voice commands":"Call active"):raw=="connecting"?T("Подключение","Connecting"):raw=="paused"?T("Распознавание приостановлено","Listening paused"):raw=="error"?T("Ошибка · повтор","Error · retrying"):T("Запуск","Starting");
   string label="DotWake · "+state;if(status.Text!=label)status.Text=label;string tip=label.Length<=63?label:label.Substring(0,63);if(icon.Text!=tip)icon.Text=tip;
   settings.Text=T("Настройки","Settings");calibrate.Text=T("Калибровка кнопки","Calibrate call button");debug.Text=T("Диагностика речи","Speech diagnostics");openPanel.Text=T("Открыть панель","Open panel");quit.Text=T("Завершить DotWake","Quit DotWake");
   settings.Enabled=calibrate.Enabled=debug.Enabled=openPanel.Enabled=quit.Enabled=!exiting;
   string tag=availableUpdate;updateNotice.Visible=!String.IsNullOrEmpty(tag);updateNotice.Text=T("Доступно обновление ","Update available ")+tag;
   if(!notified&&!exiting&&icon.Visible&&!String.IsNullOrEmpty(tag)){notified=true;icon.ShowBalloonTip(5000,"DotWake "+tag,T("Доступна новая версия. Открой настройки, вкладка «Приложение».","A new version is available. Open Settings, App tab."),ToolTipIcon.Info);}
  }
  void Launch(string exe,string args){
   try{Process.Start(new ProcessStartInfo{FileName=exe=="powershell.exe"?exe:Path.Combine(Root,exe),Arguments=args,UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Root});}
   catch(Exception ex){MessageBox.Show(ex.Message,"DotWake");}
  }
  void RequestExit(){
   if(preview){ExitThread();return;}if(exiting)return;
   exiting=true;stopAt=DateTime.UtcNow;StartupOptions.StopWatcher();
   try{if(owner!=null&&!owner.HasExited&&OwnPython(owner))using(var signal=EventWaitHandle.OpenExisting(@"Local\DotWake.StopListener"))signal.Set();}catch{}
   RefreshLabels();
  }
  void Tick(){
   if(closed)return;if(preview){RefreshLabels();return;}
   bool alive=false;try{alive=owner!=null&&!owner.HasExited&&OwnPython(owner);}catch{}
   if(exiting&&alive&&(DateTime.UtcNow-stopAt).TotalSeconds>12){try{owner.Kill();}catch{}}
   if(!alive){
    if(exiting)CloseOwnHelpers();
    ExitThread();return;
   }
   RefreshLabels();
  }
  static void CloseOwnHelpers(){
   // Only binaries belonging to this installation. Never touch ChatGPT or other Python installs.
   foreach(string name in new[]{"CallPanelV39","CallPanelV38","WakeState","WakeRefreshTransparentV2","HiddenCallControl","ParkChatWindow","DotWakeListener","python","pythonw"}){
    foreach(var p in Process.GetProcessesByName(name))using(p){
     if(!OwnHelper(p)&&!OwnPython(p))continue;
     try{if(p.MainWindowHandle!=IntPtr.Zero){p.CloseMainWindow();if(p.WaitForExit(500))continue;}p.Kill();}catch{}
    }
   }
  }
  protected override void ExitThreadCore(){if(closed)return;closed=true;timer.Stop();timer.Dispose();icon.Visible=false;icon.Dispose();menu.Dispose();if(owner!=null)owner.Dispose();base.ExitThreadCore();}
 }
 sealed class TrayRenderer:ToolStripProfessionalRenderer{
  static readonly Color Bg=Color.FromArgb(32,32,32),Field=Color.FromArgb(48,48,48),Ink=Color.FromArgb(244,244,244),Muted=Color.FromArgb(180,180,180);
  public TrayRenderer():base(new TrayColors()){RoundedEdges=false;}
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=e.Item.Enabled?Ink:Muted;base.OnRenderItemText(e);}
  sealed class TrayColors:ProfessionalColorTable{
   public override Color ToolStripDropDownBackground{get{return Bg;}}public override Color MenuItemSelected{get{return Field;}}public override Color MenuItemBorder{get{return Field;}}
   public override Color ImageMarginGradientBegin{get{return Bg;}}public override Color ImageMarginGradientMiddle{get{return Bg;}}public override Color ImageMarginGradientEnd{get{return Bg;}}
  }
 }
}
