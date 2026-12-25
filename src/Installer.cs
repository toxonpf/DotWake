using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;

static class Installer {
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length==1&&args[0]=="--verify"){using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("DotWake.Payload"))using(var z=new ZipArchive(s,ZipArchiveMode.Read))return z.GetEntry("Install.ps1")!=null&&z.GetEntry("CallPanelV38.exe")!=null&&z.GetEntry("settings.txt")==null&&z.GetEntry("call-button.json")==null?0:1;}
  using(var f=new Wizard(args.Length==1&&args[0]=="--preview")){
   if(args.Length==1&&args[0]=="--render-preview"){f.RenderPreviews();return 0;}
   Application.Run(f);
  }return 0;
 }
}
sealed class Wizard : Form {
 static readonly Color Bg=Color.FromArgb(19,25,27), Side=Color.FromArgb(25,35,38), Field=Color.FromArgb(32,43,45), Ink=Color.FromArgb(239,246,245), Muted=Color.FromArgb(165,186,185), Accent=Color.FromArgb(112,173,186), Edge=Color.FromArgb(54,75,78);
 readonly Panel content=new Panel();
 readonly Label footer=new Label();
 readonly Button back,next,close; Button windowClose;
 [DllImport("user32.dll")] static extern bool ReleaseCapture(); [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp);
 void DragWindow(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);}}
 int page=0,stage=0;bool installing,success;
 string destination=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DotWake");
 string name="Dot",phrase="привет дот";bool startup;
 Label statusLine,stepLine;ProgressStrip progress;TextBox details;
 readonly StringBuilder log=new StringBuilder();
 readonly string[] stages={"Подготавливаем файлы","Копируем приложение","Создаём окружение Python","Устанавливаем библиотеки","Загружаем модель речи","Проверяем распознавание","Создаём ярлыки","Готово"};
 readonly bool demo; public Wizard(bool preview=false){demo=preview;
  Text="DotWake Setup";StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.None;ClientSize=new Size(800,500);MinimumSize=Size;MaximizeBox=false;BackColor=Bg;ForeColor=Ink;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;DoubleBuffered=true;
  var sidebar=new BrandPanel();sidebar.Bounds=new Rectangle(0,0,236,500);sidebar.Page=()=>page;Controls.Add(sidebar);sidebar.MouseDown+=DragWindow;
  content.Bounds=new Rectangle(258,18,520,410);content.BackColor=Bg;Controls.Add(content);content.MouseDown+=DragWindow;
  footer.Bounds=new Rectangle(268,453,155,26);footer.ForeColor=Muted;footer.Font=new Font("Segoe UI",9);Controls.Add(footer);
  back=MakeButton("Назад",new Rectangle(542,443,104,40),false);next=MakeButton("Далее",new Rectangle(656,443,122,40),true);close=MakeButton("Отмена",new Rectangle(430,443,104,40),false);Controls.AddRange(new Control[]{back,next,close});
  back.Click+=delegate{if(page==1){StoreFields();ShowPage(0);}};
  close.Click+=delegate{if(!installing)Close();};next.Click+=delegate{Advance();};
  FormClosing+=delegate(object sender,FormClosingEventArgs e){if(installing){e.Cancel=true;return;}};
  windowClose=MakeButton("×",new Rectangle(756,6,34,30),false);windowClose.AccessibleName="Закрыть мастер";windowClose.FlatAppearance.BorderSize=0;windowClose.BackColor=Bg;windowClose.Click+=delegate{if(!installing)Close();};Controls.Add(windowClose);windowClose.BringToFront();AcceptButton=next;CancelButton=close;ShowPage(0);
 }
 static Button MakeButton(string caption,Rectangle rect,bool main){
  var b=new Button{Text=caption,Bounds=rect,FlatStyle=FlatStyle.Flat,BackColor=main?Accent:Field,ForeColor=main?Bg:Ink,Font=new Font("Segoe UI",10,FontStyle.Bold),Cursor=Cursors.Hand,UseVisualStyleBackColor=false};
  b.FlatAppearance.BorderSize=main?0:1;b.FlatAppearance.BorderColor=Edge;b.FlatAppearance.MouseOverBackColor=main?Color.FromArgb(148,198,205):Edge;b.FlatAppearance.MouseDownBackColor=Color.FromArgb(90,137,147);using(var round=new GraphicsPath()){int d=12;round.AddArc(0,0,d,d,180,90);round.AddArc(b.Width-d,0,d,d,270,90);round.AddArc(b.Width-d,b.Height-d,d,d,0,90);round.AddArc(0,b.Height-d,d,d,90,90);round.CloseFigure();b.Region=new Region(round);}return b;
 }
 Label LabelAt(string v,int x,int y,int w,int h,int size,bool bold=false,Color? color=null){
  var l=new Label{Text=v,Bounds=new Rectangle(x,y,w,h),Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),ForeColor=color??Ink,BackColor=Bg};content.Controls.Add(l);return l;
 }
 TextBox Box(string v,int x,int y,int w){
  var t=new TextBox{Text=v,Bounds=new Rectangle(x,y,w,33),Font=new Font("Segoe UI",11),ForeColor=Ink,BackColor=Field,BorderStyle=BorderStyle.FixedSingle};content.Controls.Add(t);return t;
 }
 void Header(string tag,string title,string sub){LabelAt(tag,12,10,495,24,10,true,Accent);LabelAt(title,12,39,495,51,25,true);LabelAt(sub,14,95,486,62,11,false,Muted);}
 TextBox pathBox,nameBox,phraseBox;CheckBox startBox;
 void StoreFields(){if(pathBox!=null&&!pathBox.IsDisposed){destination=pathBox.Text.Trim();name=nameBox.Text.Trim();phrase=phraseBox.Text.Trim();startup=startBox.Checked;}}
 void ShowPage(int p){
  page=p;windowClose.Enabled=!installing;content.SuspendLayout();while(content.Controls.Count>0){var c=content.Controls[0];content.Controls.Remove(c);c.Dispose();}
  footer.Text=demo?"ПРЕДПРОСМОТР":"DOTWAKE  /  SETUP";back.Visible=p==1;close.Visible=p<2;next.Visible=true;next.Enabled=true;
  if(p==0){
   Header("01  /  ДОБРО ПОЖАЛОВАТЬ","Позови Dot голосом","Лёгкий голосовой запуск звонка и компактное управление в Windows.");
   LabelAt("Локально и конфиденциально",14,176,460,30,13,true);
   LabelAt("Распознавание фразы работает на твоём компьютере. Аудио не сохраняется.",14,209,480,48,11,false,Muted);
   LabelAt("Что понадобится",14,274,465,30,13,true);
   LabelAt("Windows x64  ·  ChatGPT с Dot  ·  Python 3.12 x64\r\nИнтернет для загрузки модели и библиотек.",14,308,480,58,11,false,Muted);
   next.Text="Начать";
  }else if(p==1){
   Header("02  /  ПАРАМЕТРЫ","Настроим DotWake","Имя, фраза и папка установки. Эти настройки можно будет изменить позже.");
   LabelAt("Папка установки",14,151,480,24,10,true);
   pathBox=Box(destination,14,178,426);
   var browse=MakeButton("…",new Rectangle(449,177,49,31),false);content.Controls.Add(browse);browse.Click+=delegate{using(var d=new FolderBrowserDialog()){if(d.ShowDialog(this)==DialogResult.OK)pathBox.Text=Path.Combine(d.SelectedPath,"DotWake");}};
   LabelAt("Имя на виджете",14,221,225,24,10,true);LabelAt("Фраза вызова",258,221,240,24,10,true);
   nameBox=Box(name,14,247,228);phraseBox=Box(phrase,258,247,240);nameBox.MaxLength=60;phraseBox.MaxLength=100;
   startBox=new CheckBox{Text="Запускать с Windows после калибровки",Bounds=new Rectangle(14,306,485,36),ForeColor=Ink,BackColor=Bg,Checked=startup,Font=new Font("Segoe UI",11)};content.Controls.Add(startBox);
   LabelAt("Фраза должна быть на русском языке. Можно изменить в меню виджета.",14,354,480,43,10,false,Muted);next.Text="Установить";
  }else if(p==2){
   Header("03  /  УСТАНОВКА","Устанавливаем DotWake","Можно оставить это окно открытым. Установка пройдёт в фоне без консоли.");
   statusLine=LabelAt(stages[Math.Min(stage,7)],14,166,484,34,15,true);
   progress=new ProgressStrip{Bounds=new Rectangle(14,210,484,10),Stage=stage};content.Controls.Add(progress);
   stepLine=LabelAt("Этап "+Math.Min(stage+1,7)+" из 7",14,236,484,27,10,false,Muted);
   details=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,WordWrap=true,Bounds=new Rectangle(14,286,484,104),BackColor=Field,ForeColor=Muted,Font=new Font("Consolas",9),BorderStyle=BorderStyle.FixedSingle,Visible=false};content.Controls.Add(details);
   var detailButton=MakeButton("Подробности",new Rectangle(14,247+24,125,32),false);content.Controls.Add(detailButton);detailButton.Click+=delegate{details.Visible=!details.Visible;detailButton.Text=details.Visible?"Скрыть":"Подробности";if(details.Visible)details.Text=log.ToString();};
   details.Top=314;details.Height=79;next.Text="Установка…";next.Enabled=false;close.Visible=false;
  }else{
   Header(success?"04  /  ГОТОВО":"04  /  НЕ УДАЛОСЬ",success?"DotWake установлен":"Нужна небольшая проверка",success?"Остался один шаг: открыть чат Dot и настроить кнопку звонка.":"Установщик остановлен. Текущая рабочая установка не изменена.");
   if(success){LabelAt("1. Открой нужный чат Dot в ChatGPT.",14,170,480,30,11,true);LabelAt("2. Нажми «Калибровка» и следуй инструкции.",14,208,480,30,11,true);LabelAt("3. Запусти голосовой триггер через меню Пуск.",14,246,480,30,11,true);var cal=MakeButton("Калибровка",new Rectangle(14,303,160,38),true);content.Controls.Add(cal);cal.Click+=delegate{if(demo)return;try{Process.Start(new ProcessStartInfo{FileName=Path.Combine(destination,"Calibrate.cmd"),UseShellExecute=true,WorkingDirectory=destination});}catch(Exception ex){MessageBox.Show(this,ex.Message);}};LabelAt("Управление и настройки доступны в меню Пуск → DotWake.",14,356,480,42,10,false,Muted);}
   else{var error=new TextBox{Text=log.ToString(),Bounds=new Rectangle(14,162,484,223),ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Field,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};content.Controls.Add(error);error.SelectionStart=error.TextLength;error.ScrollToCaret();}
   next.Text="Закрыть";
  }
  content.ResumeLayout();Invalidate(true);
 }
 void Advance(){
  if(page==0){ShowPage(1);return;}if(page==3){Close();return;}if(page!=1)return;
  StoreFields();try{
   destination=Path.GetFullPath(destination);
   if(!demo&&Directory.Exists(destination)&&Directory.GetFileSystemEntries(destination).Length>0)throw new Exception("Выбери новую пустую папку установки.");
   if(String.IsNullOrWhiteSpace(name)||name.Length>60)throw new Exception("Введите имя, не длиннее 60 символов.");
   phrase=Regex.Replace(phrase.Trim().ToLowerInvariant(),@"[\s,]+"," ");
   if(!Regex.IsMatch(phrase,@"^[а-яё]+( [а-яё]+){0,9}$")||phrase.Length>100)throw new Exception("Введите русскую фразу вызова до 10 слов.");
   installing=true;stage=0;log.Clear();ShowPage(2);if(demo){var timer=new Timer{Interval=450};timer.Tick+=delegate{stage++;if(stage<=7){statusLine.Text=stages[stage];stepLine.Text="Этап "+Math.Min(stage+1,7)+" из 7";progress.Stage=stage;progress.Invalidate();}if(stage>=7){timer.Stop();timer.Dispose();installing=false;success=true;ShowPage(3);}};timer.Start();}else Task.Factory.StartNew(Install);
  }catch(Exception ex){MessageBox.Show(this,ex.Message,"Параметры установки",MessageBoxButtons.OK,MessageBoxIcon.Information);}
 }
 void Install(){
  string temp=Path.Combine(Path.GetTempPath(),"DotWake-Setup-"+Guid.NewGuid().ToString("N"));
  try{
   Directory.CreateDirectory(temp);
   using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("DotWake.Payload"))using(var z=new ZipArchive(s,ZipArchiveMode.Read))z.ExtractToDirectory(temp);
   File.WriteAllLines(Path.Combine(temp,"setup-settings.txt"),new[]{"manual",name,phrase},new UTF8Encoding(false));
   var script=Path.Combine(temp,"Install.ps1");
   var psi=new ProcessStartInfo{FileName="powershell.exe",Arguments="-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \""+script+"\" -Destination \""+destination+"\" -Wizard"+(startup?" -Autostart":""),UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=temp,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
   using(var proc=new Process{StartInfo=psi}){
    proc.OutputDataReceived+=(sender,e)=>PostLine(e.Data);proc.ErrorDataReceived+=(sender,e)=>PostLine(e.Data);
    proc.Start();proc.BeginOutputReadLine();proc.BeginErrorReadLine();proc.WaitForExit();
    int code=proc.ExitCode;BeginInvoke((Action)delegate{success=code==0;installing=false;if(!success)log.AppendLine("Exit code: "+code);ShowPage(3);});
   }
  }catch(Exception ex){BeginInvoke((Action)delegate{log.AppendLine(ex.Message);success=false;installing=false;ShowPage(3);});}
  finally{try{string root=Path.GetFullPath(Path.GetTempPath());if(Path.GetFullPath(temp).StartsWith(root,StringComparison.OrdinalIgnoreCase)&&Directory.Exists(temp))Directory.Delete(temp,true);}catch{}}
 }
 void PostLine(string line){if(String.IsNullOrEmpty(line)||IsDisposed)return;try{BeginInvoke((Action)delegate{
   if(line.StartsWith("STAGE|")){int value;if(Int32.TryParse(line.Substring(6),out value)){stage=Math.Min(7,Math.Max(0,value));if(page==2){statusLine.Text=stages[stage];stepLine.Text="Этап "+Math.Min(stage+1,7)+" из 7";progress.Stage=stage;progress.Invalidate();}}}
   else{if(log.Length>22000)log.Remove(0,10000);log.AppendLine(line);if(page==2&&details.Visible){details.Text=log.ToString();details.SelectionStart=details.TextLength;details.ScrollToCaret();}}
  });}catch{}}
 public void RenderPreviews(){
  destination=@"C:\Users\Example\AppData\Local\DotWake";ShowInTaskbar=false;Opacity=0;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();Application.DoEvents();string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"setup-previews");Directory.CreateDirectory(dir);
  for(int i=0;i<4;i++){stage=4;success=true;ShowPage(i);Application.DoEvents();using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,new Rectangle(0,0,Width,Height));b.Save(Path.Combine(dir,"step-"+(i+1)+".png"));}}
 }
 sealed class ProgressStrip:Control{
  public int Stage=0;int tick;readonly Timer timer=new Timer{Interval=40};
  public ProgressStrip(){DoubleBuffered=true;timer.Tick+=delegate{tick=(tick+4)%160;Invalidate();};timer.Start();}
  protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Bg);using(var b=new SolidBrush(Edge))g.FillRectangle(b,0,2,Width,6);int fill=(int)(Width*Math.Min(Stage,7)/7.0);using(var b=new SolidBrush(Accent))g.FillRectangle(b,0,2,fill,6);if(Stage<7&&Width>fill){int pos=fill+(Width-fill)*tick/160;using(var b=new SolidBrush(Color.FromArgb(170,208,213)))g.FillRectangle(b,pos,2,Math.Min(28,Width-pos),6);}}
 }
 sealed class BrandPanel:Panel{
  public Func<int> Page;
  public BrandPanel(){DoubleBuffered=true;}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;using(var grad=new LinearGradientBrush(ClientRectangle,Side,Color.FromArgb(18,29,31),45))g.FillRectangle(grad,ClientRectangle);
   using(var b=new SolidBrush(Accent)){var rect=new Rectangle(26,33,55,55);using(var path=new GraphicsPath()){path.AddArc(rect.Left,rect.Top,22,22,180,90);path.AddArc(rect.Right-22,rect.Top,22,22,270,90);path.AddArc(rect.Right-22,rect.Bottom-22,22,22,0,90);path.AddArc(rect.Left,rect.Bottom-22,22,22,90,90);path.CloseFigure();g.FillPath(b,path);}}
   using(var b=new SolidBrush(Bg)){g.FillEllipse(b,40,52,6,12);g.FillEllipse(b,61,52,6,12);}using(var p=new Pen(Bg,2)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;g.DrawLine(p,49,73,58,73);}
   using(var font=new Font("Segoe UI",21,FontStyle.Bold))using(var b=new SolidBrush(Ink))g.DrawString("DotWake",font,b,24,102);
   using(var font=new Font("Segoe UI",10))using(var b=new SolidBrush(Muted))g.DrawString("Локальный голосовой\nпомощник для Windows",font,b,26,145);
   string[] steps={"Начало","Настройки","Установка","Готово"};int active=Page();
   for(int i=0;i<4;i++){int y=236+i*51;using(var p=new Pen(Edge,2))if(i<3)g.DrawLine(p,40,y+20,40,y+49);
    using(var b=new SolidBrush(i<=active?Accent:Field))g.FillEllipse(b,25,y,30,30);
    using(var b=new SolidBrush(i<=active?Bg:Muted))using(var f=new Font("Segoe UI",10,FontStyle.Bold))using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})g.DrawString((i+1).ToString(),f,b,new RectangleF(25,y,30,30),fmt);
    using(var b=new SolidBrush(i==active?Ink:Muted))using(var f=new Font("Segoe UI",11,i==active?FontStyle.Bold:FontStyle.Regular))g.DrawString(steps[i],f,b,66,y+3);
   }
   using(var b=new SolidBrush(Muted))using(var f=new Font("Segoe UI",9))g.DrawString("BETA  /  WINDOWS x64",f,b,26,467);
  }
 }
}
