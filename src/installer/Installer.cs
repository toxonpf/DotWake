using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;

static class Installer {
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length==4&&args[0]=="--update"){
   try{
    string target=Path.GetFullPath(args[1]);string marker=Path.Combine(target,".dotwake-install");
    if(!File.Exists(marker)||File.ReadAllText(marker).Trim()!="installed"||!File.Exists(Path.Combine(target,"CallPanelV39.exe")))throw new Exception("Existing DotWake installation not found.");
    string version;using(var payload=Assembly.GetExecutingAssembly().GetManifestResourceStream("DotWake.Payload"))using(var zip=new ZipArchive(payload,ZipArchiveMode.Read))using(var reader=new StreamReader(zip.GetEntry("version.txt").Open()))version=reader.ReadToEnd().Trim();
    if(args[2]!="v"+version)throw new Exception("Downloaded installer version does not match release.");
    string old=File.ReadAllText(Path.Combine(target,"version.txt")).Trim();Version a,b;bool ab=version.EndsWith("-beta"),bb=old.EndsWith("-beta");if(!Version.TryParse(version.Replace("-beta",""),out a)||!Version.TryParse(old.Replace("-beta",""),out b)||a.CompareTo(b)<0||(a==b&&(!bb||ab)))throw new Exception("Installer is not newer than the installed version.");
    using(var wizard=new Wizard(false,target,args[3]=="en"))Application.Run(wizard);return 0;
   }catch(Exception ex){MessageBox.Show(ex.Message,"DotWake",MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
  }
  if(args.Length==1&&args[0]=="--verify"){using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("DotWake.Payload"))using(var z=new ZipArchive(s,ZipArchiveMode.Read))return z.GetEntry("version.txt")!=null&&z.GetEntry("Install.ps1")!=null&&z.GetEntry("Uninstall.ps1")!=null&&z.GetEntry("CallPanelV39.exe")!=null&&z.GetEntry("DotWakeTray.exe")!=null&&z.GetEntry("offline-model.zip")!=null&&z.GetEntry("offline-model-en.zip")!=null&&z.GetEntry("offline-model-ja.zip")!=null&&z.GetEntry("offline-model-license.txt")!=null&&z.GetEntry("offline-python-runtime.zip")!=null&&z.GetEntry("settings.txt")==null&&z.GetEntry("call-button.json")==null?0:1;}
  using(var f=new Wizard(args.Length==1&&(args[0]=="--preview"||args[0]=="--test-voice"||args[0]=="--render-motion-test"||args[0]=="--render-local-docs"||args[0]=="--render-local-docs-ru"))){
   if(args.Length==1&&(args[0]=="--render-preview"||args[0]=="--render-preview-ru")){if(args[0]=="--render-preview-ru")f.SetLocale(false);f.RenderPreviews();return 0;}if(args.Length==1&&args[0]=="--test-folders"){f.TestFolders();return 0;}if(args.Length==1&&args[0]=="--test-voice"){try{f.TestVoice();return 0;}catch(Exception ex){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-test-error.txt"),ex.ToString());return 1;}}if(args.Length==1&&args[0]=="--test-public-motion"){f.TestPublicMotion();return 0;}if(args.Length==1&&args[0]=="--render-motion-test"){f.RenderMotionTest();return 0;}if(args.Length==1&&(args[0]=="--render-local-docs"||args[0]=="--render-local-docs-ru")){if(args[0]=="--render-local-docs-ru")f.SetLocale(false);f.RenderLocalDocs();return 0;}
   Application.Run(f);
  }return 0;
 }
}
sealed class Wizard : Form {
 static readonly Color Bg=Color.FromArgb(32,32,32), Side=Color.FromArgb(40,40,40), Field=Color.FromArgb(48,48,48), Ink=Color.FromArgb(244,244,244), Muted=Color.FromArgb(180,180,180), Accent=Color.FromArgb(242,242,242), Edge=Color.FromArgb(64,64,64);
 bool english=true; string T(string ru,string en){return english?en:ru;} BrandPanel brand; Button languageButton; readonly Panel content=new Panel(); PageTransition transition; bool rendering;
 readonly Label footer=new Label();
 readonly Button back,next,close; Button windowClose;
 [DllImport("user32.dll")] static extern bool ReleaseCapture(); [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp);
 void DragWindow(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);}}
 int page=0,stage=0;bool installing,success;
 string destination=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DotWake");
 string name="Dot",phrase="hey dot",mutePhrase="dot microphone off",unmutePhrase="dot microphone on";bool startup,voiceMic=true;
 Label statusLine,stepLine;ProgressStrip progress;TextBox details;
 readonly StringBuilder log=new StringBuilder();
 readonly string[] ruStages={"Подготавливаем файлы","Копируем приложение","Распаковываем встроенный Python","Проверяем библиотеки","Распаковываем модели речи","Проверяем распознавание","Создаём ярлыки","Готово"}; readonly string[] enStages={"Preparing files","Copying DotWake","Unpacking bundled Python","Checking dependencies","Unpacking speech models","Testing recognition","Creating shortcuts","Done"}; string[] stages {get{return english?enStages:ruStages;}}
 readonly bool demo,autoUpdate;bool inPlace; public Wizard(bool preview=false,string updateTarget=null,bool updateEnglish=true){demo=preview;autoUpdate=updateTarget!=null;if(autoUpdate){destination=updateTarget;english=updateEnglish;inPlace=true;}if(!demo){try{var saved=File.ReadAllLines(Path.Combine(destination,"settings.txt"),Encoding.UTF8);if(saved.Length==3){name=saved[1];phrase=saved[2];}}catch{}VoicePhrases.Read(destination,phrase,out voiceMic,out mutePhrase,out unmutePhrase);}
  Text="DotWake Setup";StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.None;ClientSize=new Size(840,500);MinimumSize=Size;MaximizeBox=false;BackColor=Bg;ForeColor=Ink;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;DoubleBuffered=true;
  var sidebar=new BrandPanel();brand=sidebar;sidebar.Bounds=new Rectangle(0,0,272,500);sidebar.Page=()=>page==4?1:page==5?3:page;sidebar.LocalArt=File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"local-avatar.png"));Controls.Add(sidebar);sidebar.MouseDown+=DragWindow;
  content.Bounds=new Rectangle(294,18,500,410);content.BackColor=Bg;Controls.Add(content);content.MouseDown+=DragWindow;
  footer.Bounds=new Rectangle(308,453,155,26);footer.ForeColor=Muted;footer.Font=new Font("Segoe UI",9);Controls.Add(footer);
  back=MakeButton(T("Назад","Back"),new Rectangle(582,440,104,44),false);next=MakeButton(T("Далее","Next"),new Rectangle(696,440,122,44),true);close=MakeButton(T("Отмена","Cancel"),new Rectangle(470,440,104,44),false);Controls.AddRange(new Control[]{back,next,close});
  back.Click+=delegate{if(page==5){CalibrationBack();}else if(page==4){ShowPage(1);}else if(page==1){StoreFields();ShowPage(0);}};
  close.Click+=delegate{if(page==5){CancelCalibration();}else if(page==4){ShowPage(1);}else if(!installing)Close();};next.Click+=delegate{Advance();};
  FormClosing+=delegate(object sender,FormClosingEventArgs e){if(installing){e.Cancel=true;return;}StopCalibrationTimer();calEpoch++;};
  windowClose=MakeButton("×",new Rectangle(796,6,34,30),false);windowClose.AccessibleName=T("Закрыть мастер","Close setup");windowClose.FlatAppearance.BorderSize=0;windowClose.BackColor=Bg;windowClose.Click+=delegate{if(!installing)Close();};Controls.Add(windowClose);windowClose.BringToFront();languageButton=MakeButton("RU",new Rectangle(205,25,48,29),false);languageButton.Font=new Font("Segoe UI",9);languageButton.Click+=delegate{if(installing||(page==5&&(calStage==1||calStage==5)))return;if(page==1)StoreFields();english=!english;if(phrase=="hey dot"||phrase=="привет дот"){bool defaults=VoicePhrases.AreDefaults(phrase,mutePhrase,unmutePhrase);phrase=english?"hey dot":"привет дот";if(defaults){var d=VoicePhrases.Defaults(phrase);mutePhrase=d[0];unmutePhrase=d[1];}}ShowPage(page);};brand.Controls.Add(languageButton);languageButton.BringToFront();AcceptButton=next;CancelButton=close;using(var p=Rounded(new RectangleF(0,0,Width,Height),20))Region=new Region(p);Resize+=delegate{if(Width>40&&Height>40){using(var p=Rounded(new RectangleF(0,0,Width,Height),20)){if(Region!=null)Region.Dispose();Region=new Region(p);}}};ShowPage(0);if(autoUpdate)Shown+=delegate{installing=true;stage=0;ShowPage(2);Task.Factory.StartNew(Install);};
 }
 static Button MakeButton(string caption,Rectangle rect,bool main){
  var b=new QuietButton{Text=caption,Bounds=rect,FlatStyle=FlatStyle.Flat,BackColor=main?Accent:Field,ForeColor=main?Bg:Ink,Font=new Font("Segoe UI Semibold",10,FontStyle.Regular),UseVisualStyleBackColor=false};
  b.FlatAppearance.BorderSize=main?0:1;b.FlatAppearance.BorderColor=Edge;b.FlatAppearance.MouseOverBackColor=main?Color.FromArgb(218,218,218):Edge;b.FlatAppearance.MouseDownBackColor=Color.FromArgb(100,100,100);using(var round=new GraphicsPath()){int d=12;round.AddArc(0,0,d,d,180,90);round.AddArc(b.Width-d,0,d,d,270,90);round.AddArc(b.Width-d,b.Height-d,d,d,0,90);round.AddArc(0,b.Height-d,d,d,90,90);round.CloseFigure();b.Region=new Region(round);}return b;
 }
 Label LabelAt(string v,int x,int y,int w,int h,int size,bool bold=false,Color? color=null){
  var l=new Label{Text=v,Bounds=new Rectangle(x,y,w,h),Font=new Font(bold?"Segoe UI Semibold":"Segoe UI",size,FontStyle.Regular),ForeColor=color??Ink,BackColor=Bg};content.Controls.Add(l);return l;
 }
 TextBox Box(string v,int x,int y,int w){
  var frame=new FieldFrame{Bounds=new Rectangle(x,y,w,36)};var t=new TextBox{Text=v,Bounds=new Rectangle(12,8,w-24,22),Font=new Font("Segoe UI",10.5f),ForeColor=Ink,BackColor=Field,BorderStyle=BorderStyle.None};frame.Controls.Add(t);content.Controls.Add(frame);return t;
 }
 void Header(string tag,string title,string sub){LabelAt(tag,14,14,480,24,10,false,Muted);LabelAt(title,12,44,495,51,25,true);LabelAt(sub,14,98,486,57,11,false,Muted);}
 TextBox pathBox,nameBox,phraseBox,muteBox,unmuteBox;CheckBox startBox,voiceBox;
 void StoreFields(){if(pathBox!=null&&!pathBox.IsDisposed){destination=pathBox.Text.Trim();name=nameBox.Text.Trim();phrase=phraseBox.Text.Trim();startup=startBox.Checked;mutePhrase=muteBox.Text.Trim();unmutePhrase=unmuteBox.Text.Trim();voiceMic=voiceBox.Checked;}}
 void ShowPage(int p){
  Bitmap oldFrame=null;int direction=p>page?1:-1;if(transition!=null){transition.Dispose();transition=null;}if(Visible&&!rendering&&page!=p)oldFrame=CaptureContent();page=p;brand.English=english;languageButton.Text=english?"RU":"EN";languageButton.AccessibleName=english?"Switch to Russian":"Переключить на английский";languageButton.Enabled=!installing&&!(page==5&&(calStage==1||calStage==5));back.Text=T("Назад","Back");close.Text=T("Отмена","Cancel");windowClose.AccessibleName=T("Закрыть мастер","Close setup");windowClose.Enabled=!installing;content.SuspendLayout();while(content.Controls.Count>0){var c=content.Controls[0];content.Controls.Remove(c);c.Dispose();}
  footer.Text=demo?T("Предпросмотр","Preview"):"DotWake · Beta";back.Visible=p==1||p==4;close.Visible=p<2||p==4;next.Visible=true;next.Enabled=true;
  if(p==0){
   Header(T("Установка · 1 из 4","Setup · 1 of 4"),T("Позови Dot голосом","Call Dot by voice"),T("Назови свою фразу, и ChatGPT откроет голосовой звонок.","Say your wake phrase to start a voice call in ChatGPT."));
   LabelAt(T("Распознавание на компьютере","Speech recognition on your device"),14,176,460,30,13,true);
   LabelAt(T("DotWake распознаёт вызов и, по желанию, команды микрофона. Записи не сохраняются.","DotWake recognizes wake and optional microphone commands locally. No audio is saved."),14,209,480,48,11,false,Muted);
   LabelAt(T("Что понадобится","Requirements"),14,274,465,30,13,true);
   LabelAt(T("Windows x64  ·  ChatGPT с Dot\r\nPython, модели и библиотеки уже внутри.","Windows x64 · ChatGPT with Dot\r\nPython, speech models and libraries included."),14,308,480,58,11,false,Muted);
   next.Text=T("Начать","Get started");
  }else if(p==1){
   Header(T("Установка · 2 из 4","Setup · 2 of 4"),T("Настрой DotWake","Set up DotWake"),T("Имя, фразы вызова и микрофона. Настройки можно изменить позже.","Choose the folder, name, wake and microphone phrases."));
   LabelAt(T("Папка установки","Installation folder"),14,151,480,24,10,true);
   pathBox=Box(destination,14,178,426);
   var browse=MakeButton("…",new Rectangle(449,178,49,36),false);browse.AccessibleName=T("Выбрать папку","Browse folders");content.Controls.Add(browse);browse.Click+=delegate{BeginFolderPicker();};
   LabelAt(T("Имя на виджете","Display name"),14,221,225,24,10,true);LabelAt(T("Фраза вызова","Wake phrase"),258,221,240,24,10,true);
   nameBox=Box(name,14,247,228);phraseBox=Box(phrase,258,247,240);nameBox.MaxLength=60;phraseBox.MaxLength=100;
   var muteLabel=LabelAt(T("Фраза выключения микрофона","Mute microphone phrase"),14,319,228,24,10,true);var unmuteLabel=LabelAt(T("Фраза включения микрофона","Unmute microphone phrase"),258,319,240,24,10,true);
   muteBox=Box(mutePhrase,14,343,228);unmuteBox=Box(unmutePhrase,258,343,240);muteBox.MaxLength=unmuteBox.MaxLength=100;muteBox.AccessibleName=T("Фраза выключения микрофона","Mute microphone phrase");unmuteBox.AccessibleName=T("Фраза включения микрофона","Unmute microphone phrase");
   string priorPhrase=phraseBox.Text;phraseBox.TextChanged+=delegate{if(VoicePhrases.Language(priorPhrase)!=VoicePhrases.Language(phraseBox.Text)&&VoicePhrases.AreDefaults(priorPhrase,muteBox.Text,unmuteBox.Text)){var d=VoicePhrases.Defaults(phraseBox.Text);muteBox.Text=d[0];unmuteBox.Text=d[1];}priorPhrase=phraseBox.Text;};
   startBox=new CheckBox{Text=T("Запускать с Windows","Start with Windows"),Bounds=new Rectangle(14,284,224,30),ForeColor=Ink,BackColor=Bg,Checked=startup,Font=new Font("Segoe UI",10)};content.Controls.Add(startBox);
   voiceBox=new CheckBox{Text=T("Голосовое управление микрофоном","Voice microphone control"),Bounds=new Rectangle(258,284,240,32),ForeColor=Ink,BackColor=Bg,Checked=voiceMic,Font=new Font("Segoe UI",9)};content.Controls.Add(voiceBox);
   var voiceHint=LabelAt(T("Все фразы на одном языке: русский, английский или японский.","Use one language for all phrases: English, Russian or Japanese."),14,384,484,24,9,false,Muted);Action voiceVisibility=delegate{foreach(Control c in new Control[]{muteLabel,unmuteLabel,muteBox.Parent,unmuteBox.Parent,voiceHint})c.Visible=voiceBox.Checked;};voiceBox.CheckedChanged+=delegate{voiceVisibility();};voiceVisibility();next.Text=T("Установить","Install");
  }else if(p==4){BuildFolderPicker();}else if(p==2){
   Header(T("Установка · 3 из 4","Setup · 3 of 4"),inPlace?T("Обновляем DotWake","Updating DotWake"):T("Устанавливаем DotWake","Installing DotWake"),T("Python, библиотеки и модели устанавливаются автоматически.","Setup installs the bundled Python, dependencies and speech models."));
   statusLine=LabelAt(stages[Math.Min(stage,7)],14,166,484,34,15,true);
   progress=new ProgressStrip{Bounds=new Rectangle(14,210,484,10),Stage=stage};content.Controls.Add(progress);
   stepLine=LabelAt(T("Этап ","Step ")+Math.Min(stage+1,7)+T(" из 7"," of 7"),14,236,484,27,10,false,Muted);
   details=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,WordWrap=true,Bounds=new Rectangle(14,286,484,104),BackColor=Field,ForeColor=Muted,Font=new Font("Consolas",9),BorderStyle=BorderStyle.FixedSingle,Visible=false};content.Controls.Add(details);
   var detailButton=MakeButton(T("Подробности","Details"),new Rectangle(14,247+24,125,32),false);content.Controls.Add(detailButton);detailButton.Click+=delegate{details.Visible=!details.Visible;detailButton.Text=details.Visible?T("Скрыть","Hide"):T("Подробности","Details");if(details.Visible)details.Text=log.ToString();};
   details.Top=314;details.Height=79;next.Text=T("Установка","Installing");next.Enabled=false;close.Visible=false;
  }else if(p==5){BuildCalibrationPage();}else{
   Header(success?T("Установка · 4 из 4","Setup · 4 of 4"):T("Установка · Ошибка","Setup · Error"),success?(inPlace?T("DotWake обновлён","DotWake updated"):T("DotWake установлен","DotWake is installed")):T("Не удалось установить","Installation couldn't finish"),success?(inPlace?T("Готово. Переустанавливать и калибровать не нужно.","Done. No reinstall or calibration needed."):T("Остался один шаг: открыть чат Dot и настроить кнопку звонка.","One step left: open your Dot chat and calibrate its call button.")):T("Установщик остановлен. Текущая рабочая установка не изменена.","Setup has stopped. Your existing installation was not changed."));
   if(success&&inPlace){LabelAt(T("DotWake обновлён. Настройки, калибровка и автозапуск сохранены.","DotWake is updated. Settings, calibration and startup are preserved."),14,170,480,70,14,true);LabelAt(T("Если слушатель работал до обновления, он запущен снова. Звонок ChatGPT не закрывался.","If the listener was running, it has restarted. The ChatGPT call was not ended."),14,247,480,76,11,false,Muted);}else if(success){LabelAt(T("1. Открой нужный чат Dot в ChatGPT.","1. Open the Dot chat in ChatGPT."),14,170,480,30,11,true);LabelAt(T("2. Нажми «Калибровка» и следуй инструкции.","2. Select Calibrate and follow the instructions."),14,208,480,30,11,true);LabelAt(T("3. Запусти голосовой триггер через меню Пуск.","3. Start the voice listener from the Start menu."),14,246,480,30,11,true);var cal=MakeButton(T("Калибровка","Calibrate"),new Rectangle(14,303,160,38),true);content.Controls.Add(cal);var start=MakeButton(T("Запустить","Start listener"),new Rectangle(190,303,160,38),true);content.Controls.Add(start);start.Click+=delegate{if(!demo)StartListener();};cal.Click+=delegate{OpenCalibration();};LabelAt(T("Управление и настройки доступны в меню Пуск → DotWake.","Find controls and settings in Start menu → DotWake."),14,356,480,42,10,false,Muted);}
   else{var error=new TextBox{Text=log.ToString(),Bounds=new Rectangle(14,162,484,223),ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Field,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};content.Controls.Add(error);error.SelectionStart=error.TextLength;error.ScrollToCaret();}
   next.Text=T("Закрыть","Close");
  }
  CancelButton=(p==4||p==5)?back:close;content.ResumeLayout(true);Invalidate(true);if(oldFrame!=null){var newFrame=CaptureContent();transition=new PageTransition(oldFrame,newFrame,direction);transition.Bounds=content.ClientRectangle;content.Controls.Add(transition);transition.BringToFront();transition.Finished+=delegate{if(transition!=null){var t=transition;transition=null;t.Dispose();}};}
 }
 // Keep folder navigation inside the wizard and show the exact installation target.
 string folderDirectory;
 TextBox folderAddress;
 ListBox folderList;
 Label folderHint;
 Button folderUp;
 sealed class FolderRow {
  public readonly string PathName,Caption;public readonly bool Drive;
  public FolderRow(string path,string title,bool drive=false){PathName=path;Caption=title;Drive=drive;}
  public override string ToString(){return Caption;}
 }
 static string DestinationFor(string parent){
  var full=Path.GetFullPath(parent);
  return String.Equals(Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)),"DotWake",StringComparison.OrdinalIgnoreCase)?full:Path.Combine(full,"DotWake");
 }
 void BeginFolderPicker(){
  StoreFields();folderDirectory=null;
  try{
   string p=Path.GetFullPath(destination);
   if(String.Equals(Path.GetFileName(p.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)),"DotWake",StringComparison.OrdinalIgnoreCase))p=Path.GetDirectoryName(p);
   while(!String.IsNullOrEmpty(p)&&!Directory.Exists(p))p=Path.GetDirectoryName(p);
   folderDirectory=p;
  }catch{}
  if(String.IsNullOrEmpty(folderDirectory))folderDirectory=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  ShowPage(4);
 }
 void BuildFolderPicker(){
  LabelAt(T("Установка · 2 из 4","Setup · 2 of 4"),14,14,480,24,10,false,Muted);
  LabelAt(T("Папка установки","Choose a folder"),12,44,495,51,25,true);
  LabelAt(T("Выбери диск или папку. Двойной щелчок открывает её.","Select a drive or folder. Double-click to open it."),14,98,484,42,11,false,Muted);
  folderUp=MakeButton(T("Вверх","Up"),new Rectangle(14,142,70,36),false);content.Controls.Add(folderUp);
  var drives=MakeButton(T("Диски","Drives"),new Rectangle(92,142,76,36),false);content.Controls.Add(drives);
  folderAddress=Box("",176,142,255);folderAddress.AccessibleName=T("Путь к папке","Folder path");
  var go=MakeButton(T("ОК","Go"),new Rectangle(439,142,59,36),false);content.Controls.Add(go);
  folderList=new ListBox{Bounds=new Rectangle(14,190,484,160),BackColor=Field,ForeColor=Ink,Font=new Font("Segoe UI",10),BorderStyle=BorderStyle.FixedSingle,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=30,IntegralHeight=false,AccessibleName=T("Папки и диски","Folders and drives")};
  content.Controls.Add(folderList);
  folderHint=LabelAt("",14,358,484,44,10,false,Muted);
  folderList.DrawItem+=DrawFolderRow;folderList.SelectedIndexChanged+=delegate{UpdateFolderHint();};
  folderList.DoubleClick+=delegate{OpenFolderRow();};
  folderList.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;OpenFolderRow();}};
  folderAddress.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;NavigateFolder(folderAddress.Text.Trim());}};
  folderUp.Click+=delegate{if(folderDirectory!=null){string current=folderDirectory.TrimEnd(Path.DirectorySeparatorChar);NavigateFolder(String.Equals(current,Path.GetPathRoot(folderDirectory).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)?null:Path.GetDirectoryName(current));}};
  drives.Click+=delegate{NavigateFolder(null);};go.Click+=delegate{NavigateFolder(folderAddress.Text.Trim());};
  next.Text=T("Выбрать","Choose folder");close.Visible=false;
  var initial=folderDirectory;folderDirectory=null;
  if(!NavigateFolder(initial))NavigateFolder(null);
 }
 bool NavigateFolder(string path){
  try{
   var rows=new System.Collections.Generic.List<FolderRow>();
   string current=null;
   if(String.IsNullOrWhiteSpace(path)){
    foreach(var d in DriveInfo.GetDrives())rows.Add(new FolderRow(d.Name,d.Name,true));
 }else{
    current=Path.GetFullPath(path);
    if(!Directory.Exists(current))throw new DirectoryNotFoundException();
    foreach(var d in new DirectoryInfo(current).GetDirectories()){
     if((d.Attributes & (FileAttributes.Hidden|FileAttributes.System))==0)rows.Add(new FolderRow(d.FullName,d.Name));
    }
    rows.Sort((a,b)=>StringComparer.CurrentCultureIgnoreCase.Compare(a.Caption,b.Caption));
   }
   folderDirectory=current;
   folderList.BeginUpdate();try{folderList.Items.Clear();foreach(var row in rows)folderList.Items.Add(row);}finally{folderList.EndUpdate();}
   folderAddress.Text=folderDirectory??"";folderUp.Enabled=folderDirectory!=null;UpdateFolderHint();return true;
  }catch{
   folderHint.Text=T("Не удалось открыть папку. Проверь путь или выбери другой диск.","Can't open this folder. Check the path or choose another drive.");return false;
  }
 }
 void DrawFolderRow(object sender,DrawItemEventArgs e){
  if(e.Index<0)return;var row=(FolderRow)folderList.Items[e.Index];var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  bool selected=(e.State&DrawItemState.Selected)!=0;
  using(var b=new SolidBrush(selected?Color.FromArgb(68,68,68):Field))g.FillRectangle(b,e.Bounds);
  float x=e.Bounds.X+12,y=e.Bounds.Y+e.Bounds.Height/2f;
  using(var pen=new Pen(selected?Ink:Muted,1.5f)){
   pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
   if(row.Drive){g.DrawRectangle(pen,x,y-6,16,12);g.DrawLine(pen,x+3,y+2,x+7,y+2);}
   else{g.DrawLines(pen,new[]{new PointF(x,y+6),new PointF(x,y-6),new PointF(x+6,y-6),new PointF(x+8,y-3),new PointF(x+16,y-3),new PointF(x+16,y+6),new PointF(x,y+6)});}
  }
  TextRenderer.DrawText(g,row.Caption,folderList.Font,new Rectangle(e.Bounds.X+38,e.Bounds.Y,e.Bounds.Width-64,e.Bounds.Height),Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
  using(var pen=new Pen(Muted,1.3f)){float right=e.Bounds.Right-13;g.DrawLines(pen,new[]{new PointF(right-4,y-4),new PointF(right,y),new PointF(right-4,y+4)});}
  if((e.State&DrawItemState.Focus)!=0&&selected){using(var p=new Pen(Muted)){p.DashStyle=DashStyle.Dot;g.DrawRectangle(p,e.Bounds.X+1,e.Bounds.Y+1,e.Bounds.Width-3,e.Bounds.Height-3);}}
 }
 string SelectedFolder(){var row=folderList.SelectedItem as FolderRow;return row==null?folderDirectory:row.PathName;}
 void OpenFolderRow(){var row=folderList.SelectedItem as FolderRow;if(row!=null)NavigateFolder(row.PathName);}
 void UpdateFolderHint(){
  string chosen=SelectedFolder();next.Enabled=!String.IsNullOrEmpty(chosen);
  folderHint.Text=chosen==null?T("Выбери диск для продолжения.","Choose a drive to continue."):T("Установка в:","Install to:")+"\r\n"+DestinationFor(chosen);
 }
 void UseFolder(){
  string chosen=SelectedFolder();if(String.IsNullOrEmpty(chosen))return;
  if(!Directory.Exists(chosen)){folderHint.Text=T("Папка недоступна.","This folder is unavailable.");return;}
  destination=DestinationFor(chosen);ShowPage(1);
 }
 public void TestVoice(){
  rendering=true;ShowPage(1);
  if(!VoicePhrases.Valid(phraseBox.Text,muteBox.Text,unmuteBox.Text))throw new Exception("Invalid default microphone phrases");
  phraseBox.Text="привет дот";
  if(muteBox.Text!="дот выключи микрофон"||unmuteBox.Text!="дот включи микрофон")throw new Exception("Language defaults not changed");
  muteBox.Text="выключи звук";unmuteBox.Text="включи звук";voiceBox.Checked=false; if(muteBox.Parent.Visible||unmuteBox.Parent.Visible)throw new Exception("Disabled voice options visible");StoreFields();ShowPage(0);ShowPage(1);
  if(muteBox.Text!="выключи звук"||unmuteBox.Text!="включи звук"||voiceBox.Checked)throw new Exception("Custom microphone phrases lost");
  if(VoicePhrases.Valid(phraseBox.Text,muteBox.Text,muteBox.Text)||VoicePhrases.Valid("hey dot",muteBox.Text,unmuteBox.Text))throw new Exception("Invalid phrases accepted");
  foreach(Control c in new Control[]{muteBox.Parent,unmuteBox.Parent,voiceBox,startBox})if(c.Bottom>content.Height||c.Right>content.Width)throw new Exception("Microphone preferences control clipped");
 }
 public void TestFolders(){
  rendering=true;destination=Path.Combine(Path.GetTempPath(),"DotWake");ShowPage(1);
  nameBox.Text="Test name";phraseBox.Text="hey dot";startBox.Checked=true;BeginFolderPicker();
  if(page!=4||folderDirectory==null||!next.Enabled)throw new Exception("Folder picker did not open.");
  if(!NavigateFolder(null)||folderList.Items.Count==0||next.Enabled)throw new Exception("Drive list invalid.");
  if(!NavigateFolder(Path.GetTempPath()))throw new Exception("Cannot navigate to temp.");
  folderList.ClearSelected();string expected=DestinationFor(Path.GetTempPath());UseFolder();
  if(page!=1||pathBox.Text!=expected||nameBox.Text!="Test name"||phraseBox.Text!="hey dot"||!startBox.Checked)throw new Exception("Selection did not preserve options.");
  BeginFolderPicker();if(NavigateFolder(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString())))throw new Exception("Accepted invalid directory.");
  ShowPage(1);if(pathBox.Text!=expected)throw new Exception("Back changed installation folder.");
 }
 static bool ExistingDotWake(string dest){return File.Exists(Path.Combine(dest,".dotwake-install"))||(File.Exists(Path.Combine(dest,"WakeBackground.pyw"))&&(File.Exists(Path.Combine(dest,"CallPanelV39.exe"))||File.Exists(Path.Combine(dest,"CallPanelV38.exe")))&&File.Exists(Path.Combine(dest,"requirements.txt")));}
 void Advance(){
  if(page==5){CalibrationNext();return;}if(page==0){ShowPage(1);return;}if(page==4){UseFolder();return;}if(page==3){Close();return;}if(page!=1)return;
  StoreFields();try{
   destination=Path.GetFullPath(destination);
   if(!demo&&Directory.Exists(destination)&&Directory.GetFileSystemEntries(destination).Length>0){if(!ExistingDotWake(destination))throw new Exception(T("Выбери новую пустую папку или существующую установку DotWake.","Choose an empty folder or an existing DotWake installation."));if(MessageBox.Show(this,T("Обновить или восстановить DotWake в этой папке? Имя, фраза и калибровка сохранятся.","Update or repair DotWake in this folder? Existing preferences and calibration will be preserved."),T("Восстановление установки","Repair installation"),MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;}
   if(String.IsNullOrWhiteSpace(name)||name.Length>60)throw new Exception(T("Введите имя, не длиннее 60 символов.","Enter a display name of up to 60 characters."));
   phrase=Regex.Replace(phrase.Normalize(NormalizationForm.FormKC).ToLowerInvariant(),@"[\s,、]+"," ").Trim();
   if(!Regex.IsMatch(phrase,@"^(?:[a-z]+( [a-z]+){0,9}|[а-яё]+( [а-яё]+){0,9}|[\u3041-\u3096\u3099-\u309f\u30a1-\u30fa\u30fc-\u30ff\u3400-\u4dbf\u4e00-\u9fff々〆]+( [\u3041-\u3096\u3099-\u309f\u30a1-\u30fa\u30fc-\u30ff\u3400-\u4dbf\u4e00-\u9fff々〆]+){0,9})$")||phrase.Length>100)throw new Exception(T("Введите английскую, русскую или японскую фразу.","Enter an English, Russian or Japanese wake phrase."));
   if(!voiceMic&&!VoicePhrases.Valid(phrase,mutePhrase,unmutePhrase)){var defaults=VoicePhrases.Defaults(phrase);mutePhrase=defaults[0];unmutePhrase=defaults[1];}if(!VoicePhrases.Valid(phrase,mutePhrase,unmutePhrase))throw new Exception(T("Укажите две разные фразы микрофона на языке вызова.","Use two distinct microphone phrases in the wake phrase language."));
    inPlace=File.Exists(Path.Combine(destination,".dotwake-install"))&&File.ReadAllText(Path.Combine(destination,".dotwake-install")).Trim()=="installed";installing=true;stage=0;log.Clear();ShowPage(2);if(demo){var timer=new Timer{Interval=450};timer.Tick+=delegate{stage++;if(stage<=7){statusLine.Text=stages[stage];stepLine.Text=T("Этап ","Step ")+Math.Min(stage+1,7)+T(" из 7"," of 7");progress.Stage=stage;progress.Invalidate();}if(stage>=7){timer.Stop();timer.Dispose();installing=false;success=true;ShowPage(3);}};timer.Start();}else Task.Factory.StartNew(Install);
  }catch(Exception ex){MessageBox.Show(this,ex.Message,T("Параметры установки","Setup options"),MessageBoxButtons.OK,MessageBoxIcon.Information);}
 }
 int calStage,calSeconds,calEpoch; Timer calTimer; Label calCount; Panel calFill;
 string calName="",calWindow="",calEncoded="",calError="";
 void OpenCalibration(){StopCalibrationTimer();calEpoch++;calStage=0;calName=calWindow=calEncoded=calError="";ShowPage(5);}
 void StopCalibrationTimer(){if(calTimer!=null){calTimer.Stop();calTimer.Dispose();calTimer=null;}}
 void CancelCalibration(){StopCalibrationTimer();calEpoch++;ShowPage(3);}
 void CalibrationBack(){
  if(calStage==1||calStage==2||calStage==3){StopCalibrationTimer();calEpoch++;calStage=0;ShowPage(5);}
  else CancelCalibration();
 }
 void BuildCalibrationPage(){
  back.Visible=true;close.Visible=false;next.Visible=true;
  string tag=T("Калибровка · ","Calibration · ")+(calStage==2||calStage==4?"3":calStage==1||calStage==3||calStage==5?"2":"1")+T(" из 3"," of 3");
  if(calStage==0){
   Header(tag,T("Настрой кнопку звонка","Set up the call button"),T("DotWake запоминает кнопку начала звонка. Самостоятельно звонок не запускается.","DotWake identifies the start-call button. Calibration never starts a call."));
   LabelAt(T("01  Открой чат Dot","01  Open your Dot chat"),14,165,480,28,13,true);
   LabelAt(T("В приложении ChatGPT для Windows, без активного звонка.","In the Windows ChatGPT app, with no active call."),14,194,480,40,11,false,Muted);
   LabelAt(T("02  Наведи курсор","02  Hover over Start call"),14,242,480,29,13,true);
   LabelAt(T("Запусти отсчёт, вернись в чат и наведи курсор на телефонную трубку. Не нажимай кнопку.","Start the countdown, return to the chat and hover over the phone icon. Do not click it."),14,272,480,51,11,false,Muted);
   LabelAt(T("03  Подтверди найденную кнопку","03  Confirm the detected button"),14,335,480,28,13,true);
   next.Text=T("Начать","Start");back.Text=T("Назад","Back");
  }else if(calStage==1){
   Header(tag,T("Наведи курсор","Hover over the button"),T("Переключись в ChatGPT и держи курсор над кнопкой начала звонка. Не нажимай её.","Switch to ChatGPT and hold the cursor over Start call. Do not click it."));
   calCount=LabelAt(calSeconds.ToString("00")+T(" с"," s"),14,174,480,76,46,true);
   var track=new Panel{Bounds=new Rectangle(14,263,480,8),BackColor=Edge};content.Controls.Add(track);calFill=new Panel{BackColor=Accent,Bounds=new Rectangle(0,0,Math.Max(1,(10-calSeconds)*48),8)};track.Controls.Add(calFill);
   LabelAt(T("Система проверит кнопку, когда закончится отсчёт.","The button will be inspected when the countdown ends."),14,291,480,55,11,false,Muted);
   back.Text=T("Отмена","Cancel");next.Text=T("Ожидание","Waiting");next.Enabled=false;
  }else if(calStage==2){
   Header(tag,T("Подтверди кнопку","Confirm the button"),T("Сохраняй только если это действительно кнопка начала звонка Dot.","Save only if this is really the Dot start-call button."));
   var card=new FieldFrame{Bounds=new Rectangle(14,155,480,108)};content.Controls.Add(card);
   var n=new Label{Text=T("Кнопка","Button"),Bounds=new Rectangle(14,12,452,20),Font=new Font("Segoe UI",9),ForeColor=Muted,BackColor=Field};card.Controls.Add(n);
   var v=new Label{Text=calName,Bounds=new Rectangle(14,33,452,27),Font=new Font("Segoe UI Semibold",13),ForeColor=Ink,BackColor=Field,AutoEllipsis=true};card.Controls.Add(v);
   var w=new Label{Text=T("Окно: ","Window: ")+calWindow,Bounds=new Rectangle(14,71,452,24),Font=new Font("Segoe UI",10),ForeColor=Muted,BackColor=Field,AutoEllipsis=true};card.Controls.Add(w);
   LabelAt(T("Ничего не нажато. Если выбрана не та кнопка, нажми «Заново».","Nothing was clicked. If the button is wrong, select Try again."),14,285,480,70,11,false,Muted);
   back.Text=T("Заново","Try again");next.Text=T("Сохранить","Save");
  }else if(calStage==3){
   Header(tag,T("Кнопка не найдена","Button not detected"),T("Проверь, что открыт чат Dot и нет активного звонка.","Check that your Dot chat is open and no call is active."));
   LabelAt(calError,14,165,480,132,11,false,Ink);
   LabelAt(T("Можно повторить калибровку. Настройки не изменены.","You can retry. No settings were changed."),14,314,480,55,11,false,Muted);
   back.Text=T("Назад","Back");next.Text=T("Повторить","Retry");
  }else if(calStage==4){
   Header(tag,T("Калибровка готова","Calibration complete"),demo?T("Предпросмотр: настройки не изменены.","Preview: no settings were changed."):T("Кнопка сохранена. Звонок не был запущен.","The button was saved. No call was started."));
   LabelAt(T("Теперь можно запустить голосовой триггер и произнести свою фразу.","You can now start the voice listener and say your wake phrase."),14,177,480,80,14,true);
   back.Visible=false;next.Text=T("Готово","Done");
  }else{
   Header(tag,T("Проверяем кнопку","Inspecting the button"),T("Подожди немного. DotWake не нажимает кнопку звонка.","Just a moment. DotWake is not clicking the call button."));
   back.Text=T("Назад","Back");next.Text=T("Жди","Wait");next.Enabled=false;
  }
 }
 void CalibrationNext(){
  if(calStage==4){CancelCalibration();return;}
  if(calStage==2){if(demo){calStage=4;ShowPage(5);}else SaveInlineCalibration();return;}
  if(calStage!=0&&calStage!=3)return;
  StopCalibrationTimer();calEpoch++;calSeconds=10;calStage=1;ShowPage(5);
  calTimer=new Timer{Interval=1000};calTimer.Tick+=delegate{
    if(page!=5||calStage!=1){StopCalibrationTimer();return;}
    calSeconds--;if(calSeconds>0){calCount.Text=calSeconds.ToString("00")+T(" с"," s");calFill.Width=Math.Max(1,(10-calSeconds)*48);return;}
    StopCalibrationTimer();calStage=5;ShowPage(5);
    if(demo){calName=T("Начать звонок","Start call");calWindow="ChatGPT";calStage=2;ShowPage(5);}else CaptureInlineCalibration();
  };calTimer.Start();
 }
 string HiddenCalibration(string mode,string input){
  var psi=new ProcessStartInfo{FileName="powershell.exe",Arguments="-NoLogo -NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File \""+Path.Combine(destination,"CallButton.ps1")+"\" -Mode "+mode+" -Language "+(english?"en":"ru"),UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=destination,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=input!=null,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  using(var proc=Process.Start(psi)){
   if(input!=null){proc.StandardInput.Write(input);proc.StandardInput.Close();}
   var outTask=proc.StandardOutput.ReadToEndAsync();var errTask=proc.StandardError.ReadToEndAsync();
   if(!proc.WaitForExit(15000)){try{proc.Kill();}catch{}throw new Exception(T("Проверка не завершилась. Попробуй ещё раз.","Inspection timed out. Please try again."));}
   string result=outTask.Result.Trim();
   if(proc.ExitCode!=0)throw new Exception(String.IsNullOrWhiteSpace(result)?errTask.Result.Trim():result);
   return result;
  }
 }
 void ApplyCalibrationResult(int token,Action update){if(IsDisposed)return;try{BeginInvoke((Action)delegate{if(IsDisposed||page!=5||token!=calEpoch)return;update();ShowPage(5);Activate();});}catch{}}
 void CaptureInlineCalibration(){
  int token=calEpoch;Task.Factory.StartNew(delegate{
   try{string result=HiddenCalibration("CaptureCalibration",null);string[] parts=result.Split('|');if(parts.Length!=4||parts[0]!="CAL")throw new Exception(T("Не удалось прочитать кнопку.","Could not read the button."));
    string n=Encoding.UTF8.GetString(Convert.FromBase64String(parts[1])),w=Encoding.UTF8.GetString(Convert.FromBase64String(parts[2]));string encoded=parts[3];if(String.IsNullOrWhiteSpace(n)||String.IsNullOrWhiteSpace(w)||String.IsNullOrWhiteSpace(encoded))throw new Exception(T("Кнопка не определена.","Button is unidentified."));
    ApplyCalibrationResult(token,delegate{calName=n;calWindow=w;calEncoded=encoded;calStage=2;});
   }catch(Exception ex){ApplyCalibrationResult(token,delegate{calError=ex.Message;calStage=3;});}
  });
 }
 void SaveInlineCalibration(){
  int token=calEpoch;string data=calEncoded;calStage=5;ShowPage(5);
  Task.Factory.StartNew(delegate{
   try{HiddenCalibration("SaveCalibration",data);ApplyCalibrationResult(token,delegate{calStage=4;});}
   catch(Exception ex){ApplyCalibrationResult(token,delegate{calError=ex.Message;calStage=3;});}
  });
 }
 void StartListener(){
  try{
   if(!File.Exists(Path.Combine(destination,"call-button.json"))){MessageBox.Show(this,T("Сначала откалибруй кнопку звонка.","Calibrate the call button first."),"DotWake");return;}
   bool running=false;try{using(var mutex=System.Threading.Mutex.OpenExisting(@"Local\DotWake.Listener"))running=true;}catch(System.Threading.WaitHandleCannotBeOpenedException){}
   if(running){
    if(MessageBox.Show(this,T("Уже работает другой слушатель DotWake. Переключиться на эту установку? Текущий звонок не завершится.","Another DotWake listener is running. Switch to this installation? The current call will not end."),"DotWake",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
    try{using(var stop=System.Threading.EventWaitHandle.OpenExisting(@"Local\DotWake.StopListener"))stop.Set();}catch(System.Threading.WaitHandleCannotBeOpenedException){}
    for(int i=0;i<30;i++){try{using(var mutex=System.Threading.Mutex.OpenExisting(@"Local\DotWake.Listener")){System.Threading.Thread.Sleep(100);}}catch(System.Threading.WaitHandleCannotBeOpenedException){running=false;break;}}
    if(running)throw new Exception(T("Старый слушатель ещё не завершился. Попробуй снова.","The previous listener is still stopping. Try again."));
   }
   Process.Start(new ProcessStartInfo{FileName=Path.Combine(destination,@".venv\Scripts\pythonw.exe"),Arguments="\""+Path.Combine(destination,"WakeBackground.pyw")+"\"",UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=destination});
   MessageBox.Show(this,T("Слушатель запущен. Заверши текущий звонок и произнеси заданную фразу.","Listener launched. End any current call, then say your wake phrase."),"DotWake");
  }catch(Exception ex){MessageBox.Show(this,ex.Message,"DotWake",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 }
 void Install(){
  string temp=Path.Combine(Path.GetTempPath(),"DotWake-Setup-"+Guid.NewGuid().ToString("N"));
  try{
   Directory.CreateDirectory(temp);
   using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("DotWake.Payload"))using(var z=new ZipArchive(s,ZipArchiveMode.Read))z.ExtractToDirectory(temp);
   if(!autoUpdate){File.WriteAllLines(Path.Combine(temp,"setup-settings.txt"),new[]{"manual",name,phrase},new UTF8Encoding(false)); VoicePhrases.Save(Path.Combine(temp,"setup-voice-mic.txt"),voiceMic,mutePhrase,unmutePhrase);} string localAppearance=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"local-appearance");
   var script=Path.Combine(temp,"Install.ps1");
   var psi=new ProcessStartInfo{FileName="powershell.exe",Arguments="-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \""+script+"\" -Destination \""+destination+"\" -Wizard -Language "+(english?"en":"ru")+(inPlace?" -Update":"")+(startup&&!autoUpdate?" -Autostart":"")+(Directory.Exists(localAppearance)?" -LocalAppearance \""+localAppearance+"\"":""),UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=temp,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
   using(var proc=new Process{StartInfo=psi}){
    proc.OutputDataReceived+=(sender,e)=>PostLine(e.Data);proc.ErrorDataReceived+=(sender,e)=>PostLine(e.Data);
    proc.Start();proc.BeginOutputReadLine();proc.BeginErrorReadLine();proc.WaitForExit();
    int code=proc.ExitCode;BeginInvoke((Action)delegate{success=code==0;installing=false;if(!success)log.AppendLine("Exit code: "+code);try{File.WriteAllText(Path.Combine(destination,"diagnostics","install.log"),log.ToString(),Encoding.UTF8);}catch{}ShowPage(3);});
   }
  }catch(Exception ex){BeginInvoke((Action)delegate{log.AppendLine(ex.Message);success=false;installing=false;ShowPage(3);});}
  finally{try{string root=Path.GetFullPath(Path.GetTempPath());if(Path.GetFullPath(temp).StartsWith(root,StringComparison.OrdinalIgnoreCase)&&Directory.Exists(temp))Directory.Delete(temp,true);}catch{}}
 }
 void PostLine(string line){if(String.IsNullOrEmpty(line)||IsDisposed)return;try{BeginInvoke((Action)delegate{
   if(line.StartsWith("STAGE|")){int value;if(Int32.TryParse(line.Substring(6),out value)){stage=Math.Min(7,Math.Max(0,value));if(page==2){statusLine.Text=stages[stage];stepLine.Text=T("Этап ","Step ")+Math.Min(stage+1,7)+T(" из 7"," of 7");progress.Stage=stage;progress.Invalidate();}}}
   else{if(log.Length>22000)log.Remove(0,10000);log.AppendLine(line);if(page==2&&details.Visible){details.Text=log.ToString();details.SelectionStart=details.TextLength;details.ScrollToCaret();}}
  });}catch{}}
 public void TestPublicMotion(){
  rendering=true;brand.LocalArt=false;ShowInTaskbar=false;Opacity=0;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();Application.DoEvents();
  using(var before=new Bitmap(brand.Width,brand.Height))using(var after=new Bitmap(brand.Width,brand.Height)){
   brand.DrawToBitmap(before,brand.ClientRectangle);brand.BeginDemoMotion();var sw=Stopwatch.StartNew();
   while(sw.ElapsedMilliseconds<310){Application.DoEvents();System.Threading.Thread.Sleep(10);}
   brand.DrawToBitmap(after,brand.ClientRectangle);
   int changed=0;for(int y=88;y<246;y++)for(int x=40;x<230;x++)if(before.GetPixel(x,y)!=after.GetPixel(x,y))changed++;
   if(changed<20)throw new Exception("Public companion motion did not change pixels.");
  }
 }
 public void RenderMotionTest(){
  destination=@"C:\Users\Example\AppData\Local\DotWake";ShowInTaskbar=false;Opacity=0;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();Application.DoEvents();
  string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"setup-local-previews");Directory.CreateDirectory(dir);
  CaptureLocal(dir,"idle");var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<4100){Application.DoEvents();System.Threading.Thread.Sleep(20);}
  CaptureLocal(dir,"motion");ShowPage(1);Application.DoEvents();System.Threading.Thread.Sleep(70);Application.DoEvents();CaptureLocal(dir,"transition");sw.Restart();while(sw.ElapsedMilliseconds<280){Application.DoEvents();System.Threading.Thread.Sleep(15);}CaptureLocal(dir,"settings");
 }
 void CaptureLocal(string dir,string name){using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,new Rectangle(0,0,Width,Height));b.Save(Path.Combine(dir,name+".png"));}}
 public void RenderLocalDocs(){
  destination=@"C:\Users\Example\AppData\Local\DotWake";ShowInTaskbar=false;Opacity=0;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();Application.DoEvents();rendering=true;
  string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,english?"local-docs-en":"local-docs-ru");Directory.CreateDirectory(dir);
  for(int i=0;i<4;i++){stage=4;success=true;ShowPage(i);Application.DoEvents();CaptureLocal(dir,"step-"+(i+1));}
  ShowPage(0);Application.DoEvents();brand.BeginDemoMotion();string frames=Path.Combine(dir,"frames");Directory.CreateDirectory(frames);
  var sw=Stopwatch.StartNew();for(int i=0;i<114;i++){while(sw.ElapsedMilliseconds<i*84){Application.DoEvents();System.Threading.Thread.Sleep(8);}Application.DoEvents();CaptureLocal(frames,i.ToString("D3"));}
 }
 public void SetLocale(bool en){english=en;if(phrase=="hey dot"||phrase=="привет дот"){bool defaults=VoicePhrases.AreDefaults(phrase,mutePhrase,unmutePhrase);phrase=en?"hey dot":"привет дот";if(defaults){var d=VoicePhrases.Defaults(phrase);mutePhrase=d[0];unmutePhrase=d[1];}}ShowPage(page);}
 public void RenderPreviews(){
  rendering=true;brand.LocalArt=false;destination=@"C:\Users\Example\AppData\Local\DotWake";ShowInTaskbar=false;Opacity=0;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();Application.DoEvents();string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,english?"setup-previews":"setup-previews-ru");Directory.CreateDirectory(dir);
  for(int i=0;i<4;i++){stage=4;success=true;ShowPage(i);Application.DoEvents();using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,new Rectangle(0,0,Width,Height));b.Save(Path.Combine(dir,"step-"+(i+1)+".png"));}} ShowPage(1);folderDirectory=null;ShowPage(4);Application.DoEvents();CaptureLocal(dir,"folder-picker");
 }
 Bitmap CaptureContent(){var b=new Bitmap(content.Width,content.Height,PixelFormat.Format32bppPArgb);content.DrawToBitmap(b,content.ClientRectangle);return b;}
 sealed class PageTransition:Control{
  readonly Bitmap before,after;readonly int direction;readonly Stopwatch sw=Stopwatch.StartNew();readonly Timer timer=new Timer{Interval=15};public event Action Finished;
  public PageTransition(Bitmap a,Bitmap b,int dir){before=a;after=b;direction=dir;DoubleBuffered=true;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);timer.Tick+=delegate{if(sw.ElapsedMilliseconds>=195){timer.Stop();if(Finished!=null)Finished();}else Invalidate();};timer.Start();}
  protected override void OnPaint(PaintEventArgs e){double t=Math.Min(1,sw.Elapsed.TotalMilliseconds/195);float v=(float)(1-Math.Pow(1-t,3));var g=e.Graphics;g.Clear(Bg);g.DrawImageUnscaled(after,(int)(direction*12*(1-v)),0);using(var attr=new ImageAttributes()){var mat=new ColorMatrix();mat.Matrix33=1-v;attr.SetColorMatrix(mat);g.DrawImage(before,new Rectangle((int)(-direction*10*v),0,Width,Height),0,0,before.Width,before.Height,GraphicsUnit.Pixel,attr);}}
  protected override void Dispose(bool disposing){if(disposing){timer.Stop();timer.Dispose();before.Dispose();after.Dispose();}base.Dispose(disposing);}
 }
 sealed class ProgressStrip:Control{
  public int Stage=0;int tick;readonly Timer timer=new Timer{Interval=40};
  public ProgressStrip(){DoubleBuffered=true;timer.Tick+=delegate{tick=(tick+4)%160;Invalidate();};timer.Start();}
  protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Bg);using(var b=new SolidBrush(Edge))g.FillRectangle(b,0,2,Width,6);int fill=(int)(Width*Math.Min(Stage,7)/7.0);using(var b=new SolidBrush(Accent))g.FillRectangle(b,0,2,fill,6);if(Stage<7&&Width>fill){int pos=fill+(Width-fill)*tick/160;using(var b=new SolidBrush(Color.FromArgb(255,255,255)))g.FillRectangle(b,pos,2,Math.Min(28,Width-pos),6);}}
 }
 static GraphicsPath Rounded(RectangleF r,float radius){
  var path=new GraphicsPath();float d=radius*2;path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;
 }
 sealed class QuietButton:Button{
  bool over,pressed;
  public QuietButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
  protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){over=false;pressed=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){pressed=true;Invalidate();base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
  protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
  protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Parent==null?Bg:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
   float radius=Math.Min(Height/2f,20);Color fill=!Enabled?Field:pressed?FlatAppearance.MouseDownBackColor:over?FlatAppearance.MouseOverBackColor:BackColor;
   using(var p=Rounded(new RectangleF(0.5f,0.5f,Width-1,Height-1),radius))using(var b=new SolidBrush(fill)){g.FillPath(b,p);if(BackColor!=Accent&&BackColor!=Bg){using(var edge=new Pen(Edge,1))g.DrawPath(edge,p);}if(Focused){using(var edge=new Pen(Muted,1.2f))g.DrawPath(edge,p);}}
   if(Text=="×"){using(var pen=new Pen(Enabled?Muted:Edge,1.6f)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;float x=Width/2f,y=Height/2f;g.DrawLine(pen,x-4,y-4,x+4,y+4);g.DrawLine(pen,x-4,y+4,x+4,y-4);}}else TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
  }
 }
 sealed class FieldFrame:Panel{
  public FieldFrame(){DoubleBuffered=true;BackColor=Field;}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Bg);g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=Rounded(new RectangleF(0.5f,0.5f,Width-1,Height-1),9))using(var b=new SolidBrush(Field))using(var pen=new Pen(Edge)){g.FillPath(b,p);g.DrawPath(pen,p);}}
 }
 sealed class BrandPanel:Panel{
  public Func<int> Page;public bool LocalArt;public bool English=true;
  Bitmap cached,clip;int[] times;int frame,lastClip=-1;long motionStart=-1,nextDue;int motionKind;double pose;readonly Stopwatch clock=Stopwatch.StartNew();readonly Random rng=new Random();readonly Timer motionTimer=new Timer{Interval=33};
  public void BeginDemoMotion(){nextDue=clock.ElapsedMilliseconds;TickMotion();}
  public BrandPanel(){BackColor=Side;DoubleBuffered=true;nextDue=2000+rng.Next(900,2600);motionTimer.Tick+=delegate{TickMotion();};motionTimer.Start();}
  protected override void Dispose(bool disposing){if(disposing){motionTimer.Stop();motionTimer.Dispose();if(cached!=null)cached.Dispose();if(clip!=null)clip.Dispose();}base.Dispose(disposing);}
  void TickMotion(){
   if(!Visible||IsDisposed)return;long now=clock.ElapsedMilliseconds;
   if(clip!=null){
    long elapsed=now-motionStart;while(frame+1<times.Length&&times[frame+1]<=elapsed)frame++;
    if(elapsed>=times[times.Length-1]+42){
     var last=clip.Clone(new Rectangle((frame%10)*256,(frame/10)*256,256,256),PixelFormat.Format32bppArgb);if(cached!=null)cached.Dispose();cached=last;clip.Dispose();clip=null;motionStart=-1;nextDue=now+rng.Next(2000,5000);
    }Invalidate(new Rectangle(12,58,246,210));return;
   }
   if(motionStart>=0){pose=Math.Min(1,(now-motionStart)/850.0);if(pose>=1){motionStart=-1;nextDue=now+rng.Next(2400,5200);pose=0;}Invalidate(new Rectangle(12,58,246,210));return;}
   if(now<nextDue)return;
   if(LocalArt){try{
     string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"local-animations-v3");var names=new[]{"thinking","searching","creating","working"};int select=rng.Next(names.Length-1);if(lastClip>=0&&select>=lastClip)select++;if(lastClip<0)select=rng.Next(names.Length);lastClip=select;
     times=Array.ConvertAll(File.ReadAllText(Path.Combine(root,names[select]+"-times.txt")).Split(','),Int32.Parse);if(times.Length<2)throw new Exception("No animation frames.");
     using(var source=Image.FromFile(Path.Combine(root,names[select]+"-atlas.png")))clip=new Bitmap(source);frame=0;motionStart=now;Invalidate(new Rectangle(12,58,246,210));return;
   }catch{nextDue=now+5000;return;}}
   motionKind=rng.Next(3);motionStart=now;pose=0;
  }
  void Art(Graphics g){
   if(LocalArt){try{if(clip!=null){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(clip,new Rectangle(16,58,240,240),new Rectangle((frame%10)*256,(frame/10)*256,256,256),GraphicsUnit.Pixel);return;}if(cached==null){var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"local-avatar.png");using(var i=Image.FromFile(file))cached=new Bitmap(i);} g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(cached,new Rectangle(16,58,240,240));return;}catch{}}
   double pulse=Math.Sin(Math.PI*pose);
   float blink=(motionKind==0&&motionStart>=0)?(float)Math.Pow(pulse,6):0;
   float tilt=(motionKind==1&&motionStart>=0)?(float)(6*Math.Sin(2*Math.PI*pose)*pulse):0;
   float lift=(motionKind==2&&motionStart>=0)?(float)(-7*pulse):0;
   DotWakeArt.Draw(g,new RectangleF(45,90,182,170),blink,tilt,lift);
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Side);
   using(var b=new SolidBrush(Ink))using(var f=new Font("Segoe UI Semibold",21))g.DrawString("DotWake",f,b,24,23);
   using(var b=new SolidBrush(Muted))using(var f=new Font("Segoe UI",10))g.DrawString(English?"Voice calling":"Голосовой вызов",f,b,26,64);
   Art(g);
   using(var path=Rounded(new RectangleF(24,269,224,36),18))using(var fill=new SolidBrush(Color.FromArgb(52,52,52)))g.FillPath(fill,path);
   using(var p=new Pen(Muted,1.7f)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;int[] heights={8,16,24,12,7};for(int i=0;i<5;i++)g.DrawLine(p,43+i*4,287-heights[i]/2f,43+i*4,287+heights[i]/2f);}
   using(var f=new Font("Segoe UI",11))using(var b=new SolidBrush(Ink))g.DrawString(English?"“Hey, Dot”":"«Привет, Дот»",f,b,77,276);
   string[] steps=English?new[]{"Welcome","Preferences","Installing","Finish"}:new[]{"Начало","Настройки","Установка","Готово"};int active=Page();
   for(int i=0;i<4;i++){
    int y=324+i*36;if(i==active)using(var p=Rounded(new RectangleF(20,y-2,232,33),9))using(var b=new SolidBrush(Color.FromArgb(58,58,58)))g.FillPath(b,p);
    using(var p=new Pen(i<=active?Ink:Edge,1.4f))g.DrawEllipse(p,31,y+6,16,16);
    if(i<active)using(var p=new Pen(Ink,1.4f)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;g.DrawLines(p,new[]{new PointF(34,14+y),new PointF(38,18+y),new PointF(44,10+y)});}
    else if(i==active)using(var b=new SolidBrush(Ink))g.FillEllipse(b,35,y+10,8,8);
    using(var f=new Font(i==active?"Segoe UI Semibold":"Segoe UI",10))using(var b=new SolidBrush(i==active?Ink:Muted))g.DrawString(steps[i],f,b,58,y+5);
   }
   using(var p=new Pen(Edge))g.DrawLine(p,Width-1,0,Width-1,Height);
  }
 }
}
