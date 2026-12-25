using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Text.RegularExpressions;

internal sealed class WakeSettings {
    public string Name="Dot", Phrase="hey dot"; public bool Automatic; public bool TrayVisible=true; public bool VoiceMic=true; public int VoiceVolume=35; public string MutePhrase="dot microphone off",UnmutePhrase="dot microphone on";
    static string PathName {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings.txt");}} static string TrayPath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tray-visible.txt");}}
    public static WakeSettings Read(){
        var s=new WakeSettings();try{var lines=File.ReadAllLines(PathName,Encoding.UTF8);
        if(lines.Length==3&&ValidName(lines[1])&&ValidPhrase(lines[2])){s.Automatic=lines[0]=="auto";s.Name=lines[1];s.Phrase=Normalize(lines[2]);}}catch{}try{s.TrayVisible=File.ReadAllText(TrayPath).Trim()!="0";}catch{}VoicePhrases.Read(AppDomain.CurrentDomain.BaseDirectory,s.Phrase,out s.VoiceMic,out s.MutePhrase,out s.UnmutePhrase);try{int v;if(Int32.TryParse(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-volume.txt")).Trim(),out v))s.VoiceVolume=Math.Max(0,Math.Min(100,v));}catch{}return s;
    }
    public static string Normalize(string value){return Regex.Replace(value.Normalize(NormalizationForm.FormKC).ToLowerInvariant(),@"[\s,、]+"," ").Trim();}
    public static bool ValidName(string value){return !String.IsNullOrWhiteSpace(value)&&value.Length<=60&&!value.Contains("\r")&&!value.Contains("\n");}
    public static string PhraseLanguage(string value){
        if(String.IsNullOrWhiteSpace(value)||value.Length>100)return null;
        string phrase=Normalize(value);if(phrase.Length>100)return null;
        if(Regex.IsMatch(phrase,@"^[a-z]+( [a-z]+){0,9}$"))return "en";
        if(Regex.IsMatch(phrase,@"^[а-яё]+( [а-яё]+){0,9}$"))return "ru";
        if(Regex.IsMatch(phrase,@"^[\u3041-\u3096\u3099-\u309f\u30a1-\u30fa\u30fc-\u30ff\u3400-\u4dbf\u4e00-\u9fff々〆]+( [\u3041-\u3096\u3099-\u309f\u30a1-\u30fa\u30fc-\u30ff\u3400-\u4dbf\u4e00-\u9fff々〆]+){0,9}$"))return "ja";
        return null;
    }
    public static bool ValidPhrase(string value){return PhraseLanguage(value)!=null;}

    public void Save(){
        if(!VoiceMic&&!VoicePhrases.Valid(Phrase,MutePhrase,UnmutePhrase)){var defaults=VoicePhrases.Defaults(Phrase);MutePhrase=defaults[0];UnmutePhrase=defaults[1];}
        if(!ValidName(Name)||!ValidPhrase(Phrase)||!VoicePhrases.Valid(Phrase,MutePhrase,UnmutePhrase))throw new ArgumentException("Введите имя и английскую, русскую или японскую фразу.");
        string temp=PathName+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllLines(temp,new[]{Automatic?"auto":"manual",Name.Trim(),Normalize(Phrase)},new UTF8Encoding(false));
        try{if(File.Exists(PathName))File.Replace(temp,PathName,null);else File.Move(temp,PathName);}finally{if(File.Exists(temp))File.Delete(temp);} string trayTemp=TrayPath+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(trayTemp,TrayVisible?"1":"0",new UTF8Encoding(false));if(File.Exists(TrayPath))File.Replace(trayTemp,TrayPath,null);else File.Move(trayTemp,TrayPath);}finally{if(File.Exists(trayTemp))File.Delete(trayTemp);}
        VoicePhrases.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-mic.txt"),VoiceMic,MutePhrase,UnmutePhrase);File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-volume.txt"),VoiceVolume.ToString(),new UTF8Encoding(false));
    }
    public static void TestVisibility(){using(var d=new SettingsDialog(new WakeSettings())){d.Opacity=0;d.ShowInTaskbar=false;d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-30000,-30000);d.Show();d.TestVisibility();}using(var host=new Form()){host.Opacity=0;host.ShowInTaskbar=false;host.StartPosition=FormStartPosition.Manual;host.Location=new Point(-30000,-30000);var inline=new InlineSettings(new WakeSettings());host.Controls.Add(inline);host.Show();inline.TestVisibility();}}
    public static void Test(){
        using(var slider=new VolumeSlider()){slider.Value=-3;if(slider.Value!=0)throw new Exception("Slider minimum");slider.Value=101;if(slider.Value!=100)throw new Exception("Slider maximum");slider.Value=35;if(slider.AccessibilityObject.Value!="35")throw new Exception("Slider accessibility");}
        if(!VoicePhrases.Valid("привет дот","выключи микрофон","включи микрофон")||VoicePhrases.Valid("hey dot","dot","dot")||VoicePhrases.Valid("hey dot","дот выключи микрофон","дот включи микрофон"))throw new InvalidOperationException("Voice phrase validation");
        if(!ValidPhrase("Димка, мальчик мой")||Normalize(" ДИМКА,  мальчик мой ")!="димка мальчик мой"||!ValidPhrase("hey dot")||!ValidPhrase("ねえ、ドット")||Normalize(" ねえ、ﾄﾞｯﾄ ")!="ねえ ドット"||PhraseLanguage("ねえドット")!="ja"||ValidPhrase("hey ドット")||ValidPhrase("hey дот")||ValidPhrase("1")||ValidName(" "))throw new InvalidOperationException("Settings validation");
    }
    public static bool Edit(IWin32Window owner){
        using(var f=new SettingsDialog(Read()))return (owner==null?f.ShowDialog():f.ShowDialog(owner))==DialogResult.OK;
    }
    public static void Render(){
        using(var f=new SettingsDialog(new WakeSettings{Name="Dot",Phrase="hey dot"})){
            f.Opacity=0;f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-30000,-30000);f.Show();Application.DoEvents();
            using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,f.Width,f.Height));bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-settings.png"));}
        }
    }
    internal sealed class VolumeSlider:Control{
        int value=35;bool dragging,hover;
        public event EventHandler ValueChanged;
        public int Value{get{return value;}set{int next=Math.Max(0,Math.Min(100,value));if(this.value==next)return;this.value=next;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);AccessibilityNotifyClients(AccessibleEvents.ValueChange,-1);}}
        public VolumeSlider(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);TabStop=true;AccessibleRole=AccessibleRole.Slider;Cursor=Cursors.Hand;}
        float StartX{get{return 10;}}float EndX{get{return Math.Max(11,Width-10);}}
        void MoveTo(int x){Value=(int)Math.Round(100*(x-StartX)/(EndX-StartX));}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
            float y=Height/2f,x=StartX+(EndX-StartX)*Value/100f;
            Color low=Color.FromArgb(85,81,81),high=Enabled?Color.FromArgb(237,235,234):Color.FromArgb(151,148,146);
            using(var rail=new Pen(low,4)){rail.StartCap=rail.EndCap=LineCap.Round;g.DrawLine(rail,StartX,y,EndX,y);}
            if(Value>0)using(var progress=new Pen(high,4)){progress.StartCap=progress.EndCap=LineCap.Round;g.DrawLine(progress,StartX,y,x,y);}
            if(Focused||hover||dragging){using(var ring=new SolidBrush(Color.FromArgb(95,high)))g.FillEllipse(ring,x-10,y-10,20,20);}
            using(var thumb=new SolidBrush(high))g.FillEllipse(thumb,x-6.5f,y-6.5f,13,13);
        }
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left||!Enabled)return;Focus();dragging=true;Capture=true;MoveTo(e.X);Invalidate();}
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(dragging)MoveTo(e.X);}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(!dragging)return;MoveTo(e.X);dragging=false;Capture=false;Invalidate();}
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture){dragging=false;Invalidate();}}
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
        protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
        protected override bool IsInputKey(Keys key){Keys k=key&Keys.KeyCode;return k==Keys.Left||k==Keys.Right||k==Keys.Up||k==Keys.Down||k==Keys.Home||k==Keys.End||k==Keys.PageUp||k==Keys.PageDown||base.IsInputKey(key);}
        protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);switch(e.KeyCode){case Keys.Left:case Keys.Down:Value--;break;case Keys.Right:case Keys.Up:Value++;break;case Keys.PageDown:Value-=10;break;case Keys.PageUp:Value+=10;break;case Keys.Home:Value=0;break;case Keys.End:Value=100;break;default:return;}e.Handled=true;e.SuppressKeyPress=true;}
        protected override AccessibleObject CreateAccessibilityInstance(){return new SliderAccessible(this);}
        sealed class SliderAccessible:ControlAccessibleObject{readonly VolumeSlider slider;public SliderAccessible(VolumeSlider s):base(s){slider=s;}public override AccessibleRole Role{get{return AccessibleRole.Slider;}}public override string Value{get{return slider.Value.ToString();}set{int number;if(Int32.TryParse(value,out number))slider.Value=number;}}}
    }
    sealed class SettingsDialog:Form {
        static readonly Color Bg=Color.FromArgb(32,32,32), Field=Color.FromArgb(48,48,48), Edge=Color.FromArgb(65,65,65), Ink=Color.FromArgb(244,244,244), Muted=Color.FromArgb(177,177,177);
        readonly WakeSettings value;bool english;
        readonly Label heading,subtitle,nameLabel,autoLabel,autoHint,phraseLabel,status,trayLabel,voiceLabel,voiceHint,muteLabel,unmuteLabel;
        readonly TextBox name,phrase,mutePhrase,unmutePhrase;
        readonly ToggleBox automatic,tray,voiceMic;
        readonly QuietButton ok,cancel,language,close,update,debug;readonly Label updateStatus,volumeLabel;readonly VolumeSlider volume;readonly UpdateClient.ButtonFlow updates;
        [DllImport("user32.dll")]static extern bool ReleaseCapture();
        [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int message,IntPtr w,IntPtr l);
        string T(string ru,string en){return english?en:ru;}
        public SettingsDialog(WakeSettings s){
            value=s;english=PhraseLanguage(s.Phrase)!="ru";
            Text="DotWake Settings";StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.None;ClientSize=new Size(460,712);BackColor=Bg;ForeColor=Ink;Font=new Font("Segoe UI",10);TopMost=true;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.Dpi;
            SetRegion();Resize+=delegate{SetRegion();};
            heading=LabelAt("",24,18,300,38,22,true,Ink);
            subtitle=LabelAt("",25,61,402,34,10,false,Muted);
            language=ButtonAt("",350,19,46,30,false);close=ButtonAt("×",407,17,34,34,false);close.AccessibleName=T("Закрыть","Close");close.Click+=delegate{DialogResult=DialogResult.Cancel;Close();};
            language.Click+=delegate{english=!english;ApplyLanguage();};
            heading.MouseDown+=Drag;MouseDown+=Drag;
            nameLabel=LabelAt("",25,103,404,24,10,true,Ink);
            autoLabel=LabelAt("",25,133,339,24,10,true,Ink);
            autoHint=LabelAt("",25,158,342,38,9,false,Muted);
            automatic=new ToggleBox{Bounds=new Rectangle(392,136,42,24),Checked=s.Automatic,AccessibleRole=AccessibleRole.CheckButton};Controls.Add(automatic);
            name=FieldAt(s.Name,25,194,410);name.MaxLength=60;
            phraseLabel=LabelAt("",25,253,410,22,10,true,Ink);
            phrase=FieldAt(s.Phrase,25,280,410);phrase.MaxLength=100;
            status=LabelAt("",25,328,410,35,9,false,Muted);
            trayLabel=LabelAt("",25,365,360,24,10,true,Ink);tray=new ToggleBox{Bounds=new Rectangle(392,363,42,24),Checked=s.TrayVisible,AccessibleRole=AccessibleRole.CheckButton};tray.CheckedChanged+=delegate{tray.Invalidate();};Controls.Add(tray);voiceLabel=LabelAt("",25,401,360,24,10,true,Ink);voiceMic=new ToggleBox{Bounds=new Rectangle(392,399,42,24),Checked=s.VoiceMic,AccessibleRole=AccessibleRole.CheckButton};Controls.Add(voiceMic);muteLabel=LabelAt("",25,433,200,21,10,true,Ink);unmuteLabel=LabelAt("",235,433,200,21,10,true,Ink);mutePhrase=FieldAt(s.MutePhrase,25,458,200);unmutePhrase=FieldAt(s.UnmutePhrase,235,458,200);mutePhrase.MaxLength=unmutePhrase.MaxLength=100;voiceHint=LabelAt("",25,503,410,43,9,false,Muted);volumeLabel=LabelAt("",25,542,215,23,10,true,Ink);volume=new VolumeSlider{Bounds=new Rectangle(242,536,193,39),Value=s.VoiceVolume,BackColor=Bg};Controls.Add(volume);volume.ValueChanged+=delegate{VolumeText();};update=ButtonAt("",25,588,266,34,false);debug=ButtonAt("",300,588,135,34,false);debug.Click+=delegate{SpeechDebugWindow.Open();};updateStatus=LabelAt("",25,625,410,24,9,false,Muted);updates=new UpdateClient.ButtonFlow(update,updateStatus,()=>english);cancel=ButtonAt("",211,662,106,34,false);cancel.DialogResult=DialogResult.Cancel;
            ok=ButtonAt("",326,662,109,34,true);AcceptButton=ok;CancelButton=cancel;
            string priorPhrase=phrase.Text;phrase.TextChanged+=delegate{if(VoicePhrases.Language(priorPhrase)!=VoicePhrases.Language(phrase.Text)&&VoicePhrases.AreDefaults(priorPhrase,mutePhrase.Text,unmutePhrase.Text)){var defaults=VoicePhrases.Defaults(phrase.Text);mutePhrase.Text=defaults[0];unmutePhrase.Text=defaults[1];}priorPhrase=phrase.Text;UpdateStatus();};automatic.CheckedChanged+=delegate{automatic.Invalidate();};ok.Click+=delegate{SaveValue();};
            voiceMic.CheckedChanged+=delegate{ApplyVoiceVisibility();};ApplyLanguage();ApplyVoiceVisibility();
            Shown+=delegate{var area=Screen.FromControl(this).WorkingArea;Left=Math.Max(area.Left,Math.Min(Left,area.Right-Width));Top=Math.Max(area.Top,Math.Min(Top,area.Bottom-Height));};
        }
        void Drag(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);}}
        void SetRegion(){if(Width<40||Height<40)return;using(var p=Round(new RectangleF(0,0,Width,Height),18)){if(Region!=null)Region.Dispose();Region=new Region(p);}}
        static GraphicsPath Round(RectangleF r,float rad){var p=new GraphicsPath();float d=rad*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
        Label LabelAt(string text,int x,int y,int w,int h,int size,bool bold,Color color){var l=new Label{Text=text,Bounds=new Rectangle(x,y,w,h),Font=new Font(bold?"Segoe UI Semibold":"Segoe UI",size),ForeColor=color,BackColor=Bg};Controls.Add(l);return l;}
        TextBox FieldAt(string text,int x,int y,int w){var panel=new FieldPanel{Bounds=new Rectangle(x,y,w,38)};var t=new TextBox{Text=text,Bounds=new Rectangle(12,9,w-24,23),BorderStyle=BorderStyle.None,BackColor=Field,ForeColor=Ink,Font=new Font("Segoe UI",11)};panel.Controls.Add(t);Controls.Add(panel);return t;}
        QuietButton ButtonAt(string text,int x,int y,int w,int h,bool primary){var b=new QuietButton{Text=text,Bounds=new Rectangle(x,y,w,h),Primary=primary,Font=new Font("Segoe UI Semibold",10),ForeColor=primary?Bg:Ink,BackColor=Bg,TabStop=true};Controls.Add(b);return b;}
        void ApplyLanguage(){
            heading.Text=T("Настройки","Settings");subtitle.Text=T("Персонализация голосового вызова","Customize your voice companion");
            nameLabel.Text=T("Имя Дота","Dot name");autoLabel.Text=T("Подхватывать имя из ChatGPT","Use the name from ChatGPT");autoHint.Text=T("Ручное имя используется, если автоподхват недоступен.","Use your manual name when detection is unavailable.");
            automatic.AccessibleName=autoLabel.Text;trayLabel.Text=T("Значок в системном трее","Show icon in system tray");tray.AccessibleName=trayLabel.Text;voiceLabel.Text=T("Голосовое управление микрофоном","Voice microphone control");voiceMic.AccessibleName=voiceLabel.Text;muteLabel.Text=T("Выключить микрофон","Mute phrase");unmuteLabel.Text=T("Включить микрофон","Unmute phrase");mutePhrase.AccessibleName=muteLabel.Text;unmutePhrase.AccessibleName=unmuteLabel.Text;phraseLabel.Text=T("Фраза вызова","Wake phrase");name.AccessibleName=nameLabel.Text;phrase.AccessibleName=phraseLabel.Text;
            language.Text=english?"RU":"EN";language.AccessibleName=english?"Switch to Russian":"Переключить на английский";close.AccessibleName=T("Закрыть","Close");
            cancel.Text=T("Отмена","Cancel");ok.Text=T("Сохранить","Save");debug.Text=T("Диагностика","Diagnostics");UpdateStatus();VolumeText();updates.Refresh();
        }
        internal void TestVisibility(){bool before=voiceMic.Checked;voiceMic.Checked=false;if(mutePhrase.Parent.Visible||unmutePhrase.Parent.Visible||volume.Visible||ClientSize.Height>=712)throw new Exception("Voice options not collapsed");voiceMic.Checked=true;if(!mutePhrase.Parent.Visible||!unmutePhrase.Parent.Visible||!volume.Visible||ClientSize.Height!=712)throw new Exception("Voice options not expanded");voiceMic.Checked=before;}
        void ApplyVoiceVisibility(){bool enabled=voiceMic.Checked;foreach(Control c in new Control[]{muteLabel,unmuteLabel,mutePhrase.Parent,unmutePhrase.Parent,voiceHint,volumeLabel,volume})c.Visible=enabled;int shift=enabled?0:155;update.Top=debug.Top=588-shift;updateStatus.Top=625-shift;ok.Top=cancel.Top=662-shift;ClientSize=new Size(460,712-shift);if(Visible){var a=Screen.FromControl(this).WorkingArea;Top=Math.Max(a.Top,Math.Min(Top,a.Bottom-Height));}Invalidate();}
        void VolumeText(){volumeLabel.Text=T("Громкость сигнала","Feedback volume")+" · "+volume.Value+"%";volume.AccessibleName=volumeLabel.Text;}
        void UpdateStatus(){voiceHint.Text=T("Две разные фразы на языке фразы вызова. Распознавание локальное.","Two different phrases in the wake phrase language. Recognition is offline.");string lang=PhraseLanguage(phrase.Text);status.ForeColor=Muted;status.Text=lang=="ja"?T("Модель: японская · применяется автоматически","Japanese model · applies automatically"):lang=="en"?T("Модель: английская · применяется автоматически","English model · applies automatically"):lang=="ru"?T("Модель: русская · применяется автоматически","Russian model · applies automatically"):T("Введите фразу на английском, русском или японском.","Use English, Russian or Japanese (ねえドット).");}
        void SaveValue(){
            if(voiceMic.Checked&&!VoicePhrases.Valid(phrase.Text,mutePhrase.Text,unmutePhrase.Text)){status.ForeColor=Color.FromArgb(248,155,151);status.Text=T("Укажите две разные фразы на языке вызова.","Enter two different phrases in the wake phrase language.");return;}
            if(!ValidName(name.Text)||!ValidPhrase(phrase.Text)){status.ForeColor=Color.FromArgb(248,155,151);status.Text=T("Проверь имя и фразу: до 60 и 100 символов.","Check name and phrase: up to 60 and 100 characters.");return;}
            try{value.Name=name.Text;value.Phrase=phrase.Text;value.Automatic=automatic.Checked;value.TrayVisible=tray.Checked;value.VoiceMic=voiceMic.Checked;value.VoiceVolume=volume.Value;value.MutePhrase=mutePhrase.Text;value.UnmutePhrase=unmutePhrase.Text;value.Save();DialogResult=DialogResult.OK;Close();}
            catch(Exception ex){status.ForeColor=Color.FromArgb(248,155,151);status.Text=ex.Message;}
        }
        sealed class FieldPanel:Panel{public FieldPanel(){DoubleBuffered=true;BackColor=Field;}protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Bg);g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=Round(new RectangleF(.5f,.5f,Width-1,Height-1),10))using(var b=new SolidBrush(Field))using(var pen=new Pen(Edge)) {g.FillPath(b,p);g.DrawPath(pen,p);}}}
        sealed class QuietButton:Button{public bool Primary;bool over,pressed;public QuietButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;}
            protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}protected override void OnMouseLeave(EventArgs e){over=pressed=false;Invalidate();base.OnMouseLeave(e);}protected override void OnMouseDown(MouseEventArgs e){pressed=true;Invalidate();base.OnMouseDown(e);}protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
            protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Bg);g.SmoothingMode=SmoothingMode.AntiAlias;bool cross=Text=="×";Color fill=Primary?(pressed?Color.FromArgb(188,188,188):over?Color.FromArgb(220,220,220):Ink):cross&&!over?Bg:pressed?Color.FromArgb(68,68,68):over?Edge:Field;
                using(var p=Round(new RectangleF(.5f,.5f,Width-1,Height-1),Math.Min(Height/2f-.5f,18)))using(var b=new SolidBrush(fill)){g.FillPath(b,p);if(Focused)using(var pen=new Pen(Muted))g.DrawPath(pen,p);}
                if(cross){using(var pen=new Pen(Muted,1.7f)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;float x=Width/2f,y=Height/2f;g.DrawLine(pen,x-4.5f,y-4.5f,x+4.5f,y+4.5f);g.DrawLine(pen,x-4.5f,y+4.5f,x+4.5f,y-4.5f);}}
                else TextRenderer.DrawText(g,Text,Font,ClientRectangle,ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
            }}
        sealed class ToggleBox:CheckBox{public ToggleBox(){AutoSize=false;BackColor=Bg;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
            protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Bg);g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=Round(new RectangleF(.5f,.5f,Width-1,Height-1),11.5f))using(var b=new SolidBrush(Checked?Ink:Edge)){g.FillPath(b,p);if(Focused)using(var pen=new Pen(Muted))g.DrawPath(pen,p);}using(var b=new SolidBrush(Checked?Bg:Muted))g.FillEllipse(b,Checked?Width-20:3,3,18,18);}
        }
    }
    internal sealed class InlineSettings : Panel {
        static readonly Color Surface=Color.FromArgb(47,44,44), Fill=Color.FromArgb(58,55,55), Border=Color.FromArgb(77,73,73), Ink=Color.FromArgb(250,249,248), Sub=Color.FromArgb(203,198,196);
        readonly WakeSettings value;bool english;
        readonly Label heading,nameLabel,autoLabel,hint,phraseLabel,validation,trayLabel,voiceLabel,voiceHint,muteLabel,unmuteLabel;
        readonly TextBox name,phrase,mutePhrase,unmutePhrase;
        readonly CheckBox automatic,tray,voiceMic;
        readonly EditorButton back,language,save,cancel,update,debug;readonly Label updateStatus,volumeLabel;readonly VolumeSlider volume;readonly UpdateClient.ButtonFlow updates;
        public event Action Saved,Back;
        string T(string ru,string en){return english?en:ru;}
        public InlineSettings(WakeSettings settings){
            value=settings;english=PhraseLanguage(settings.Phrase)!="ru";
            Size=new Size(306,587);BackColor=Surface;DoubleBuffered=true;
            back=Btn("‹",0,0,28,28,false);back.AccessibleName=T("Назад","Back");back.Click+=delegate{if(Back!=null)Back();};
            heading=Lbl("",38,2,210,25,12,true,Ink);
            language=Btn("",262,0,44,28,false);language.Click+=delegate{english=!english;Localize();};
            nameLabel=Lbl("",2,38,302,20,10,true,Ink);
            name=Box(settings.Name,2,60,302,60);
            autoLabel=Lbl("",2,101,250,21,10,true,Ink);
            automatic=new Switch{Bounds=new Rectangle(263,99,41,24),Checked=settings.Automatic,AccessibleRole=AccessibleRole.CheckButton};Controls.Add(automatic);
            hint=Lbl("",2,126,302,24,8,false,Sub);
            phraseLabel=Lbl("",2,157,302,20,10,true,Ink);
            phrase=Box(settings.Phrase,2,179,302,100);
            validation=Lbl("",2,220,302,27,8,false,Sub);
            trayLabel=Lbl("",2,249,250,21,10,true,Ink);tray=new Switch{Bounds=new Rectangle(263,247,41,24),Checked=settings.TrayVisible,AccessibleRole=AccessibleRole.CheckButton};Controls.Add(tray);voiceLabel=Lbl("",2,282,250,23,10,true,Ink);voiceMic=new Switch{Bounds=new Rectangle(263,280,41,24),Checked=settings.VoiceMic,AccessibleRole=AccessibleRole.CheckButton};Controls.Add(voiceMic);muteLabel=Lbl("",2,310,302,18,9,true,Ink);mutePhrase=Box(settings.MutePhrase,2,330,302,100);unmuteLabel=Lbl("",2,369,302,18,9,true,Ink);unmutePhrase=Box(settings.UnmutePhrase,2,389,302,100);voiceHint=Lbl("",2,425,302,20,8,false,Sub);volumeLabel=Lbl("",2,446,167,24,9,true,Ink);volume=new VolumeSlider{Bounds=new Rectangle(169,441,135,39),Value=settings.VoiceVolume,BackColor=Surface};Controls.Add(volume);volume.ValueChanged+=delegate{VolumeText();};update=Btn("",2,489,193,34,false);debug=Btn("",202,489,102,34,false);debug.Click+=delegate{SpeechDebugWindow.Open();};updateStatus=Lbl("",2,526,302,22,8,false,Sub);updates=new UpdateClient.ButtonFlow(update,updateStatus,()=>english);cancel=Btn("",2,551,142,34,false);save=Btn("",155,551,149,34,true);
            string priorPhrase=phrase.Text;phrase.TextChanged+=delegate{if(VoicePhrases.Language(priorPhrase)!=VoicePhrases.Language(phrase.Text)&&VoicePhrases.AreDefaults(priorPhrase,mutePhrase.Text,unmutePhrase.Text)){var defaults=VoicePhrases.Defaults(phrase.Text);mutePhrase.Text=defaults[0];unmutePhrase.Text=defaults[1];}priorPhrase=phrase.Text;ValidateHint();};cancel.Click+=delegate{if(Back!=null)Back();};save.Click+=delegate{SaveNow();};
            voiceMic.CheckedChanged+=delegate{ApplyVoiceVisibility();};Localize();ApplyVoiceVisibility();
        }
        Label Lbl(string text,int x,int y,int w,int h,int size,bool semibold,Color color){
            var l=new Label{Text=text,Bounds=new Rectangle(x,y,w,h),Font=new Font(semibold?"Segoe UI Semibold":"Segoe UI",size),ForeColor=color,BackColor=Surface};Controls.Add(l);return l;
        }
        TextBox Box(string text,int x,int y,int width,int limit){
            var frame=new InputFrame{Bounds=new Rectangle(x,y,width,34)};var e=new TextBox{Text=text,Bounds=new Rectangle(10,7,width-20,22),MaxLength=limit,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",10.5f),ForeColor=Ink,BackColor=Fill};frame.Controls.Add(e);Controls.Add(frame);
            e.KeyDown+=delegate(object sender,KeyEventArgs a){if(a.KeyCode==Keys.Enter){a.SuppressKeyPress=true;SaveNow();}};return e;
        }
        EditorButton Btn(string text,int x,int y,int w,int h,bool primary){var b=new EditorButton{Text=text,Bounds=new Rectangle(x,y,w,h),Primary=primary,Font=new Font("Segoe UI Semibold",10),ForeColor=primary?Surface:Ink,BackColor=Surface,TabStop=true};Controls.Add(b);return b;}
        void Localize(){
            heading.Text=T("Настройки","Settings");language.Text=english?"RU":"EN";language.AccessibleName=english?"Switch to Russian":"Переключить язык";
            nameLabel.Text=T("Имя Дота","Dot name");autoLabel.Text=T("Автоимя из ChatGPT","Use ChatGPT name");automatic.AccessibleName=autoLabel.Text;trayLabel.Text=T("Значок в трее","Show tray icon");tray.AccessibleName=trayLabel.Text;voiceLabel.Text=T("Голосовое управление микрофоном","Voice microphone control");voiceMic.AccessibleName=voiceLabel.Text;muteLabel.Text=T("Выключить микрофон","Mute phrase");unmuteLabel.Text=T("Включить микрофон","Unmute phrase");mutePhrase.AccessibleName=muteLabel.Text;unmutePhrase.AccessibleName=unmuteLabel.Text;hint.Text=T("Ручное имя используется как запасное.","The manual name is used as a fallback.");
            phraseLabel.Text=T("Фраза вызова","Wake phrase");name.AccessibleName=nameLabel.Text;phrase.AccessibleName=phraseLabel.Text;
            back.AccessibleName=T("Назад","Back");cancel.Text=T("Отмена","Cancel");save.Text=T("Сохранить","Save");debug.Text=T("Диагностика","Diagnostics");ValidateHint();VolumeText();updates.Refresh();
        }
        internal void SetVoiceForTest(bool enabled){voiceMic.Checked=enabled;}
        internal void TestVisibility(){bool before=voiceMic.Checked;voiceMic.Checked=false;if(mutePhrase.Parent.Visible||unmutePhrase.Parent.Visible||volume.Visible||Height>=587)throw new Exception("Inline voice options not collapsed");voiceMic.Checked=true;if(!mutePhrase.Parent.Visible||!unmutePhrase.Parent.Visible||!volume.Visible||Height!=587)throw new Exception("Inline voice options not expanded");voiceMic.Checked=before;}
        void ApplyVoiceVisibility(){bool enabled=voiceMic.Checked;foreach(Control c in new Control[]{muteLabel,unmuteLabel,mutePhrase.Parent,unmutePhrase.Parent,voiceHint,volumeLabel,volume})c.Visible=enabled;int shift=enabled?0:180;update.Top=debug.Top=489-shift;updateStatus.Top=526-shift;save.Top=cancel.Top=551-shift;Height=587-shift;Invalidate();}
        void VolumeText(){volumeLabel.Text=T("Громкость сигнала","Feedback volume")+" · "+volume.Value+"%";volume.AccessibleName=volumeLabel.Text;}
        void ValidateHint(){voiceHint.Text=T("Две разные фразы, язык как у вызова.","Two phrases in the wake phrase language.");string v=Normalize(phrase.Text);validation.ForeColor=Sub;
            string lang=PhraseLanguage(v);validation.Text=lang=="ja"?T("Модель: японская","Japanese recognition model"):lang=="en"?T("Модель: английская","English recognition model"):lang=="ru"?T("Модель: русская","Russian recognition model"):T("Английская, русская или японская фраза.","English, Russian or Japanese (ねえドット).");
        }
        void SaveNow(){
            if(voiceMic.Checked&&!VoicePhrases.Valid(phrase.Text,mutePhrase.Text,unmutePhrase.Text)){validation.ForeColor=Color.FromArgb(255,155,150);validation.Text=T("Проверьте две разные фразы и язык.","Check both distinct phrases and language.");return;}
            if(!ValidName(name.Text)||!ValidPhrase(phrase.Text)){validation.ForeColor=Color.FromArgb(255,155,150);validation.Text=T("Проверь имя и фразу.","Check your name and phrase.");return;}
            try{value.Name=name.Text;value.Phrase=Normalize(phrase.Text);value.Automatic=automatic.Checked;value.TrayVisible=tray.Checked;value.VoiceMic=voiceMic.Checked;value.VoiceVolume=volume.Value;value.MutePhrase=mutePhrase.Text;value.UnmutePhrase=unmutePhrase.Text;value.Save();if(Saved!=null)Saved();}
            catch(Exception ex){validation.ForeColor=Color.FromArgb(255,155,150);validation.Text=ex.Message;}
        }
        static GraphicsPath R(RectangleF r,float radius){var p=new GraphicsPath();float d=2*radius;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
        sealed class InputFrame:Panel{public InputFrame(){DoubleBuffered=true;BackColor=Fill;}protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Surface);g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=R(new RectangleF(.5f,.5f,Width-1,Height-1),9))using(var b=new SolidBrush(Fill))using(var pen=new Pen(Border)){g.FillPath(b,p);g.DrawPath(pen,p);}}}
        sealed class EditorButton:Button{public bool Primary;bool hover,pressed;public EditorButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;}
            protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}protected override void OnMouseLeave(EventArgs e){hover=pressed=false;Invalidate();base.OnMouseLeave(e);}protected override void OnMouseDown(MouseEventArgs e){pressed=true;Invalidate();base.OnMouseDown(e);}protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
            protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Surface);g.SmoothingMode=SmoothingMode.AntiAlias;Color color=Primary?(pressed?Color.FromArgb(195,195,195):hover?Color.FromArgb(220,220,220):Ink):hover?Border:Fill;
                using(var p=R(new RectangleF(.5f,.5f,Width-1,Height-1),Math.Min(Height/2f-.5f,17)))using(var b=new SolidBrush(color)){g.FillPath(b,p);if(Focused)using(var pen=new Pen(Sub))g.DrawPath(pen,p);}
                TextRenderer.DrawText(g,Text,Font,ClientRectangle,ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
            }}
        sealed class Switch:CheckBox{public Switch(){AutoSize=false;BackColor=Surface;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);CheckedChanged+=delegate{Invalidate();};}
            protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Surface);g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=R(new RectangleF(.5f,.5f,Width-1,Height-1),11.5f))using(var b=new SolidBrush(Checked?Ink:Border)){g.FillPath(b,p);if(Focused)using(var pen=new Pen(Sub))g.DrawPath(pen,p);}using(var b=new SolidBrush(Checked?Surface:Sub))g.FillEllipse(b,Checked?Width-20:3,3,18,18);}
        }
    }
}
