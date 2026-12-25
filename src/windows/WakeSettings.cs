using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Text.RegularExpressions;

internal sealed class WakeSettings {
    public string Name="Dot", Phrase="hey dot"; public bool Automatic; public bool TrayVisible=true; public bool AutoUpdateCheck=true; public bool VoiceMic=true; public int VoiceVolume=35; public string MutePhrase="dot microphone off",UnmutePhrase="dot microphone on";
    static string PathName {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings.txt");}} static string TrayPath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tray-visible.txt");}}
    public static WakeSettings Read(){
        var s=new WakeSettings();try{var lines=File.ReadAllLines(PathName,Encoding.UTF8);
        if(lines.Length==3&&ValidName(lines[1])&&ValidPhrase(lines[2])){s.Automatic=lines[0]=="auto";s.Name=lines[1];s.Phrase=Normalize(lines[2]);}}catch{}try{s.TrayVisible=File.ReadAllText(TrayPath).Trim()!="0";}catch{}s.AutoUpdateCheck=UpdateClient.StartupEnabled(AppDomain.CurrentDomain.BaseDirectory);VoicePhrases.Read(AppDomain.CurrentDomain.BaseDirectory,s.Phrase,out s.VoiceMic,out s.MutePhrase,out s.UnmutePhrase);try{int v;if(Int32.TryParse(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-volume.txt")).Trim(),out v))s.VoiceVolume=Math.Max(0,Math.Min(100,v));}catch{}return s;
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
        File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"update-check.txt"),AutoUpdateCheck?"1":"0",new UTF8Encoding(false));VoicePhrases.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-mic.txt"),VoiceMic,MutePhrase,UnmutePhrase);File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-volume.txt"),VoiceVolume.ToString(),new UTF8Encoding(false));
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
            for(int language=0;language<2;language++){
                f.SetEnglish(language==0);
                for(int page=0;page<3;page++){
                    f.SelectPage(page);Application.DoEvents();
                    using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,f.Width,f.Height));bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-settings-"+(language==0?"en-":"ru-")+page+".png"));}
                }
            }
            f.SelectPage(0);using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,f.Width,f.Height));bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-settings.png"));}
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
    // Both tray settings and the in-call drawer share one compact editor.
    sealed class SettingsDialog:Form {
        readonly InlineSettings editor;
        [DllImport("user32.dll")]static extern bool ReleaseCapture();
        [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int message,IntPtr w,IntPtr l);
        public SettingsDialog(WakeSettings s){
            Text="DotWake Settings";StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.None;BackColor=InlineSettings.Surface;ForeColor=Color.FromArgb(250,249,248);Font=new Font("Segoe UI",10);TopMost=true;DoubleBuffered=true;KeyPreview=true;
            editor=new InlineSettings(s);editor.Location=new Point(14,14);Controls.Add(editor);
            editor.Back+=delegate{DialogResult=DialogResult.Cancel;Close();};
            editor.Saved+=delegate{DialogResult=DialogResult.OK;Close();};
            editor.DragHeader+=delegate{ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);};
            editor.SizeChanged+=delegate{Arrange();};Resize+=delegate{SetRegion();};Shown+=delegate{Arrange();};
            KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape){DialogResult=DialogResult.Cancel;Close();}};
            Arrange();
        }
        void Arrange(){ClientSize=new Size(editor.Width+28,editor.Height+28);SetRegion();if(Visible){var a=Screen.FromControl(this).WorkingArea;Left=Math.Max(a.Left,Math.Min(Left,a.Right-Width));Top=Math.Max(a.Top,Math.Min(Top,a.Bottom-Height));}}
        void SetRegion(){if(Width<40||Height<40)return;using(var p=InlineSettings.R(new RectangleF(0,0,Width,Height),18)){if(Region!=null)Region.Dispose();Region=new Region(p);}}
        internal void TestVisibility(){editor.TestVisibility();}
        internal void SelectPage(int i){editor.SelectPageForTest(i);}
        internal void SetEnglish(bool value){editor.SetEnglish(value);}
    }
    internal sealed class InlineSettings:Panel {
        internal static readonly Color Surface=Color.FromArgb(47,44,44);
        static readonly Color Fill=Color.FromArgb(58,55,55),Border=Color.FromArgb(77,73,73),Ink=Color.FromArgb(250,249,248),Sub=Color.FromArgb(203,198,196),Selected=Color.FromArgb(76,72,71),Divider=Color.FromArgb(68,64,64),Error=Color.FromArgb(255,161,153);
        readonly WakeSettings value;bool english;
        readonly Panel[] pages=new Panel[3];readonly int[] heights={237,390,438};
        readonly Panel voiceDetails; readonly Label deviceLabel,deviceHint,fallbackLabel,fallbackHint; readonly EditorButton inputDevice,refreshDevices; readonly Switch fallbackMic; readonly ContextMenuStrip inputMenu; AudioInput.Choice audioSelection,initialAudio; AudioInput.Catalog audioCatalog; bool loadingAudio,loadedAudio;
        readonly EditorButton[] tabs=new EditorButton[3],startupButtons=new EditorButton[3]; StartupOptions.Mode startupMode,initialStartup; readonly Label startupLabel,startupHint,autoUpdateLabel;readonly Switch autoUpdate;
        readonly Label heading,nameLabel,autoLabel,nameHint,phraseLabel,modelHint,voiceLabel,voiceDescription,muteLabel,unmuteLabel,voiceHint,volumeLabel,trayLabel,trayHint,updateHeading,updateStatus,debugHeading,debugHint,error;
        readonly TextBox name,phrase,mutePhrase,unmutePhrase;
        readonly Switch automatic,tray,voiceMic;
        readonly EditorButton back,language,save,cancel,update,debug;
        readonly VolumeSlider volume;readonly UpdateClient.ButtonFlow updates;
        int page;
        public event Action Saved,Back,DragHeader;
        string T(string ru,string en){return english?en:ru;}
        public InlineSettings(WakeSettings settings){
            value=settings;english=PhraseLanguage(settings.Phrase)!="ru";Size=new Size(306,380);BackColor=Surface;DoubleBuffered=true;
            back=Btn(this,"‹",2,0,30,30,false);back.Click+=delegate{if(Back!=null)Back();};
            heading=Lbl(this,"",42,3,211,26,13,true,Ink);heading.MouseDown+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left&&DragHeader!=null)DragHeader();};
            language=Btn(this,"",262,0,42,30,false);language.Click+=delegate{SetEnglish(!english);};
            for(int i=0;i<3;i++){int index=i;tabs[i]=Btn(this,"",2+i*102,40,98,34,false);tabs[i].IsTab=true;tabs[i].AccessibleRole=AccessibleRole.PageTab;tabs[i].Click+=delegate{SelectPage(index);};tabs[i].KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right){int next=(index+(e.KeyCode==Keys.Left?2:1))%3;SelectPage(next);tabs[next].Focus();e.Handled=true;}};}
            Rule(this,82);
            for(int i=0;i<pages.Length;i++){pages[i]=new Panel{Bounds=new Rectangle(0,94,306,heights[i]),BackColor=Surface,Visible=false};Controls.Add(pages[i]);}
            var call=pages[0];
            nameLabel=Lbl(call,"",2,0,302,22,10,true,Ink);
            name=Box(call,settings.Name,2,25,302,60);
            autoLabel=Lbl(call,"",2,71,250,23,10,true,Ink);
            automatic=Toggle(call,263,70,settings.Automatic);
            nameHint=Lbl(call,"",2,98,302,28,9,false,Sub);
            Rule(call,132);
            phraseLabel=Lbl(call,"",2,146,302,22,10,true,Ink);
            phrase=Box(call,settings.Phrase,2,171,302,100);
            modelHint=Lbl(call,"",2,211,302,25,9,false,Sub);

            var mic=pages[1];
            audioSelection=initialAudio=AudioInput.Read();
            deviceLabel=Lbl(mic,"",2,0,260,24,10,true,Ink);
            refreshDevices=Btn(mic,"↻",267,0,37,25,false);refreshDevices.Click+=delegate{LoadAudio();};
            inputDevice=Btn(mic,"",2,29,302,36,false);inputDevice.IsDropdown=true;inputDevice.AccessibleRole=AccessibleRole.ComboBox;
            inputMenu=new ContextMenuStrip{BackColor=Fill,ForeColor=Ink,ShowImageMargin=false,RenderMode=ToolStripRenderMode.Professional,Renderer=new ToolStripProfessionalRenderer(new InputColors()){RoundedEdges=false}};
            inputDevice.Click+=delegate{inputMenu.Show(inputDevice,new Point(0,inputDevice.Height+3));};
            Disposed+=delegate{inputMenu.Dispose();};
            deviceHint=Lbl(mic,"",2,68,302,30,9,false,Sub);
            fallbackLabel=Lbl(mic,"",2,105,250,24,10,true,Ink);fallbackMic=Toggle(mic,263,104,initialAudio!=null&&initialAudio.fallback);fallbackMic.CheckedChanged+=delegate{UpdateDeviceHint();};
            fallbackHint=Lbl(mic,"",2,135,302,35,9,false,Sub);Rule(mic,174);
            voiceLabel=Lbl(mic,"",2,187,250,24,11,true,Ink);voiceMic=Toggle(mic,263,187,settings.VoiceMic);
            voiceDescription=Lbl(mic,"",2,216,302,39,9,false,Sub);
            voiceDetails=new Panel{Bounds=new Rectangle(0,259,306,211),BackColor=Surface};mic.Controls.Add(voiceDetails);Rule(voiceDetails,0);
            muteLabel=Lbl(voiceDetails,"",2,12,302,20,10,true,Ink);mutePhrase=Box(voiceDetails,settings.MutePhrase,2,35,302,100);
            unmuteLabel=Lbl(voiceDetails,"",2,79,302,20,10,true,Ink);unmutePhrase=Box(voiceDetails,settings.UnmutePhrase,2,102,302,100);
            voiceHint=Lbl(voiceDetails,"",2,142,302,25,9,false,Sub);Rule(voiceDetails,172);
            volumeLabel=Lbl(voiceDetails,"",2,182,169,26,9,true,Ink);volume=new VolumeSlider{Bounds=new Rectangle(172,177,132,32),Value=settings.VoiceVolume,BackColor=Surface};voiceDetails.Controls.Add(volume);volume.ValueChanged+=delegate{VolumeText();};

            var app=pages[2];
            trayLabel=Lbl(app,"",2,0,250,24,10,true,Ink);tray=Toggle(app,263,0,settings.TrayVisible);
            trayHint=Lbl(app,"",2,30,302,34,9,false,Sub);Rule(app,70);
            initialStartup=startupMode=StartupOptions.Read();
            startupLabel=Lbl(app,"",2,81,302,23,10,true,Ink);
            for(int i=0;i<3;i++){int selected=i;startupButtons[i]=Btn(app,"",2+i*102,108,98,32,false);startupButtons[i].IsTab=true;startupButtons[i].Click+=delegate{startupMode=(StartupOptions.Mode)selected;UpdateStartup();};}
            startupHint=Lbl(app,"",2,147,302,29,9,false,Sub);Rule(app,180);
            updateHeading=Lbl(app,"",2,192,302,23,11,true,Ink);
            autoUpdateLabel=Lbl(app,"",2,220,255,25,9,true,Ink);autoUpdate=Toggle(app,263,220,settings.AutoUpdateCheck);
            updateStatus=Lbl(app,"",2,257,302,25,9,false,Sub);
            update=Btn(app,"",2,286,302,36,false);updates=new UpdateClient.ButtonFlow(update,updateStatus,()=>english);
            Rule(app,332);
            debugHeading=Lbl(app,"",2,344,302,24,11,true,Ink);
            debugHint=Lbl(app,"",2,372,302,31,9,false,Sub);
            debug=Btn(app,"",2,407,302,30,false);debug.Click+=delegate{try{SpeechDebugWindow.Open();}catch(Exception ex){ShowError(ex.Message);}};

            error=Lbl(this,"",2,340,302,30,9,false,Error);error.Visible=false;
            cancel=Btn(this,"",2,370,142,38,false);save=Btn(this,"",155,370,149,38,true);
            cancel.Click+=delegate{if(Back!=null)Back();};save.Click+=delegate{SaveNow();};
            string priorPhrase=phrase.Text;phrase.TextChanged+=delegate{if(VoicePhrases.Language(priorPhrase)!=VoicePhrases.Language(phrase.Text)&&VoicePhrases.AreDefaults(priorPhrase,mutePhrase.Text,unmutePhrase.Text)){var defaults=VoicePhrases.Defaults(phrase.Text);mutePhrase.Text=defaults[0];unmutePhrase.Text=defaults[1];}priorPhrase=phrase.Text;ModelHint();};
            voiceMic.CheckedChanged+=delegate{Arrange();};
            Localize();SelectPage(0);
        }
        void Rule(Control owner,int y){owner.Controls.Add(new Panel{Bounds=new Rectangle(2,y,302,1),BackColor=Divider});}
        Label Lbl(Control owner,string text,int x,int y,int w,int h,int size,bool semibold,Color color){
            var l=new Label{Text=text,Bounds=new Rectangle(x,y,w,h),Font=new Font(semibold?"Segoe UI Semibold":"Segoe UI",size),ForeColor=color,BackColor=Surface};owner.Controls.Add(l);return l;
        }
        TextBox Box(Control owner,string text,int x,int y,int width,int limit){
            var frame=new InputFrame{Bounds=new Rectangle(x,y,width,36)};var e=new TextBox{Text=text,Bounds=new Rectangle(11,8,width-22,23),MaxLength=limit,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",10.5f),ForeColor=Ink,BackColor=Fill};frame.Controls.Add(e);owner.Controls.Add(frame);
            e.Enter+=delegate{frame.Invalidate();};e.Leave+=delegate{frame.Invalidate();};
            e.KeyDown+=delegate(object sender,KeyEventArgs a){if(a.KeyCode==Keys.Enter){a.SuppressKeyPress=true;SaveNow();}};return e;
        }
        Switch Toggle(Control owner,int x,int y,bool state){var c=new Switch{Bounds=new Rectangle(x,y,41,24),Checked=state,AccessibleRole=AccessibleRole.CheckButton};owner.Controls.Add(c);return c;}
        EditorButton Btn(Control owner,string text,int x,int y,int w,int h,bool primary){
            var b=new EditorButton{Text=text,Bounds=new Rectangle(x,y,w,h),Primary=primary,Font=new Font("Segoe UI Semibold",10),ForeColor=primary?Surface:Ink,BackColor=Surface,TabStop=true};owner.Controls.Add(b);return b;
        }
        void SelectPage(int index){page=Math.Max(0,Math.Min(2,index));error.Text="";error.Visible=false;Arrange();if(page==2)updates.Refresh();if(page==1&&!loadedAudio&&!loadingAudio)LoadAudio();}
        void Arrange(){
            voiceDetails.Visible=voiceMic.Checked;
            voiceDescription.Text=voiceMic.Checked?T("Команды распознаются локально во время звонка.","Voice commands are recognized locally during calls."):T("Голосовые команды микрофона отключены.","Microphone voice commands are off.");
            heights[1]=voiceMic.Checked?474:259;
            for(int i=0;i<pages.Length;i++){pages[i].Height=heights[i];pages[i].Visible=i==page;tabs[i].Active=i==page;tabs[i].Invalidate();}
            int bottom=94+heights[page]+10;
            error.Visible=!String.IsNullOrEmpty(error.Text);if(error.Visible){error.Top=bottom;bottom+=34;}
            cancel.Top=save.Top=bottom;Height=bottom+42;Invalidate();
        }
        void ShowError(string text){error.Text=text;Arrange();}
        internal void SetEnglish(bool en){english=en;Localize();Arrange();}
        void Localize(){
            heading.Text=T("Настройки","Settings");language.Text=english?"RU":"EN";language.AccessibleName=english?"Switch to Russian":"Переключить на английский";
            tabs[0].Text=T("Вызов","Call");tabs[1].Text=T("Микрофон","Microphone");tabs[2].Text=T("Приложение","App");foreach(var tab in tabs)tab.AccessibleName=tab.Text;
            nameLabel.Text=T("Имя Дота","Dot name");autoLabel.Text=T("Автоимя из ChatGPT","Use ChatGPT name");automatic.AccessibleName=autoLabel.Text;
            nameHint.Text=T("Ручное имя используется, если автоимя недоступно.","Manual name is used if ChatGPT name is unavailable.");
            phraseLabel.Text=T("Фраза вызова","Wake phrase");name.AccessibleName=nameLabel.Text;phrase.AccessibleName=phraseLabel.Text;
            deviceLabel.Text=T("Микрофон DotWake","DotWake microphone");inputDevice.AccessibleName=deviceLabel.Text;refreshDevices.AccessibleName=T("Обновить список микрофонов","Refresh microphones");fallbackLabel.Text=T("Автоматическое переключение","Automatic fallback");fallbackMic.AccessibleName=fallbackLabel.Text;fallbackHint.Text=T("Если основной недоступен, использовать системный и затем вернуться обратно.","Use the system input if unavailable, then return to the preferred microphone.");RenderInputs();
            voiceLabel.Text=T("Управление голосом","Voice control");voiceMic.AccessibleName=voiceLabel.Text;
            muteLabel.Text=T("Фраза выключения","Mute phrase");unmuteLabel.Text=T("Фраза включения","Unmute phrase");mutePhrase.AccessibleName=muteLabel.Text;unmutePhrase.AccessibleName=unmuteLabel.Text;
            voiceHint.Text=T("Две разные фразы на языке вызова.","Two distinct phrases in the wake phrase language.");
            trayLabel.Text=T("Значок в трее","System tray icon");tray.AccessibleName=trayLabel.Text;
            trayHint.Text=T("Показывает состояние DotWake в панели задач.","Shows DotWake status in the notification area.");
            startupLabel.Text=T("Автозапуск","Startup");startupButtons[0].Text=T("Вручную","Manual");startupButtons[1].Text="Windows";startupButtons[2].Text="ChatGPT";UpdateStartup();
            updateHeading.Text=T("Обновления","Updates");autoUpdateLabel.Text=T("Проверять при запуске","Check at startup");autoUpdate.AccessibleName=autoUpdateLabel.Text;debugHeading.Text=T("Диагностика речи","Speech diagnostics");
            debugHint.Text=T("Распознаваемый текст и уровень микрофона.","See recognized speech and microphone level.");
            debug.Text=T("Открыть диагностику","Open diagnostics");
            back.AccessibleName=T("Назад","Back");cancel.Text=T("Отмена","Cancel");save.Text=T("Сохранить","Save");
            ModelHint();VolumeText();updates.Refresh();
        }
        sealed class InputColors:ProfessionalColorTable{
            public override Color ToolStripDropDownBackground{get{return Fill;}}public override Color MenuItemSelected{get{return Selected;}}public override Color MenuItemBorder{get{return Border;}}public override Color MenuBorder{get{return Border;}}
            public override Color ImageMarginGradientBegin{get{return Fill;}}public override Color ImageMarginGradientMiddle{get{return Fill;}}public override Color ImageMarginGradientEnd{get{return Fill;}}
        }
        static bool SameAudio(AudioInput.Choice a,AudioInput.Choice b){return a==null?b==null:a.Same(b);}
        void UpdateDeviceHint(){
            bool missing=audioSelection!=null&&audioCatalog!=null&&(audioCatalog.devices==null||!audioCatalog.devices.Exists(x=>x.Same(audioSelection)));
            deviceHint.Text=loadingAudio?T("Получаю список устройств…","Loading microphones…"):missing?(fallbackMic.Checked?T("Недоступен. Разрешён системный резерв.","Unavailable. System fallback allowed."):T("Устройство недоступно. Ожидаю подключения.","Device unavailable. Waiting for connection.")):T("Только для DotWake, не меняет ввод ChatGPT.","For DotWake only; does not change ChatGPT input.");
            deviceHint.ForeColor=missing?Error:Sub;
        }
        void SelectInput(AudioInput.Choice choice){
            audioSelection=choice;if(choice==null)fallbackMic.Checked=false;RenderInputs();
        }
        void MenuInput(AudioInput.Choice choice,string label){
            var item=new ToolStripMenuItem(label){ForeColor=Ink,Checked=SameAudio(choice,audioSelection)};
            item.Click+=delegate{SelectInput(choice);};inputMenu.Items.Add(item);
        }
        void RenderInputs(){
            while(inputMenu.Items.Count>0){var old=inputMenu.Items[0];inputMenu.Items.RemoveAt(0);old.Dispose();}
            string first=T("По умолчанию Windows","Windows default");
            if(audioCatalog!=null&&!String.IsNullOrEmpty(audioCatalog.@default))first+=" · "+audioCatalog.@default;
            MenuInput(null,first);
            if(audioCatalog!=null&&audioCatalog.devices!=null)foreach(var choice in audioCatalog.devices)MenuInput(choice,choice.name);
            if(audioSelection!=null&&(audioCatalog==null||audioCatalog.devices==null||!audioCatalog.devices.Exists(x=>x.Same(audioSelection))))MenuInput(audioSelection,audioSelection.name+(audioCatalog!=null?T(" (недоступен)"," (unavailable)"):""));
            inputDevice.Text=audioSelection==null?first:audioSelection.name;
            fallbackMic.Enabled=audioSelection!=null;fallbackLabel.ForeColor=fallbackMic.Enabled?Ink:Sub;
            UpdateDeviceHint();
        }        void LoadAudio(){
            if(loadingAudio)return;loadingAudio=true;refreshDevices.Enabled=false;UpdateDeviceHint();
            System.Threading.ThreadPool.QueueUserWorkItem(delegate{
                AudioInput.Catalog list=null;try{list=AudioInput.Enumerate();}catch{}
                if(IsDisposed||!IsHandleCreated)return;
                try{BeginInvoke((Action)delegate{if(IsDisposed)return;loadingAudio=false;loadedAudio=true;refreshDevices.Enabled=true;if(list!=null)audioCatalog=list;RenderInputs();if(list==null){deviceHint.Text=T("Не удалось обновить список. Повтори попытку.","Could not refresh the list. Try again.");deviceHint.ForeColor=Error;}});}catch(InvalidOperationException){}
            });
        }        void UpdateStartup(){for(int i=0;i<3;i++){startupButtons[i].Active=i==(int)startupMode;startupButtons[i].AccessibleName=startupButtons[i].Text;startupButtons[i].Invalidate();}startupHint.Text=startupMode==StartupOptions.Mode.Windows?T("Запускается при входе в Windows.","Starts when you sign in to Windows."):startupMode==StartupOptions.Mode.ChatGPT?T("Запускается при открытии ChatGPT.","Starts when ChatGPT opens."):T("Запускается только по твоей команде.","Starts only when you launch it.");}
        void ModelHint(){string lang=PhraseLanguage(phrase.Text);modelHint.ForeColor=Sub;
            modelHint.Text=lang=="ja"?T("Распознавание: японский","Recognition: Japanese"):lang=="en"?T("Распознавание: английский","Recognition: English"):lang=="ru"?T("Распознавание: русский","Recognition: Russian"):T("Выберите русскую, английскую или японскую фразу.","Use an English, Russian or Japanese phrase.");
        }
        void VolumeText(){volumeLabel.Text=T("Громкость сигнала","Feedback volume")+" · "+volume.Value+"%";volume.AccessibleName=volumeLabel.Text;}
        void SaveNow(){
            if(!ValidName(name.Text)||!ValidPhrase(phrase.Text)){SelectPage(0);ShowError(T("Проверь имя и фразу вызова.","Check your name and wake phrase."));return;}
            if(voiceMic.Checked&&!VoicePhrases.Valid(phrase.Text,mutePhrase.Text,unmutePhrase.Text)){SelectPage(1);ShowError(T("Укажи две разные фразы на языке вызова.","Use two distinct phrases in the wake phrase language."));return;}
            try{value.Name=name.Text;value.Phrase=Normalize(phrase.Text);value.Automatic=automatic.Checked;value.TrayVisible=tray.Checked;value.AutoUpdateCheck=autoUpdate.Checked;value.VoiceMic=voiceMic.Checked;value.VoiceVolume=volume.Value;value.MutePhrase=mutePhrase.Text;value.UnmutePhrase=unmutePhrase.Text;value.Save();if(!SameAudio(initialAudio,audioSelection)||(audioSelection!=null&&fallbackMic.Checked!=(initialAudio!=null&&initialAudio.fallback))){var chosen=audioSelection==null?null:new AudioInput.Choice{name=audioSelection.name,hostapi=audioSelection.hostapi,fallback=fallbackMic.Checked};AudioInput.Save(chosen);initialAudio=chosen;}if(startupMode!=initialStartup){StartupOptions.Save(startupMode);initialStartup=startupMode;}if(Saved!=null)Saved();}
            catch(Exception ex){ShowError(ex.Message);}
        }
        internal void SelectPageForTest(int i){SelectPage(i);}
        internal void SetVoiceForTest(bool enabled){page=1;voiceMic.Checked=enabled;SelectPage(1);}
        internal void TestVisibility(){
            SelectPage(0);if(!name.Parent.Visible||voiceDetails.Visible||tray.Visible)throw new Exception("Call group not isolated");
            string before=name.Text;name.Text="Test draft";SelectPage(1);
            bool previous=voiceMic.Checked;voiceMic.Checked=false;int small=Height;
            if(!inputDevice.Visible||mutePhrase.Parent.Visible||unmutePhrase.Parent.Visible||volume.Visible)throw new Exception("Voice options visible while off");
            voiceMic.Checked=true;if(!mutePhrase.Parent.Visible||!unmutePhrase.Parent.Visible||!volume.Visible||Height<=small)throw new Exception("Voice options failed to expand");
            SelectPage(2);if(!tray.Visible||!startupButtons[0].Visible||!startupButtons[1].Visible||!startupButtons[2].Visible||!update.Visible||!debug.Visible||name.Parent.Visible||volume.Visible)throw new Exception("App group not isolated");
            SelectPage(1);var beforeAudio=audioSelection;bool backup=fallbackMic.Checked;var beforeCatalog=audioCatalog;audioCatalog=new AudioInput.Catalog{devices=new System.Collections.Generic.List<AudioInput.Choice>{new AudioInput.Choice{name="Test mic",hostapi="Windows WASAPI"}}};SelectInput(audioCatalog.devices[0]);if(!fallbackMic.Enabled||inputMenu.Items.Count!=2)throw new Exception("Input selection failed");fallbackMic.Checked=true;SelectInput(null);if(fallbackMic.Enabled||fallbackMic.Checked)throw new Exception("Default must not use fallback");audioCatalog=beforeCatalog;SelectInput(beforeAudio);fallbackMic.Checked=backup;SelectPage(0);if(name.Text!="Test draft")throw new Exception("Draft lost on tab switch");name.Text=before;voiceMic.Checked=previous;Arrange();
        }
        internal static GraphicsPath R(RectangleF r,float radius){var p=new GraphicsPath();float d=radius*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
        sealed class InputFrame:Panel{
            public InputFrame(){DoubleBuffered=true;BackColor=Fill;}
            protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Surface);g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=R(new RectangleF(.5f,.5f,Width-1,Height-1),9))using(var b=new SolidBrush(Fill))using(var pen=new Pen(ContainsFocus?Sub:Border)){g.FillPath(b,p);g.DrawPath(pen,p);}}
        }
        sealed class EditorButton:Button{
            public bool Primary,IsTab,Active,IsDropdown;bool hover,pressed;
            public EditorButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;}
            protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}protected override void OnMouseLeave(EventArgs e){hover=pressed=false;Invalidate();base.OnMouseLeave(e);}protected override void OnMouseDown(MouseEventArgs e){pressed=true;Invalidate();base.OnMouseDown(e);}protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;g.Clear(Surface);g.SmoothingMode=SmoothingMode.AntiAlias;
                Color color=Primary?(pressed?Color.FromArgb(195,195,195):hover?Color.FromArgb(220,220,220):Ink):IsTab?(Active?Selected:hover?Fill:Surface):hover?Border:Fill;
                using(var p=R(new RectangleF(.5f,.5f,Width-1,Height-1),IsTab||IsDropdown?9:Math.Min(Height/2f-.5f,17)))using(var b=new SolidBrush(color)){g.FillPath(b,p);if(Focused||IsTab&&Active)using(var pen=new Pen(Focused?Sub:Border))g.DrawPath(pen,p);}
                if(IsDropdown){TextRenderer.DrawText(g,Text,Font,new Rectangle(10,0,Width-39,Height),Ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);using(var pen=new Pen(Sub,1.5f)){g.DrawLines(pen,new[]{new PointF(Width-23,Height/2f-2),new PointF(Width-18,Height/2f+3),new PointF(Width-13,Height/2f-2)});}}else TextRenderer.DrawText(g,Text,Font,ClientRectangle,IsTab&&!Active?Sub:ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
            }
        }
        sealed class Switch:CheckBox{
            public Switch(){AutoSize=false;BackColor=Surface;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);CheckedChanged+=delegate{Invalidate();};Cursor=Cursors.Hand;}
            protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Surface);g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=R(new RectangleF(.5f,.5f,Width-1,Height-1),11.5f))using(var b=new SolidBrush(Checked?Ink:Border)){g.FillPath(b,p);if(Focused)using(var pen=new Pen(Sub))g.DrawPath(pen,p);}using(var b=new SolidBrush(Checked?Surface:Sub))g.FillEllipse(b,Checked?Width-20:3,3,18,18);}
        }
    }
}
