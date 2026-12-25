using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;
using UIA = System.Windows.Automation;

internal static class Program {
    [STAThread]
    static void Main(string[] args) {
        if(args.Length==1&&args[0]=="--test-call-detection"){CallPanel.TestCallDetection();return;}
        if(args.Length==1&&args[0]=="--debug"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);SpeechDebugWindow.Run();return;}
        if(args.Length==1&&args[0]=="--test-update"){UpdateClient.Test();return;}if(args.Length==1&&args[0]=="--test-debug"){SpeechDebugWindow.Test();WakeSettings.TestVisibility();return;}
        if(args.Length==1&&args[0]=="--activity-self-test"){CallPanel.TestActivitySignals();WakeSettings.Test();return;} if(args.Length==1&&args[0]=="--render-settings-preview"){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);WakeSettings.Render();return;} if(args.Length==1&&args[0]=="--settings"){try{using(var signal=EventWaitHandle.OpenExisting(@"Local\DotWake.OpenSettings")){signal.Set();return;}}catch(WaitHandleCannotBeOpenedException){}Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);WakeSettings.Edit(null);return;}
        bool preview = args.Length == 1 && args[0] == "--preview";
        bool initiated=Array.IndexOf(args,"--initiated")>=0;
        int startedIndex=Array.IndexOf(args,"--started-ms");long startedMs=0;
        if(startedIndex>=0&&startedIndex+1<args.Length)long.TryParse(args[startedIndex+1],out startedMs);
        bool created;
        using (var mutex = new Mutex(true, (args.Length==1 && (args[0]=="--render-preview"||args[0]=="--test-inline"||args[0]=="--test-controls"||args[0]=="--test-layout-motion")) ? @"Local\DotWake.RenderPreview" : (preview ? @"Local\DotWake.PanelPreview" : @"Local\DotWake.CallPanel"), out created)) {
            if (!created) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==1 && args[0]=="--render-preview"){using(var panel=new CallPanel(true)){panel.RenderPreviews();}return;}if(args.Length==1&&args[0]=="--test-inline"){using(var panel=new CallPanel(true)){panel.TestInline();}return;}if(args.Length==1&&args[0]=="--test-controls"){using(var panel=new CallPanel(true)){panel.TestControlClicks();}return;} if(args.Length==1&&args[0]=="--test-layout-motion"){using(var panel=new CallPanel(true)){panel.TestLayoutMotion();}return;} Application.Run(new CallPanel(preview,initiated,startedMs));
        }
    }
}
internal sealed class CallPanel : Form {
    static readonly Color Surface = Color.FromArgb(47, 44, 44);
    static readonly Color Neutral = Color.FromArgb(58, 55, 55);
    static readonly Color Red = Color.FromArgb(224, 46, 42);
    static readonly Color TextColor = Color.FromArgb(250, 249, 248);
    static readonly Color Secondary = Color.FromArgb(203, 198, 196);
    readonly bool preview, initiated; WakeSettings settings=WakeSettings.Read(); string detectedName; string DisplayName {get{return settings.Automatic&&!String.IsNullOrWhiteSpace(detectedName)?detectedName:settings.Name;}} void EditWakeSettings(){ShowInlineSettings();}
    readonly Label title, clock;
    readonly Button mic, end, openFallback, backgroundFallback; bool fallbackShown, controlsRevealed;
    readonly PanelTip tips;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Stopwatch lifetime = Stopwatch.StartNew();
    readonly System.Windows.Forms.Timer avatarTimer = new System.Windows.Forms.Timer();
    readonly Bitmap reference, mutedReference, micNormalGlyph, micMutedGlyph, phoneGlyph;
    readonly string[] avatarStates = {"ready","thinking","working","searching","creating","needs-input","paused","error"};
    readonly string[] avatarLabels = {"Ожидание","Размышление","Работа","Поиск","Создание","Нужен ответ","Пауза","Ошибка"};
    static readonly string[] AllowedActivity={"ready","thinking","working","searching","creating","needs-input","paused","error"};
    int lastRequestedActivity;
    long activityNotBefore;
    static long UnixMilliseconds(){return (DateTime.UtcNow.Ticks-621355968000000000L)/10000;}
    static int ParseActivitySignal(string text,long now,long notBefore){
        if(String.IsNullOrEmpty(text)||text.Length>120)return 0;
        var parts=text.Trim().Split('|');long began,expires;
        if(parts.Length!=3||!long.TryParse(parts[1],out began)||!long.TryParse(parts[2],out expires))return 0;
        if(began<notBefore||began>now+2000||expires<=now||expires<began||expires-began>120000)return 0;
        int state=Array.IndexOf(AllowedActivity,parts[0]);return state<0?0:state;
    }
    public static void TestActivitySignals(){
        long n=1000000;
        if(ParseActivitySignal("thinking|999000|1010000",n,n-10000)!=1||
           ParseActivitySignal("searching|999000|1010000",n,n-10000)!=3||
           ParseActivitySignal("working|998000|999999",n,n-10000)!=0||
           ParseActivitySignal("unknown|999000|1010000",n,n-10000)!=0||
           ParseActivitySignal("creating|999000|1300000",n,n-10000)!=0||
           ParseActivitySignal("working|1003000|1010000",n,n-10000)!=0||
           ParseActivitySignal("thinking|999000|1010000",n,n)!=0)
           throw new InvalidOperationException("Activity parser self-test failed.");
    }
    void RefreshActivityHint(){
        if(preview||(!confirmed&&!audioConfirmed))return;
        int next=0;
        var path=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime-state","activity.txt");
        try{
            var info=new System.IO.FileInfo(path);
            string dir=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(System.IO.Path.DirectorySeparatorChar);
            if(System.IO.Path.GetFileName(dir).Equals("app",StringComparison.OrdinalIgnoreCase)){
                var legacy=new System.IO.FileInfo(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(dir),"runtime-state","activity.txt"));
                if(legacy.Exists&&(!info.Exists||legacy.LastWriteTimeUtc>info.LastWriteTimeUtc)){info=legacy;path=legacy.FullName;}
            }
            if(info.Exists&&info.Length<=120)next=ParseActivitySignal(System.IO.File.ReadAllText(path),UnixMilliseconds(),activityNotBefore);
        }catch{return;}
        if(next!=lastRequestedActivity){lastRequestedActivity=next;SetAvatarState(next);}
    }
    Bitmap avatarAtlas, transitionAtlas;
    int avatarState=-1, avatarFrameCount=1, avatarOffset, lastAvatarFrame=-1;
    int transitionFirst, transitionCount, transitionEnd, pendingAvatar=-1;
    readonly Stopwatch animationClock=Stopwatch.StartNew();
    readonly Stopwatch drawerClock=new Stopwatch(); DrawerRow[] drawerRows; int drawerBase=122, drawerHeight=284, drawerFrom, drawerTo; bool drawerOpen, drawerAnchorBottom; int drawerFixedEdge; Bitmap drawerSnapshot; WakeSettings.InlineSettings settingsPanel; bool settingsOpen,pendingSettings; EventWaitHandle settingsSignal;
    Rectangle AvatarSource(int frame){return new Rectangle((frame%12)*64,(frame/12)*64,64,64);}
    int CurrentAvatarFrame() {
        int tick=(preview||confirmed||audioConfirmed)?(int)(animationClock.Elapsed.TotalSeconds*30):0;
        return transitionAtlas!=null?Math.Min(transitionCount-1,transitionFirst+tick):(avatarOffset+tick)%avatarFrameCount;
    }
    void AdvanceAvatar() {
        if(transitionAtlas!=null&&animationClock.Elapsed.TotalSeconds*30>=transitionCount-transitionFirst){
            transitionAtlas.Dispose();transitionAtlas=null;avatarOffset=transitionEnd;animationClock.Restart();lastAvatarFrame=-1;
            int next=pendingAvatar;pendingAvatar=-1;
            if(next>=0&&next!=avatarState)SetAvatarState(next);
        }
    }
    void DrawAvatar(Graphics g) {
        if(avatarAtlas==null){DrawDefaultAvatar(g);return;}
        g.DrawImage(transitionAtlas??avatarAtlas,new Rectangle(0,0,64,64),AvatarSource(CurrentAvatarFrame()),GraphicsUnit.Pixel);
    }
    void DrawDefaultAvatar(Graphics g){
                float seconds=(preview||confirmed||audioConfirmed)?(float)lifetime.Elapsed.TotalSeconds:0;
        float lift=(float)Math.Sin(seconds*2.2f)*1.3f;
        float tilt=(float)Math.Sin(seconds*1.5f)*2.5f;
        float blink=(seconds%5.6f)>5.2f?(float)Math.Sin((seconds%5.6f-5.2f)/.4f*Math.PI):0;
        DotWakeArt.Draw(g,new RectangleF(7,8,48,48),blink,tilt,lift);
        int n=Math.Max(0,Math.Min(7,avatarState));if(n!=0){
          using(var b=new SolidBrush(Color.FromArgb(91,91,91)))g.FillEllipse(b,41,8,16,16);
          using(var p=new Pen(Color.White,1.5f)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;
            if(n==3){g.DrawEllipse(p,45,11,7,7);g.DrawLine(p,51,17,54,20);}
            else if(n==4){g.DrawRectangle(p,45,11,8,8);g.DrawLine(p,46,18,53,12);}
            else if(n==1){g.DrawEllipse(p,47,11,5,7);g.DrawLine(p,48,20,51,20);}
            else{g.DrawLine(p,45,14,53,14);g.DrawLine(p,45,17,53,17);g.DrawLine(p,45,20,51,20);}
          }
        }
    }
    static Bitmap DefaultGlyph(int type){
        var result=new Bitmap(24,24,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(result))using(var p=new Pen(type==1?Red:Color.White,2)){
            g.SmoothingMode=SmoothingMode.AntiAlias;p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
            if(type==2){
                using(var handset=new GraphicsPath())using(var ink=new SolidBrush(Color.White)){
                    handset.StartFigure();
                    handset.AddBezier(1.4f,12.9f,3.8f,8.7f,7.9f,6.2f,12f,6.2f);
                    handset.AddBezier(12f,6.2f,16.1f,6.2f,20.2f,8.7f,22.6f,12.9f);
                    handset.AddBezier(22.6f,12.9f,23.4f,14.1f,23.1f,15.5f,21.8f,16.2f);
                    handset.AddLine(21.8f,16.2f,19.3f,17.7f);
                    handset.AddBezier(19.3f,17.7f,18.6f,18.1f,17.8f,18f,17.2f,17.4f);
                    handset.AddLine(17.2f,17.4f,14.9f,15f);
                    handset.AddBezier(14.9f,15f,14.5f,14.5f,14.6f,13.9f,15f,13.4f);
                    handset.AddLine(15f,13.4f,16.1f,12.1f);
                    handset.AddBezier(16.1f,12.1f,14.8f,11.2f,13.4f,10.8f,12f,10.8f);
                    handset.AddBezier(12f,10.8f,10.6f,10.8f,9.2f,11.2f,7.9f,12.1f);
                    handset.AddLine(7.9f,12.1f,9f,13.4f);
                    handset.AddBezier(9f,13.4f,9.4f,13.9f,9.5f,14.5f,9.1f,15f);
                    handset.AddLine(9.1f,15f,6.8f,17.4f);
                    handset.AddBezier(6.8f,17.4f,6.2f,18f,5.4f,18.1f,4.7f,17.7f);
                    handset.AddLine(4.7f,17.7f,2.2f,16.2f);
                    handset.AddBezier(2.2f,16.2f,.9f,15.5f,.6f,14.1f,1.4f,12.9f);
                    handset.CloseFigure();g.FillPath(ink,handset);
                }
            }
            else{using(var shape=Round(new Rectangle(9,3,6,13),3))g.DrawPath(p,shape);g.DrawArc(p,5,6,14,13,0,180);g.DrawLine(p,12,19,12,22);if(type==1)g.DrawLine(p,4,3,20,21);}
        }return result;
    }
    Bitmap SnapshotAvatar() {
        var result=new Bitmap(64,64,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(result)){g.Clear(Surface);DrawAvatar(g);}
        return result;
    }
    void SetAvatarState(int state){SetAvatarState(state,true);}
    void SetAvatarState(int state,bool animate) {
        if(animate&&transitionAtlas!=null){pendingAvatar=state;return;}
        if(!animate&&transitionAtlas!=null){transitionAtlas.Dispose();transitionAtlas=null;pendingAvatar=-1;}
        if(avatarState==state)return;
        // Start from a genuine neutral state so both native exit and native entry play.
        if(animate&&avatarState>0&&state>0){
            SetAvatarState(0,true);
            if(transitionAtlas!=null){pendingAvatar=state;return;}
        }
        var path=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"avatar-v14-loops",avatarStates[state]+"-atlas.png");
        var meta=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"avatar-v14-loops",avatarStates[state]+"-frames.txt");
        int count;
        if(!System.IO.File.Exists(path)||!System.IO.File.Exists(meta)||!int.TryParse(System.IO.File.ReadAllText(meta),out count)||count<1){avatarState=state;avatarFrameCount=1;avatarOffset=0;animationClock.Restart();if(preview)title.Text=DisplayName+" · "+avatarLabels[state];Invalidate(new Rectangle(0,0,64,64));return;}
        Bitmap next;using(var image=Image.FromFile(path))next=new Bitmap(image);
        if(animate&&avatarState>=0&&avatarAtlas!=null){
            int oldFrame=CurrentAvatarFrame();
            var stem=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"avatar-v14-transitions",avatarStates[avatarState]+"_to_"+avatarStates[state]);
            if(System.IO.File.Exists(stem+"-map.txt")&&System.IO.File.Exists(stem+"-atlas.png")){
                var data=System.IO.File.ReadAllLines(stem+"-map.txt");
                int n=int.Parse(data[0]), finish=int.Parse(data[1]);
                var map=data[2].Split(',');int begin=int.Parse(map[oldFrame]);
                if(n>0&&begin>=0&&begin<n&&finish>=0&&finish<count){
                    using(var image=Image.FromFile(stem+"-atlas.png"))transitionAtlas=new Bitmap(image);
                    transitionFirst=begin;transitionCount=n;transitionEnd=finish;
                }
            }
        }
        if(avatarAtlas!=null)avatarAtlas.Dispose();
        avatarAtlas=next;avatarState=state;avatarFrameCount=count;avatarOffset=0;lastAvatarFrame=-1;animationClock.Restart();
        if(preview)title.Text=DisplayName+" · "+avatarLabels[state];
        Invalidate(new Rectangle(0,0,64,64));
    }
    Stopwatch elapsed; TimeSpan elapsedOffset=TimeSpan.Zero; bool originalTimerSynced;
    bool busy, polling, queuedReconnect, confirmed, audioConfirmed, muted, hangupPending; bool? queuedControl; DateTime hangupSince; bool? pendingAction, expectedMute; DateTime expectedSince; Process worker; bool workerReady, controlsNeedRecovery; int initialHiddenAttempts; DateTime nextInitialHidden; int workerHwnd, workerPid; DateTime pendingUntil;
    int missing; string lastStateDiagnostic; bool nativeReady; int nativeHwnd,nativePid;
    Point dragStart;
    Point windowStart;
    bool dragging;
    static readonly string[] MicNames = {"Отключить микрофон","Включить микрофон","Выключить микрофон","Включить звук микрофона","Mute microphone","Unmute microphone","Mute mic","Unmute mic","Turn off microphone","Turn on microphone","Turn microphone off","Turn microphone on","マイクをミュート","マイクのミュートを解除"};
    static bool NamedMuted(string name){return name=="Включить микрофон"||name=="Включить звук микрофона"||name=="Unmute microphone"||name=="Unmute mic"||name=="Turn on microphone"||name=="Turn microphone on"||name=="マイクのミュートを解除";}
    static readonly string[] EndNames = {"Завершить звонок","Закончить звонок","End call","Hang up","Leave call","通話を終了"};
    static readonly string[] StartNames = {"Начать звонок","Позвонить","Start call","Call Dot","通話を開始"};
    sealed class State {
        public UIA.AutomationElement Mic, End, Start;
        public bool Active, ActiveMarker, Muted, Available, MicReady, EndReady, StartReady, NativeReady; public int Candidates; public int Hwnd, Pid; public int? OfficialElapsed; public string DotName;
    }
    public CallPanel(bool isPreview, bool initiatedCall=false, long startedMs=0) {
        preview = isPreview;initiated=initiatedCall;if(!preview)settingsSignal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\DotWake.OpenSettings");activityNotBefore=startedMs>0?startedMs-1000:UnixMilliseconds()-3000;
        if(initiated&&startedMs>0){
            long now=(DateTime.UtcNow.Ticks-621355968000000000L)/10000;
            long offset=now-startedMs;
            if(offset>=0&&offset<86400000){elapsedOffset=TimeSpan.FromMilliseconds(offset);elapsed=Stopwatch.StartNew();}
        }
        using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("DotWake.Reference")) { if(stream!=null)using(var image=Image.FromStream(stream))reference=new Bitmap(image); }
        using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("DotWake.MutedReference")) { if(stream!=null)using(var image=Image.FromStream(stream))mutedReference=new Bitmap(image); }
        micNormalGlyph=reference==null?DefaultGlyph(0):Glyph(reference,new Rectangle(79,81,24,24),Neutral,Color.White);
        phoneGlyph=DefaultGlyph(2);
        micMutedGlyph=mutedReference==null?DefaultGlyph(1):Glyph(mutedReference,new Rectangle(88,79,24,24),Color.White,Red);
        Text = preview ? "DotWake — предпросмотр" : "DotWake — звонок";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Surface;
        ForeColor = TextColor;
        DoubleBuffered = true;
        AutoScaleDimensions = new SizeF(96,96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(332,122);
        KeyPreview = true;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        Location=new Point(area.Right-Width-8,area.Bottom-Height-8);
        title = new Label { Text=DisplayName, ForeColor=TextColor, Font=new Font("Segoe UI",10.5f,FontStyle.Bold), AutoSize=false, Location=new Point(64,13), Size=new Size(238,23) };
        clock = new Label { Text=preview?"00:35":"Подключение…", ForeColor=Secondary, Font=new Font("Segoe UI",10f), AutoSize=false, Location=new Point(64,32), Size=new Size(238,21) };
        tips=new PanelTip(this);mic = MakeButton(new Rectangle(13,68,147,40),Neutral,"Отключить микрофон",false);
        end = MakeButton(new Rectangle(169,68,150,40),Red,"Завершить звонок",true);
        openFallback=MakeButton(new Rectangle(13,68,147,40),Neutral,"Открыть ChatGPT",false);((PillButton)openFallback).GlyphImage=null;openFallback.Text="Открыть ChatGPT";openFallback.Font=new Font("Segoe UI",9.5f);
        backgroundFallback=MakeButton(new Rectangle(169,68,150,40),Neutral,"Открыть и свернуть",false);((PillButton)backgroundFallback).GlyphImage=null;backgroundFallback.Text="Открыть и свернуть";backgroundFallback.Font=new Font("Segoe UI",9.5f);
        Controls.Add(title); Controls.Add(clock); Controls.Add(mic); Controls.Add(end); Controls.Add(openFallback);Controls.Add(backgroundFallback);openFallback.Hide();backgroundFallback.Hide();
        openFallback.Click+=delegate{if(preview)return;try{Process.Start(new ProcessStartInfo{FileName="explorer.exe",Arguments=@"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App",UseShellExecute=true});}catch{}RefreshState();};
        backgroundFallback.Click+=delegate{if(!preview)ReconnectBackground();};
        mic.Enabled=preview; end.Enabled=preview;
        mic.Click += delegate { if(preview){SetMuted(!muted);} else Request(false); };
        end.Click += delegate { if(preview)Close(); else Request(true); };
        MouseDown+=BeginDrag; MouseMove+=MoveDrag; MouseUp+=EndDrag;
        title.MouseDown+=BeginDrag; title.MouseMove+=MoveDrag; title.MouseUp+=EndDrag;
        clock.MouseDown+=BeginDrag; clock.MouseMove+=MoveDrag; clock.MouseUp+=EndDrag;
        KeyDown+=delegate(object s,KeyEventArgs e) { if(e.KeyCode==Keys.Escape){if(drawerOpen)ToggleDrawer();else Close();} };
        var menu=new ContextMenuStrip { Renderer=new PanelMenuRenderer(),Font=new Font("Segoe UI",10f),BackColor=Surface,ForeColor=TextColor,ShowImageMargin=false,ShowCheckMargin=false,Padding=new Padding(5),DropShadowEnabled=true };
        menu.Items.Add("Открыть приложение",null,delegate{try{Process.Start(new ProcessStartInfo{FileName="explorer.exe",Arguments=@"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App",UseShellExecute=true});}catch{}});
        var pin=new ToolStripMenuItem(TopMost?"Поверх окон   ✓":"Поверх окон");pin.Click+=delegate{TopMost=!TopMost;pin.Text=TopMost?"Поверх окон   ✓":"Поверх окон";};menu.Items.Add(pin);
        menu.Items.Add("Вернуть в правый нижний угол",null,delegate{var bounds=Screen.FromControl(this).WorkingArea;Location=new Point(bounds.Right-Width-8,bounds.Bottom-Height-8);});
        menu.Items.Add("Настройки",null,delegate{EditWakeSettings();});menu.Items.Add(new ToolStripSeparator());
        menu.SizeChanged+=delegate{if(menu.Width>0&&menu.Height>0){using(var outline=Round(new Rectangle(0,0,menu.Width,menu.Height),11)){if(menu.Region!=null)menu.Region.Dispose();menu.Region=new Region(outline);}}};
        menu.Items.Add("Закрыть панель (звонок продолжится)",null,delegate{Close();});
        foreach(ToolStripItem item in menu.Items){if(item is ToolStripMenuItem){item.AutoSize=false;item.Size=new Size(245,33);item.Padding=new Padding(10,0,10,0);}}
        if(preview)ContextMenuStrip=menu; else menu.Dispose();
        CreateDrawer();controlsRevealed=preview;if(!preview){mic.Hide();end.Hide();openFallback.Hide();backgroundFallback.Hide();int bottom=Bottom;ClientSize=new Size(ClientSize.Width,64);Location=new Point(Left,bottom-Height);}
        SetAvatarState(0);
        if(preview){
            var animations=new ToolStripMenuItem("Оригинальные анимации");
            for(int i=0;i<avatarStates.Length;i++){
                int index=i;
                animations.DropDownItems.Add(avatarLabels[i],null,delegate{SetAvatarState(index);});
            }
            menu.Items.Add(animations); menu.Items.Add("Пример загрузки",null,delegate{var button=(PillButton)mic;button.SetLoading(true);var demo=new System.Windows.Forms.Timer{Interval=1400};demo.Tick+=delegate{demo.Stop();demo.Dispose();if(!IsDisposed)button.SetLoading(false);};demo.Start();});
        }
        Resize+=delegate { using(var p=Round(new Rectangle(0,0,Width,Height),21)) { if(Region!=null)Region.Dispose(); Region=new Region(p); } };
        using(var p=Round(new Rectangle(0,0,Width,Height),21)) Region=new Region(p);
        timer.Interval=1000;
        timer.Tick+=delegate {
            if(preview)return;
            if(settingsSignal!=null&&settingsSignal.WaitOne(0))pendingSettings=true;if(pendingSettings&&controlsRevealed){pendingSettings=false;ShowInlineSettings();}
            if((confirmed||audioConfirmed) && elapsed!=null && !hangupPending && clock.Text!="Завершение не подтверждено") clock.Text=Format(elapsedOffset+elapsed.Elapsed);RefreshActivityHint();
            RefreshState();
        };
        avatarTimer.Interval=15; avatarTimer.Tick+=delegate { AdvanceDrawer(); ((PillButton)mic).AnimateLoading();((PillButton)end).AnimateLoading();((PillButton)backgroundFallback).AnimateLoading(); if(preview||confirmed||audioConfirmed){AdvanceAvatar();int next=avatarAtlas==null?(int)(lifetime.Elapsed.TotalSeconds*30):CurrentAvatarFrame();if(next!=lastAvatarFrame){lastAvatarFrame=next;Invalidate(new Rectangle(0,0,64,64));}} }; Shown+=delegate { avatarTimer.Start();if(!preview){RefreshState();timer.Start();} };
        FormClosed+=delegate { try{System.IO.File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"panel-lifecycle.txt"),DateTime.Now.ToString("s")+" closed"+Environment.NewLine);}catch{} timer.Stop();timer.Dispose();StopWorker();if(settingsSignal!=null)settingsSignal.Dispose();avatarTimer.Stop();avatarTimer.Dispose();if(drawerSnapshot!=null)drawerSnapshot.Dispose();if(avatarAtlas!=null)avatarAtlas.Dispose();if(transitionAtlas!=null)transitionAtlas.Dispose();if(reference!=null)reference.Dispose();if(mutedReference!=null)mutedReference.Dispose();if(micNormalGlyph!=null)micNormalGlyph.Dispose();if(micMutedGlyph!=null)micMutedGlyph.Dispose();if(phoneGlyph!=null)phoneGlyph.Dispose();tips.Dispose(); };
    }
    void RenderChildren(Bitmap bitmap) {
        using(var g=Graphics.FromImage(bitmap))for(int i=Controls.Count-1;i>=0;i--) { Control control=Controls[i];if((control==openFallback||control==backgroundFallback)&&!fallbackShown)continue;if((control==mic||control==end)&&fallbackShown)continue;if(control is WakeSettings.InlineSettings&&(!settingsOpen||control.Bottom>ClientSize.Height))continue;if(control is DrawerRow){if(control.Bottom<=ClientSize.Height){var saved=g.Save();g.TranslateTransform(control.Left,control.Top);((DrawerRow)control).PaintRow(g);g.Restore(saved);}continue;}var tooltip=control as TipBubble;if(tooltip!=null && !tooltip.Displayed)continue;
            var handle=control.Handle;
            using(var part=new Bitmap(control.Width,control.Height)) {
                control.DrawToBitmap(part,new Rectangle(0,0,part.Width,part.Height));
                g.DrawImageUnscaled(part,control.Left,control.Top);
            }
        }
    }
    public void TestInline(){
        Opacity=0;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();Application.DoEvents();
        ToggleDrawer(true);WaitAnimation();ShowInlineSettings();WaitAnimation();
        if(!settingsOpen||settingsPanel==null||!settingsPanel.Visible||Height<settingsPanel.Bottom)throw new InvalidOperationException("Inline settings did not expand.");
        settingsPanel.SetVoiceForTest(false);WaitAnimation();if(ClientSize.Height!=settingsPanel.Bottom+8)throw new InvalidOperationException("Voice options did not collapse panel");settingsPanel.SetVoiceForTest(true);WaitAnimation();if(ClientSize.Height!=settingsPanel.Bottom+8)throw new InvalidOperationException("Voice options did not expand panel");
        ReturnToMenu();WaitAnimation();if(settingsOpen||settingsPanel.Visible||!drawerOpen||ClientSize.Height!=drawerHeight)throw new InvalidOperationException("Inline settings did not return to menu.");
        ToggleDrawer(false);WaitAnimation();if(drawerOpen||ClientSize.Height!=drawerBase)throw new InvalidOperationException("Drawer did not collapse.");
    }
    void WaitAnimation(){var deadline=Stopwatch.StartNew();while(deadline.ElapsedMilliseconds<275){Application.DoEvents();Thread.Sleep(10);}}
    public void RenderPreviews() {
        Opacity=0;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();Application.DoEvents();
        CreateControl();
        foreach(Control control in Controls)control.CreateControl();
        using(var bitmap=new Bitmap(Width,Height)) {
            DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
            RenderChildren(bitmap); bitmap.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-active.png"));
        }
        for(int state=0;state<avatarStates.Length;state++){
            SetAvatarState(state,false);
            using(var bitmap=new Bitmap(Width,Height)){
                DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));RenderChildren(bitmap);
                bitmap.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-avatar-"+avatarStates[state]+".png"));
            }
        }
        SetAvatarState(0,false);using(var frame=CaptureDrawerSnapshot()){frame.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-drawer-animation-snapshot.png"));}SetDrawerHeight(drawerHeight,false);using(var d=new Bitmap(Width,Height)){DrawToBitmap(d,new Rectangle(0,0,Width,Height));RenderChildren(d);d.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-drawer.png"));}SetDrawerHeight(drawerBase,false);ShowInlineSettings(false);using(var settingsShot=new Bitmap(Width,Height)){DrawToBitmap(settingsShot,new Rectangle(0,0,Width,Height));RenderChildren(settingsShot);settingsShot.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-settings-inline.png"));}for(int page=1;page<3;page++){settingsPanel.SelectPageForTest(page);WaitAnimation();using(var shot=new Bitmap(Width,Height)){DrawToBitmap(shot,new Rectangle(0,0,Width,Height));RenderChildren(shot);shot.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-settings-inline-"+page+".png"));}}settingsOpen=false;drawerOpen=false;SetDrawerHeight(drawerBase,false);((PillButton)mic).SetLoading(true);Thread.Sleep(220);using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));RenderChildren(bitmap);bitmap.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-loading.png"));}((PillButton)mic).SetLoading(false);
        SetDrawerHeight(64,false);clock.Text="Подключение…";using(var compact=new Bitmap(Width,Height)){DrawToBitmap(compact,new Rectangle(0,0,Width,Height));compact.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-connecting.png"));}SetDrawerHeight(drawerBase,false);SetFallback(true);using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));RenderChildren(bitmap);bitmap.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-fallback.png"));}((PillButton)backgroundFallback).SetLoading(true);Thread.Sleep(220);using(var load=new Bitmap(Width,Height)){DrawToBitmap(load,new Rectangle(0,0,Width,Height));RenderChildren(load);load.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-fallback-loading.png"));}((PillButton)backgroundFallback).SetLoading(false);SetFallback(false);
        if(avatarAtlas==null)return;
        // Confirm that every request uses native neutral exit/entry, including all 42 activity pairs.
        int tested=0;
        for(int from=0;from<avatarStates.Length;from++)for(int to=0;to<avatarStates.Length;to++)if(from!=to){
            SetAvatarState(from,false);SetAvatarState(to,true);
            if(transitionAtlas==null||transitionCount!=36)throw new InvalidOperationException("Missing native clip");
            if(from>0&&to>0){
                if(avatarState!=0||pendingAvatar!=to)throw new InvalidOperationException("Activity switch skipped neutral exit");
            }else if(avatarState!=to)throw new InvalidOperationException("Invalid single-step transition");
            tested++;
        }
        if(tested!=56)throw new InvalidOperationException("Incomplete transition test");
        SetAvatarState(3,false);SetAvatarState(4);
        if(avatarState!=0||pendingAvatar!=4)throw new InvalidOperationException("Search->creation did not exit first");
        using(var b=SnapshotAvatar())b.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-native-transition-start.png"));
        Thread.Sleep(1250);AdvanceAvatar();
        if(avatarState!=4||transitionAtlas==null)throw new InvalidOperationException("Creation entry did not start");
        Thread.Sleep(350);
        using(var b=SnapshotAvatar())b.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-native-transition-middle.png"));
        SetAvatarState(1); // latest request must be preserved if clicked mid-entry.
        Thread.Sleep(1000);AdvanceAvatar();
        if(avatarState!=0||transitionAtlas==null||pendingAvatar!=1)throw new InvalidOperationException("Queued thinking exit failed");
        Thread.Sleep(1250);AdvanceAvatar();
        if(avatarState!=1||transitionAtlas==null)throw new InvalidOperationException("Queued thinking entry failed");
        Thread.Sleep(1250);AdvanceAvatar();
        if(transitionAtlas!=null||avatarState!=1)throw new InvalidOperationException("Entry did not finish");
        using(var b=SnapshotAvatar())b.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-native-transition-finish.png"));
        SetAvatarState(0,false);
        SetMuted(true);
        using(var bitmap=new Bitmap(Width,Height)) {
            DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
            RenderChildren(bitmap); bitmap.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-muted.png"));
        }
        SetMuted(false);tips.Preview(end);
        using(var bitmap=new Bitmap(Width,Height)) {
            DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
            RenderChildren(bitmap);bitmap.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-tooltip-end.png"));
        }
        tips.Preview(mic);
        using(var bitmap=new Bitmap(Width,Height)) {
            DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
            RenderChildren(bitmap);bitmap.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-tooltip-mic.png"));
        }
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    static GraphicsPath Round(Rectangle r,int radius) {
        var p=new GraphicsPath();
        int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
        if(d<2){p.AddRectangle(r);return p;}
        p.AddArc(r.Left,r.Top,d,d,180,90);
        p.AddArc(r.Right-d,r.Top,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
        p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
        p.CloseFigure(); return p;
    }
    // Convert the reference glyph to a tiny UI texture with transparent padding.
    static Bitmap Glyph(Bitmap src,Rectangle box,Color bg,Color fg) {
        var image=new Bitmap(box.Width,box.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        double dr=fg.R-bg.R,dg=fg.G-bg.G,db=fg.B-bg.B,denom=dr*dr+dg*dg+db*db;
        for(int y=0;y<box.Height;y++)for(int x=0;x<box.Width;x++){
            Color c=src.GetPixel(box.X+x,box.Y+y);
            double alpha=((c.R-bg.R)*dr+(c.G-bg.G)*dg+(c.B-bg.B)*db)/denom;
            int a=(int)Math.Round(Math.Max(0,Math.Min(1,alpha))*255);
            image.SetPixel(x,y,Color.FromArgb(a,fg));
        }
        return image;
    }
    sealed class TipBubble : Control { public bool Displayed;
        public TipBubble(){
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
            Font=new Font("Segoe UI",10f);
            ForeColor=TextColor;BackColor=Surface;
            TabStop=false;Visible=false;
            Size=new Size(150,32);
        }
        protected override void OnResize(EventArgs e){
            base.OnResize(e);
            if(Width>0 && Height>0)using(var p=Round(new Rectangle(0,0,Width,Height),(Height-1)/2)){if(Region!=null)Region.Dispose();Region=new Region(p);}
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Surface);
            using(var p=Round(new Rectangle(0,0,Width-1,Height-1),(Height-1)/2))
            using(var brush=new SolidBrush(Color.FromArgb(47,44,44)))
            using(var border=new Pen(Color.FromArgb(61,57,57))){g.FillPath(brush,p);g.DrawPath(border,p);}
            TextRenderer.DrawText(g,Text,Font,ClientRectangle,ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
        }
    }
    sealed class PanelTip : IDisposable {
        readonly Form owner;
        readonly TipBubble bubble=new TipBubble();
        readonly System.Windows.Forms.Timer delay=new System.Windows.Forms.Timer();
        readonly System.Collections.Generic.Dictionary<Control,string> texts=new System.Collections.Generic.Dictionary<Control,string>();
        Control target;
        public PanelTip(Form form){
            owner=form;owner.Controls.Add(bubble);delay.Interval=380;
            delay.Tick+=delegate{delay.Stop();if(target!=null && target.Enabled)Display();};
        }
        public void SetToolTip(Control control,string text) {
            if(!texts.ContainsKey(control)){
                control.MouseEnter+=delegate{target=control;delay.Stop();delay.Start();};
                control.MouseLeave+=delegate{if(target==control)Dismiss();};
                control.MouseDown+=delegate{Dismiss();};
                control.EnabledChanged+=delegate{if(target==control && !control.Enabled)Dismiss();};
            }
            texts[control]=text.StartsWith("Команда принята")?"Состояние обновляется":text;
            if(target==control && bubble.Visible)Display();
        }
        void Display(){
            string text;if(target==null||!texts.TryGetValue(target,out text))return;
            bubble.Text=text;
            int width=Math.Max(target.Width,TextRenderer.MeasureText(text,bubble.Font).Width+24);
            width=Math.Min(width,owner.ClientSize.Width-4);
            int x=Math.Max(2,Math.Min(owner.ClientSize.Width-width-2,target.Left+(target.Width-width)/2));
            bubble.Bounds=new Rectangle(x,target.Top-35,width,32);
            bubble.BringToFront();bubble.Displayed=true;bubble.Visible=true;bubble.Invalidate();
        }
        public void Dismiss(){delay.Stop();target=null;bubble.Displayed=false;bubble.Hide();} public void Preview(Control control){target=control;Display();}
        public void Dispose(){delay.Stop();delay.Dispose();bubble.Dispose();}
    }
    void CreateDrawer(){
        drawerBase=ClientSize.Height;drawerHeight=drawerBase+198;
        var open=new DrawerRow("Открыть приложение","open","");
        var pin=new DrawerRow("Поверх окон","pin",TopMost?"✓":"○");
        var reset=new DrawerRow("Вернуть панель в угол","corner","");
        var close=new DrawerRow("Закрыть панель","close","");
        close.AccessibleDescription="Звонок продолжится";
        var settingsRow=new DrawerRow("Настройки","settings",""); settingsRow.Click+=delegate{EditWakeSettings();}; drawerRows=new[]{open,pin,reset,settingsRow,close};
        for(int i=0;i<drawerRows.Length;i++){var row=drawerRows[i];row.Bounds=new Rectangle(13,drawerBase+8+i*36,ClientSize.Width-26,34);row.Visible=false;Controls.Add(row);row.BringToFront();row.MouseUp+=DrawerMouseUp;}
        open.Click+=delegate{ToggleDrawer(false);try{Process.Start(new ProcessStartInfo{FileName="explorer.exe",Arguments=@"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App",UseShellExecute=true});}catch{}};
        pin.Click+=delegate{TopMost=!TopMost;pin.Trailing=TopMost?"✓":"○";pin.Invalidate();};
        reset.Click+=delegate{ToggleDrawer(false);var area=Screen.FromControl(this).WorkingArea;drawerAnchorBottom=true;drawerFixedEdge=area.Bottom-8;Location=new Point(area.Right-Width-8,drawerFixedEdge-Height);};
        close.Click+=delegate{Close();};
        if(!preview){MouseUp+=DrawerMouseUp;title.MouseUp+=DrawerMouseUp;clock.MouseUp+=DrawerMouseUp;mic.MouseUp+=DrawerMouseUp;end.MouseUp+=DrawerMouseUp;openFallback.MouseUp+=DrawerMouseUp;backgroundFallback.MouseUp+=DrawerMouseUp;}
    }
    void DrawerMouseUp(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Right)ToggleDrawer();}
    void ToggleDrawer(){ToggleDrawer(!drawerOpen);}
    void ToggleDrawer(bool open){
        if(drawerRows==null||!controlsRevealed||drawerOpen==open)return;
        bool closingSettings=settingsOpen&&!open;
        settingsOpen=false;drawerOpen=open;
        AnimateDrawerTo(open?drawerHeight:drawerBase,closingSettings);
    }
    void ShowInlineSettings(bool animate=true){
        if(!controlsRevealed){pendingSettings=true;return;}
        if(settingsOpen)return;
        if(settingsPanel!=null){Controls.Remove(settingsPanel);settingsPanel.Dispose();}
        settingsPanel=new WakeSettings.InlineSettings(WakeSettings.Read());
        settingsPanel.Bounds=new Rectangle(13,drawerBase+8,ClientSize.Width-26,settingsPanel.Height);Controls.Add(settingsPanel);settingsPanel.BringToFront();settingsPanel.Hide();
        settingsPanel.SizeChanged+=delegate{if(settingsOpen)AnimateDrawerTo(settingsPanel.Bottom+8,true);};
        settingsPanel.Back+=delegate{ReturnToMenu();};
        settingsPanel.Saved+=delegate{settings=WakeSettings.Read();title.Text=DisplayName;ReturnToMenu();};
        settingsOpen=true;drawerOpen=true;
        if(animate)AnimateDrawerTo(settingsPanel.Bottom+8,true);
        else SetDrawerHeight(settingsPanel.Bottom+8,false);
    }
    void ReturnToMenu(){
        if(!settingsOpen)return;
        settingsOpen=false;drawerOpen=true;AnimateDrawerTo(drawerHeight,false);
    }
    void AnimateDrawerTo(int height,bool captureSettings){
        var area=Screen.FromControl(this).WorkingArea;
        drawerFrom=ClientSize.Height;drawerTo=height;
        if(drawerFrom<=drawerBase || height>drawerFrom)
            drawerAnchorBottom=ChooseDrawerAnchor(area,Top,Bottom,height,drawerFrom>drawerBase&&drawerAnchorBottom);
        drawerFixedEdge=drawerAnchorBottom?Bottom:Top;
        if(drawerSnapshot!=null){drawerSnapshot.Dispose();drawerSnapshot=null;drawerClock.Reset();title.Show();clock.Show();SetFallback(fallbackShown);}
        drawerSnapshot=CaptureDrawerSnapshot(captureSettings||settingsOpen);
        tips.Dismiss();title.Hide();clock.Hide();mic.Hide();end.Hide();openFallback.Hide();backgroundFallback.Hide();
        foreach(var row in drawerRows)row.Hide();
        if(settingsPanel!=null)settingsPanel.Hide();
        drawerClock.Restart();
    }
    void AdvanceDrawer(){
        if(!drawerClock.IsRunning)return;double t=Math.Min(1,drawerClock.Elapsed.TotalMilliseconds/210.0);double ease=1-Math.Pow(1-t,3);
        SetDrawerHeight((int)Math.Round(drawerFrom+(drawerTo-drawerFrom)*ease),true);
        if(t>=1){drawerClock.Reset();if(drawerSnapshot!=null){var old=drawerSnapshot;drawerSnapshot=null;old.Dispose();title.Show();clock.Show();SetFallback(fallbackShown);SetDrawerHeight(drawerTo,true);}}
    }
    static bool ChooseDrawerAnchor(Rectangle area,int top,int bottom,int height,bool preferBottom){
        bool down=top+height<=area.Bottom-8,up=bottom-height>=area.Top+8;
        if(down&&up)return preferBottom;
        if(down)return false;if(up)return true;
        return bottom-area.Top>area.Bottom-top;
    }
    static int ClampDrawerTop(Rectangle area,int desired,int height){
        int min=area.Top+8,max=Math.Max(min,area.Bottom-8-height);
        return Math.Max(min,Math.Min(max,desired));
    }
    public void TestLayoutMotion(){
        var a=new Rectangle(0,0,1920,1040);
        if(ChooseDrawerAnchor(a,8,130,416,true))throw new InvalidOperationException("Top panel expands upwards");
        if(!ChooseDrawerAnchor(a,910,1032,416,false))throw new InvalidOperationException("Bottom panel expands downwards");
        foreach(var rect in new[]{a,new Rectangle(-1920,-1080,1920,1040),new Rectangle(0,0,1280,720)})
        foreach(var top in new[]{rect.Top+8,rect.Top+rect.Height/2,rect.Bottom-130})
        foreach(var h in new[]{122,284,416}){
            bool anchor=ChooseDrawerAnchor(rect,top,top+122,h,true);
            int y=ClampDrawerTop(rect,anchor?top+122-h:top,h);
            if(y<rect.Top+8||y+h>rect.Bottom-8)throw new InvalidOperationException("Drawer crosses work area");
        }
        using(var first=SnapshotAvatar()){
            Thread.Sleep(160);
            using(var second=SnapshotAvatar()){
                int diff=0;for(int y=0;y<64;y++)for(int x=0;x<64;x++)if(first.GetPixel(x,y)!=second.GetPixel(x,y))diff++;
                if(diff<20)throw new InvalidOperationException("Avatar is static");
            }
        }
    }
    void SetDrawerHeight(int height,bool anchor){
        if(anchor){
            var area=Screen.FromControl(this).WorkingArea;
            int y=ClampDrawerTop(area,drawerAnchorBottom?drawerFixedEdge-height:drawerFixedEdge,height);
            if(ClientSize.Height!=height||Top!=y)SetBounds(Left,y,Width,height);
        }else if(ClientSize.Height!=height)ClientSize=new Size(ClientSize.Width,height);
        if(drawerRows!=null)foreach(var row in drawerRows){bool visible=drawerSnapshot==null&&!settingsOpen&&row.Bottom<=height-3;if(row.Visible!=visible)row.Visible=visible;}
        if(settingsPanel!=null){bool visible=drawerSnapshot==null&&settingsOpen&&settingsPanel.Bottom<=height-3;if(settingsPanel.Visible!=visible)settingsPanel.Visible=visible;}
        Invalidate();
    }
    Bitmap CaptureDrawerSnapshot(bool? useSettings=null){
        bool editor=useSettings??settingsOpen;
        int height=Math.Max(drawerHeight,Math.Max(ClientSize.Height,drawerTo));if(editor&&settingsPanel!=null)height=Math.Max(height,settingsPanel.Bottom+8);
        var bitmap=new Bitmap(ClientSize.Width,height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(bitmap)){
            g.Clear(Surface);g.SmoothingMode=SmoothingMode.AntiAlias;DrawAvatar(g);
            foreach(Control c in (fallbackShown?new Control[]{title,clock,openFallback,backgroundFallback}:new Control[]{title,clock,mic,end})){using(var part=new Bitmap(c.Width,c.Height)){c.DrawToBitmap(part,new Rectangle(0,0,c.Width,c.Height));g.DrawImageUnscaled(part,c.Left,c.Top);}}
            using(var separator=new Pen(Color.FromArgb(69,64,64)))g.DrawLine(separator,14,drawerBase,Width-15,drawerBase);
            if(editor&&settingsPanel!=null){settingsPanel.Show();settingsPanel.CreateControl();foreach(Control child in settingsPanel.Controls)child.CreateControl();using(var part=new Bitmap(settingsPanel.Width,settingsPanel.Height)){settingsPanel.DrawToBitmap(part,new Rectangle(0,0,part.Width,part.Height));g.DrawImageUnscaled(part,settingsPanel.Left,settingsPanel.Top);}}
            else foreach(var row in drawerRows){var saved=g.Save();g.TranslateTransform(row.Left,row.Top);row.PaintRow(g);g.Restore(saved);}
        }
        return bitmap;
    }
    sealed class DrawerRow : Button {
        public string Trailing;readonly string iconKind;bool over,pressed;
        public DrawerRow(string text,string icon,string trailing){iconKind=icon;Text=text;AccessibleName=text;Trailing=trailing;Font=new Font("Segoe UI",10f);ForeColor=TextColor;BackColor=Surface;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;Cursor=Cursors.Default;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
        protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){over=pressed=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){pressed=e.Button==MouseButtons.Left;Invalidate();base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
        void PaintIcon(Graphics g){
            var saved=g.Save();g.TranslateTransform(12,(Height-18)/2f);g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(Secondary,1.5f)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
                switch(iconKind){
                    case "open": g.DrawLines(p,new[]{new PointF(9,3),new PointF(3,3),new PointF(3,15),new PointF(15,15),new PointF(15,9)});g.DrawLine(p,9,9,15,3);g.DrawLines(p,new[]{new PointF(11,3),new PointF(15,3),new PointF(15,7)});break;
                    case "pin": g.DrawLines(p,new[]{new PointF(6,2.5f),new PointF(12,2.5f),new PointF(11,7),new PointF(14,10),new PointF(4,10),new PointF(7,7),new PointF(6,2.5f)});g.DrawLine(p,9,10,9,16);break;
                    case "corner":g.DrawRectangle(p,2.5f,3.5f,13,11);g.DrawLine(p,8,8,13,12);g.DrawLines(p,new[]{new PointF(9,12),new PointF(13,12),new PointF(13,8)});break;
                    case "settings":g.DrawEllipse(p,5,5,8,8);g.DrawEllipse(p,2.5f,2.5f,13,13);for(int j=0;j<8;j++){double a=j*Math.PI/4;g.DrawLine(p,9+6.5f*(float)Math.Cos(a),9+6.5f*(float)Math.Sin(a),9+8f*(float)Math.Cos(a),9+8f*(float)Math.Sin(a));}break; case "close":g.DrawLine(p,4.5f,4.5f,13.5f,13.5f);g.DrawLine(p,13.5f,4.5f,4.5f,13.5f);break;
                }
            }g.Restore(saved);
        }
        protected override void OnPaint(PaintEventArgs e){PaintRow(e.Graphics);} public void PaintRow(Graphics g){using(var background=new SolidBrush(Surface))g.FillRectangle(background,0,0,Width,Height);g.SmoothingMode=SmoothingMode.AntiAlias;using(var path=Round(new Rectangle(0,0,Width-1,Height-1),8))using(var brush=new SolidBrush(pressed?Color.FromArgb(76,71,71):over?Color.FromArgb(63,59,59):Color.FromArgb(53,49,49)))g.FillPath(brush,path);PaintIcon(g);g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;using(var fmt=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})using(var ink=new SolidBrush(TextColor))g.DrawString(Text,Font,ink,new RectangleF(35,0,Width-71,Height),fmt);using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})using(var ink=new SolidBrush(Secondary))g.DrawString(Trailing,Font,ink,new RectangleF(Width-35,0,25,Height),fmt);}
    }
    sealed class PanelMenuRenderer : ToolStripProfessionalRenderer {
        public PanelMenuRenderer(){RoundedEdges=false;}
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(Surface);}
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var p=Round(new Rectangle(0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1),11))using(var pen=new Pen(Color.FromArgb(76,72,72)))e.Graphics.DrawPath(pen,p);}
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){if(!e.Item.Selected&&!e.Item.Pressed)return;e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var p=Round(new Rectangle(1,1,e.Item.Width-2,e.Item.Height-2),7))using(var b=new SolidBrush(Color.FromArgb(65,61,61)))e.Graphics.FillPath(b,p);}
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){using(var pen=new Pen(Color.FromArgb(73,69,69)))e.Graphics.DrawLine(pen,8,e.Item.Height/2,e.Item.Width-8,e.Item.Height/2);}
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=e.Item.Enabled?TextColor:Secondary;base.OnRenderItemText(e);}
    }
    sealed class PillButton : Button {
        public Bitmap GlyphImage;
        readonly Stopwatch loadingClock=new Stopwatch(); public bool Loading { get { return loadingClock.IsRunning; } } public void SetLoading(bool value){if(value){if(!Loading)loadingClock.Restart();}else loadingClock.Reset();Invalidate();} public void AnimateLoading(){if(Loading){if(!String.IsNullOrEmpty(Text))Invalidate();else Invalidate(new Rectangle((Width-30)/2,(Height-30)/2,30,30));}}
        bool over,pressed;
        public PillButton() {
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            UseVisualStyleBackColor=false;
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        }
        protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){over=false;pressed=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){pressed=true;Invalidate();}base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnMouseCaptureChanged(EventArgs e){pressed=false;Invalidate();base.OnMouseCaptureChanged(e);}
        protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
        protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
        protected override void OnEnabledChanged(EventArgs e){Invalidate();base.OnEnabledChanged(e);}
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(Parent==null?Surface:Parent.BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Color fill=BackColor;
            if(Enabled && pressed)fill=FlatAppearance.MouseDownBackColor;
            else if(Enabled && over)fill=FlatAppearance.MouseOverBackColor;
            using(var p=Round(new Rectangle(0,0,Width-1,Height-1),Height/2))
            using(var brush=new SolidBrush(fill))g.FillPath(brush,p);
            if(Enabled && Focused && ShowFocusCues && !over) {
                using(var p=Round(new Rectangle(2,2,Width-5,Height-5),(Height-4)/2))
                using(var pen=new Pen(Color.FromArgb(140,140,140),1.25f))g.DrawPath(pen,p);
            }
            if(Loading){
                float size=Height*.43f;float x=(Width-size)/2f,y=(Height-size)/2f;
                Color ink=BackColor.GetBrightness()>.8f?Red:Color.White;
                float opacity=Math.Min(1f,0.75f+loadingClock.ElapsedMilliseconds/320f);
                var r=new RectangleF(x,y,size,size);
                using(var track=new Pen(Color.FromArgb((int)(45*opacity),ink),1.6f))g.DrawEllipse(track,r);
                using(var arc=new Pen(Color.FromArgb((int)(240*opacity),ink),1.8f)){arc.StartCap=LineCap.Round;arc.EndCap=LineCap.Round;g.DrawArc(arc,r,(float)(loadingClock.Elapsed.TotalSeconds*420%360),250);}
                return;
            }
            if(GlyphImage==null&&!String.IsNullOrEmpty(Text)){using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter})using(var ink=new SolidBrush(TextColor))g.DrawString(Text,Font,ink,new RectangleF(4,0,Width-8,Height),fmt);return;}
            if(GlyphImage!=null) {
                int size=(int)Math.Round(Height*0.60);
                var dest=new Rectangle((Width-size)/2,(Height-size)/2,size,size);
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.DrawImage(GlyphImage,dest,new Rectangle(0,0,GlyphImage.Width,GlyphImage.Height),GraphicsUnit.Pixel);
            }
        }
    }
    Button MakeButton(Rectangle bounds,Color color,string access,bool red) {
        var b=new PillButton{Bounds=bounds,BackColor=color,Text="",TabStop=true,AccessibleName=access,AccessibleRole=AccessibleRole.PushButton,Cursor=Cursors.Default,GlyphImage=red?phoneGlyph:micNormalGlyph};
        b.FlatAppearance.MouseOverBackColor=red?Color.FromArgb(235,55,51):Color.FromArgb(72,69,69);
        b.FlatAppearance.MouseDownBackColor=red?Color.FromArgb(204,39,37):Color.FromArgb(51,48,48);
        tips.SetToolTip(b,access);
        return b;
    }
    void SetMuted(bool value) {
        muted=value;
        mic.BackColor=muted?Color.White:Neutral; ((PillButton)mic).GlyphImage=muted?micMutedGlyph:micNormalGlyph;
        mic.FlatAppearance.MouseOverBackColor=muted?Color.FromArgb(242,242,242):Color.FromArgb(77,72,71);
        mic.FlatAppearance.MouseDownBackColor=muted?Color.FromArgb(230,230,230):Color.FromArgb(52,48,47);
        mic.AccessibleName=muted?"Включить микрофон":"Отключить микрофон";
        tips.SetToolTip(mic,mic.AccessibleName);
        mic.Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        if(drawerSnapshot!=null){g.DrawImageUnscaled(drawerSnapshot,0,0);using(var p=Round(new Rectangle(0,0,Width-1,Height-1),21))using(var pen=new Pen(Color.FromArgb(64,59,57)))g.DrawPath(pen,p);return;}
        using(var p=Round(new Rectangle(0,0,Width-1,Height-1),21))
        using(var pen=new Pen(Color.FromArgb(64,59,57)))g.DrawPath(pen,p);
        if(ClientSize.Height>drawerBase+3){using(var separator=new Pen(Color.FromArgb(69,64,64)))g.DrawLine(separator,14,drawerBase,Width-15,drawerBase);}
        if(avatarAtlas!=null) {
            DrawAvatar(g);
        } else if(reference!=null) {
            float phase=(float)(lifetime.Elapsed.TotalSeconds*4.0);
            float wave=(preview||confirmed)?(float)Math.Sin(phase):0f;
            float scale=1f+0.07f*wave;
            var saved=g.Save();
            g.TranslateTransform(30f,29f+2.0f*wave);
            g.RotateTransform(3f*wave);
            g.ScaleTransform(scale,scale);
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            g.DrawImage(reference,new RectangleF(-19,-19,38,38),new RectangleF(15,16,38,38),GraphicsUnit.Pixel);
            g.Restore(saved);
        }else DrawDefaultAvatar(g);
    }
    void BeginDrag(object sender,MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;dragging=true;dragStart=Cursor.Position;windowStart=Location;((Control)sender).Capture=true;}
    void MoveDrag(object sender,MouseEventArgs e){
        if(!dragging)return;
        var pos=Cursor.Position;var area=Screen.FromPoint(pos).WorkingArea;
        int x=windowStart.X+pos.X-dragStart.X,y=windowStart.Y+pos.Y-dragStart.Y;
        const int gap=8, snap=22;
        if(Math.Abs(x-(area.Left+gap))<snap)x=area.Left+gap;
        else if(Math.Abs(x-(area.Right-Width-gap))<snap)x=area.Right-Width-gap;
        if(Math.Abs(y-(area.Top+gap))<snap)y=area.Top+gap;
        else if(Math.Abs(y-(area.Bottom-Height-gap))<snap)y=area.Bottom-Height-gap;
        x=Math.Max(area.Left+gap,Math.Min(area.Right-Width-gap,x));
        y=Math.Max(area.Top+gap,Math.Min(area.Bottom-Height-gap,y));
        Location=new Point(x,y);
    }
    void EndDrag(object sender,MouseEventArgs e){dragging=false;((Control)sender).Capture=false;}
    static string Format(TimeSpan time){return ((int)time.TotalMinutes).ToString("00")+":"+time.Seconds.ToString("00");}
    static UIA.Condition Names(params string[] values) {
        var conditions=new UIA.Condition[values.Length];
        for(int i=0;i<values.Length;i++) conditions[i]=new UIA.PropertyCondition(UIA.AutomationElement.NameProperty,values[i]);
        return conditions.Length==1?conditions[0]:new UIA.OrCondition(conditions);
    }
    static UIA.AutomationElement Unique(UIA.AutomationElement parent,string[] names) {
        var list=parent.FindAll(UIA.TreeScope.Descendants,new UIA.AndCondition(
            new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty,UIA.ControlType.Button),Names(names)));
        return list.Count==1?list[0]:null;
    }
    static bool Supports(UIA.AutomationElement el,UIA.AutomationPattern pattern) {
        object p;return el!=null && el.Current.IsEnabled && el.TryGetCurrentPattern(pattern,out p);
    }
    static bool ConfirmedActive(bool end,bool marker,bool startOn){return end||marker||startOn;}
    static bool NativeActionTarget(bool active,bool native,int hwnd,int pid,int expectedHwnd,int expectedPid){
        return active&&native&&hwnd!=0&&pid!=0&&hwnd==expectedHwnd&&pid==expectedPid;
    }
    public static void TestCallDetection(){
        if(ConfirmedActive(false,false,false)||!ConfirmedActive(true,false,false)||!ConfirmedActive(false,true,false)||!ConfirmedActive(false,false,true))throw new Exception("Call classification failed");
        if(!NativeActionTarget(true,true,123,456,123,456)||NativeActionTarget(false,true,123,456,123,456)||NativeActionTarget(true,false,123,456,123,456)||NativeActionTarget(true,true,123,456,124,456)||NativeActionTarget(true,true,123,456,123,457))throw new Exception("Native action target guard failed");
        if(!NamedMuted("Unmute microphone")||NamedMuted("Mute microphone")||!NamedMuted("Turn microphone on")||NamedMuted("Turn microphone off"))throw new Exception("Microphone labels failed");
    }
    static State Read() {
        var result=new State();
        string title="ChatGPT", process="ChatGPT", startName=null, startId=null;
        try {
            var path=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"call-button.json");
            var cfg=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(System.IO.File.ReadAllText(path));
            string t=Convert.ToString(cfg["windowName"]), proc=Convert.ToString(cfg["processName"]);
            if(!String.IsNullOrWhiteSpace(t)&&System.Text.RegularExpressions.Regex.IsMatch(proc,@"(?i)openai|chatgpt|codex")){
                title=t;process=proc;startName=Convert.ToString(cfg["name"]);if(cfg.ContainsKey("automationId"))startId=Convert.ToString(cfg["automationId"]);
            }
        }catch{}
        var windows=UIA.AutomationElement.RootElement.FindAll(UIA.TreeScope.Children,Names(title));
        UIA.AutomationElement target=null;
        foreach(UIA.AutomationElement w in windows) {
            try{using(var proc=Process.GetProcessById(w.Current.ProcessId)) {
                if(!String.Equals(proc.ProcessName,process,StringComparison.OrdinalIgnoreCase))continue;
            }}catch{continue;}
            result.Candidates++;
            if(target!=null)return result;
            target=w;
        }
        if(target==null)return result;
        result.Available=true;result.Hwnd=target.Current.NativeWindowHandle;result.Pid=target.Current.ProcessId;
        result.End=Unique(target,EndNames);
        result.ActiveMarker=Unique(target,new[]{"Звонок в процессе","Call in progress","通話中"})!=null;
        result.Start=Unique(target,String.IsNullOrEmpty(startName)?StartNames:new[]{startName});
        if(result.Start!=null&&!String.IsNullOrEmpty(startId)&&result.Start.Current.AutomationId!=startId)result.Start=null;
        bool startOn=false;
        object startPattern;
        if(result.Start!=null&&result.Start.TryGetCurrentPattern(UIA.TogglePattern.Pattern,out startPattern))
            startOn=((UIA.TogglePattern)startPattern).Current.ToggleState==UIA.ToggleState.On;
        result.Active=ConfirmedActive(result.End!=null,result.ActiveMarker,startOn);
        if(!result.Active){result.StartReady=result.Start!=null&&result.Start.Current.IsEnabled&&(result.Start.TryGetCurrentPattern(UIA.TogglePattern.Pattern,out startPattern)?((UIA.TogglePattern)startPattern).Current.ToggleState==UIA.ToggleState.Off:Supports(result.Start,UIA.InvokePattern.Pattern));return result;}
        result.Mic=Unique(target,MicNames);
        object p;
        if(result.Mic!=null && result.Mic.Current.IsEnabled) {
            if(result.Mic.TryGetCurrentPattern(UIA.TogglePattern.Pattern,out p)) {
                var value=((UIA.TogglePattern)p).Current.ToggleState;
                result.MicReady=value!=UIA.ToggleState.Indeterminate;
                result.Muted=value==UIA.ToggleState.On;
            }else{
                // Some Chromium builds expose a named action (Invoke/Legacy) instead of Toggle.
                result.MicReady=true;
                result.Muted=NamedMuted(result.Mic.Current.Name);
            }
        }
        // The Python worker independently verifies an actual Invoke/Legacy action before dispatch.
        result.EndReady=result.End!=null && result.End.Current.IsEnabled;
        result.NativeReady=result.Hwnd!=0&&result.MicReady&&result.EndReady&&Supports(result.End,UIA.InvokePattern.Pattern)&&(Supports(result.Mic,UIA.TogglePattern.Pattern)||Supports(result.Mic,UIA.InvokePattern.Pattern));
        // Inspect only the call card for a duration label, if the native UI exposes one.
        if(result.End!=null)try{
            var card=UIA.TreeWalker.RawViewWalker.GetParent(result.End);
            var size=card.Current.BoundingRectangle;
            if(size.Width>=240&&size.Width<=650&&size.Height>=85&&size.Height<=260){
                var labels=card.FindAll(UIA.TreeScope.Descendants,new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty,UIA.ControlType.Text));
                foreach(UIA.AutomationElement item in labels){
                    string label=item.Current.Name; if((item.Current.AutomationId=="dot-name"||item.Current.AutomationId=="dot-display-name")&&WakeSettings.ValidName(label)) result.DotName=label;
                    if(!System.Text.RegularExpressions.Regex.IsMatch(label,@"^\d{1,3}:\d{2}(:\d{2})?$"))continue;
                    string[] parts=label.Split(':');int seconds=0;foreach(string part in parts)seconds=seconds*60+int.Parse(part);
                    if(result.OfficialElapsed.HasValue){result.OfficialElapsed=null;break;}result.OfficialElapsed=seconds;
                }
            }
        }catch{}
        return result;
    }
    void RefreshState() {
        if(busy||IsDisposed)return;
        busy=true;polling=true;
        ThreadPool.QueueUserWorkItem(delegate {
            State state=null;int audioMask=-1;
            if(initiated&&!confirmed)audioMask=CallAudioState.Read();
            try{state=Read();}catch{}
            if(IsDisposed)return;
            try{BeginInvoke((Action)delegate {busy=false;polling=false;if(state!=null&&!String.IsNullOrWhiteSpace(state.DotName)){detectedName=state.DotName;title.Text=DisplayName;}ApplyAudio(audioMask);Apply(state);DrainQueued(state,Request,ReconnectBackground);});}catch{}
        });
    }
    void ApplyAudio(int mask){
        if(!initiated||confirmed||mask!=3||audioConfirmed)return;
        audioConfirmed=true;if(elapsed==null)elapsed=Stopwatch.StartNew();clock.Text=Format(elapsedOffset+elapsed.Elapsed);
        try{System.IO.File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"diagnostics","audio-call-state.log"),DateTime.Now.ToString("s")+" ChatGPT capture+render active; timer started"+Environment.NewLine);}catch{}
    }
    void LogState(State state) {
        var summary=state==null?"unavailable":String.Format("windows={0} available={1} active={2} marker={3} mic={4} end={5} start={6} native={7} worker={8}",state.Candidates,state.Available,state.Active,state.ActiveMarker,state.MicReady,state.EndReady,state.StartReady,state.NativeReady,workerReady);
        if(summary==lastStateDiagnostic)return;lastStateDiagnostic=summary;
        try{var dir=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"diagnostics");System.IO.Directory.CreateDirectory(dir);System.IO.File.AppendAllText(System.IO.Path.Combine(dir,"panel-call-state.log"),DateTime.Now.ToString("s")+" "+summary+Environment.NewLine);}catch{}
    }
    void Apply(State state) {
        if(IsDisposed)return;
        LogState(state);
        nativeReady=state!=null&&state.NativeReady;nativeHwnd=nativeReady?state.Hwnd:0;nativePid=nativeReady?state.Pid:0;
        if(!controlsRevealed&&initiated&&initialHiddenAttempts==0&&(state==null||!state.Available||!state.Active)){ProbeInitialHidden();return;}
        if(state==null||!state.Available) {
            if(!confirmed&&initiated&&initialHiddenAttempts<1&&DateTime.UtcNow>=nextInitialHidden){ProbeInitialHidden();return;}
            controlsNeedRecovery=confirmed; if(worker!=null)StopWorker(); mic.Enabled=end.Enabled=confirmed&&!hangupPending; if(!confirmed&&initialHiddenAttempts>0)SetFallback(true);
            if(!confirmed && !audioConfirmed && lifetime.Elapsed.TotalSeconds>15){if(!initiated)Close();else{clock.Text="Нужно подключение";SetFallback(true);}}
            return;
        }
        if(hangupPending){
            if(state.StartReady&&!state.Active){if(++missing>=2){Hide();Close();return;}}
            else missing=0;
            if(DateTime.UtcNow-hangupSince<TimeSpan.FromSeconds(12))return;
            hangupPending=false;((PillButton)end).SetLoading(false);clock.Text="Завершение не подтверждено";Show();
        }
        if(state.Active) {
            SetFallback(false);
            missing=0;
            if(!confirmed){confirmed=true;if(elapsed==null)elapsed=Stopwatch.StartNew();clock.Text=Format(elapsedOffset+elapsed.Elapsed);} if(!originalTimerSynced&&state.OfficialElapsed.HasValue){originalTimerSynced=true;elapsedOffset=TimeSpan.FromSeconds(state.OfficialElapsed.Value);elapsed=Stopwatch.StartNew();clock.Text=Format(elapsedOffset);} controlsNeedRecovery=!state.MicReady||!state.EndReady; if(nativeReady){if(worker!=null)StopWorker();}else if((state.MicReady||state.EndReady)&&(worker==null || worker.HasExited || workerHwnd!=state.Hwnd || workerPid!=state.Pid))StartWorker(state);
            if(state.MicReady) {
                if(expectedMute.HasValue && state.Muted==expectedMute.Value) {
                    expectedMute=null;tips.SetToolTip(mic,mic.AccessibleName);
                    if(elapsed!=null)clock.Text=Format(elapsedOffset+elapsed.Elapsed);
                }
                if(!expectedMute.HasValue && muted!=state.Muted)SetMuted(state.Muted);
            }
            mic.Enabled=confirmed&&!hangupPending&&(nativeReady||workerReady||controlsNeedRecovery);end.Enabled=mic.Enabled;if((workerReady||nativeReady) && pendingAction.HasValue){bool next=pendingAction.Value;pendingAction=null;if(DateTime.UtcNow<pendingUntil && state.EndReady&&state.MicReady){Request(next);return;}}
            string label=muted?"Включить микрофон":"Отключить микрофон";
            if(mic.AccessibleName!=label){mic.AccessibleName=label;tips.SetToolTip(mic,label);}
        } else {
            mic.Enabled=end.Enabled=false;
            if(!confirmed&&initialHiddenAttempts>0)SetFallback(true);
            if(confirmed && state.StartReady){if(++missing>=2){Hide();Close();return;}} else missing=0;
            if(!confirmed && !audioConfirmed && lifetime.Elapsed.TotalSeconds>15){if(!initiated)Close();else{clock.Text="Нужно подключение";SetFallback(true);}}
        }
    }
    void StartWorker(State s) {
        if(s.Hwnd==0 || preview)return;
        StopWorker();
        var dir=AppDomain.CurrentDomain.BaseDirectory;
        var psi=new ProcessStartInfo {
            FileName=System.IO.Path.Combine(dir,@".venv\Scripts\python.exe"),
            Arguments="\""+System.IO.Path.Combine(dir,"CallControlActionV7.py")+"\" "+s.Hwnd+" "+s.Pid+" worker",
            WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
        };
        try {
            worker=Process.Start(psi);workerReady=false;workerHwnd=s.Hwnd;workerPid=s.Pid;
            var child=worker;
            child.StandardOutput.ReadLineAsync().ContinueWith(task => {
                try { BeginInvoke((Action)delegate {
                    if(worker!=child||IsDisposed)return;
                    workerReady=task.Status==System.Threading.Tasks.TaskStatus.RanToCompletion && task.Result=="READY";
                    if(!workerReady)StopWorker();
                    RefreshState();
                }); } catch{}
            });
        } catch {worker=null;}
    }
    void StopWorker() {
        var child=worker; worker=null;workerReady=false;workerHwnd=workerPid=0;
        if(child==null)return;
        try{if(!child.HasExited){child.StandardInput.Close();if(!child.WaitForExit(200))child.Kill();}}catch{}
        child.Dispose();
    }
    void ConfirmHiddenEnd(){
        busy=true;hangupPending=true;hangupSince=DateTime.UtcNow;
        ThreadPool.QueueUserWorkItem(delegate{
            bool ended=false;string result=null;
            try{var dir=AppDomain.CurrentDomain.BaseDirectory;for(int i=0;i<4;i++){
                using(var proc=Process.Start(new ProcessStartInfo{FileName=System.IO.Path.Combine(dir,"HiddenCallControl.exe"),Arguments="status-end",WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})){if(proc.WaitForExit(10000))result=proc.StandardOutput.ReadToEnd().Trim();}
                if(result=="READY"){ended=true;break;}
                var state=Read();if(state.Available&&state.StartReady&&!state.Active){ended=true;break;}
                Thread.Sleep(700);
            }}catch{}
            try{BeginInvoke((Action)delegate{busy=false;hangupPending=false;((PillButton)end).SetLoading(false);if(ended){Hide();Close();return;}clock.Text="Завершение не подтверждено";Show();mic.Enabled=end.Enabled=confirmed;});}catch{}
        });
    }
    void SetFallback(bool show){
        fallbackShown=show;
        if(!controlsRevealed&&!preview){
            controlsRevealed=true;drawerFrom=ClientSize.Height;drawerTo=drawerBase;var area=Screen.FromControl(this).WorkingArea;drawerAnchorBottom=Top+drawerTo>area.Bottom-8;drawerFixedEdge=drawerAnchorBottom?Bottom:Top;
            drawerSnapshot=CaptureDrawerSnapshot();tips.Dismiss();title.Hide();clock.Hide();mic.Hide();end.Hide();openFallback.Hide();backgroundFallback.Hide();drawerClock.Restart();return;
        }
        if(drawerSnapshot!=null)return;mic.Visible=end.Visible=!show;openFallback.Visible=backgroundFallback.Visible=show;openFallback.Enabled=backgroundFallback.Enabled=true;
    }
    void ReconnectBackground(){if(IsDisposed)return;if(busy){if(polling&&!queuedReconnect&&!queuedControl.HasValue){queuedReconnect=true;openFallback.Enabled=backgroundFallback.Enabled=false;((PillButton)backgroundFallback).SetLoading(true);backgroundFallback.Update();}return;}busy=true;openFallback.Enabled=backgroundFallback.Enabled=false;((PillButton)backgroundFallback).SetLoading(true);backgroundFallback.Update();clock.Text="Подключение…";ThreadPool.QueueUserWorkItem(delegate{
        string result=null;
        try{var dir=AppDomain.CurrentDomain.BaseDirectory;using(var proc=Process.Start(new ProcessStartInfo{FileName=System.IO.Path.Combine(dir,@".venv\Scripts\python.exe"),Arguments="\""+System.IO.Path.Combine(dir,"ReconnectBackground.py")+"\"",WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})){if(proc.WaitForExit(28000)&&proc.ExitCode==0)result=proc.StandardOutput.ReadToEnd().Trim();}}catch{}
        try{BeginInvoke((Action)delegate{busy=false;((PillButton)backgroundFallback).SetLoading(false);openFallback.Enabled=backgroundFallback.Enabled=true;if(result=="ACTIVE mute 0"||result=="ACTIVE mute 1"){confirmed=true;controlsNeedRecovery=true;if(elapsed==null)elapsed=Stopwatch.StartNew();SetMuted(result.EndsWith("1"));clock.Text=Format(elapsedOffset+elapsed.Elapsed);mic.Enabled=end.Enabled=true;SetFallback(false);}else clock.Text="Нужно подключение";RefreshState();});}catch{}
    });}
    void ProbeInitialHidden(){
        if(busy||initialHiddenAttempts>=1||IsDisposed)return;initialHiddenAttempts++;busy=true;
        ThreadPool.QueueUserWorkItem(delegate{
            string result=null;
            try{var dir=AppDomain.CurrentDomain.BaseDirectory;using(var proc=Process.Start(new ProcessStartInfo{FileName=System.IO.Path.Combine(dir,@".venv\Scripts\python.exe"),Arguments="\""+System.IO.Path.Combine(dir,"ReconnectBackground.py")+"\" --probe-only",WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})){if(proc.WaitForExit(22000)&&proc.ExitCode==0)result=proc.StandardOutput.ReadToEnd().Trim();}}catch{}
            try{BeginInvoke((Action)delegate{busy=false;if(result=="ACTIVE mute 0"||result=="ACTIVE mute 1"){confirmed=true;controlsNeedRecovery=true;if(elapsed==null)elapsed=Stopwatch.StartNew();clock.Text=Format(elapsedOffset+elapsed.Elapsed);SetMuted(result.EndsWith("1"));mic.Enabled=end.Enabled=true;SetFallback(false);}else SetFallback(true);RefreshState();});}catch{}
        });
    }
    void RecoverControls(bool hangup){
        if(busy||IsDisposed||!confirmed)return;
        busy=true;BeginControlLoading(hangup);StopWorker();
        clock.Text="Подключение…";
        ThreadPool.QueueUserWorkItem(delegate {
            State state=null;string result=null;
            try{
                var dir=AppDomain.CurrentDomain.BaseDirectory;
                using(var proc=Process.Start(new ProcessStartInfo{FileName=System.IO.Path.Combine(dir,"HiddenCallControl.exe"),Arguments=hangup?"end":(muted?"mute0":"mute1"),WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})){
                    if(proc.WaitForExit(22000))result=proc.StandardOutput.ReadToEnd().Trim();
                }
                if(result=="NO WINDOW"){
                    using(var proc=Process.Start(new ProcessStartInfo{FileName=System.IO.Path.Combine(dir,@".venv\Scripts\python.exe"),Arguments="\""+System.IO.Path.Combine(dir,"RecoverCallWindow.py")+"\"",WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true})){
                        if(proc.WaitForExit(16000)&&proc.ExitCode==0)state=Read();
                    }
                }
            }catch{}
            try{BeginInvoke((Action)delegate{
                busy=false;((PillButton)(hangup?end:mic)).SetLoading(false);
                if(result=="OK end"){Hide();Close();return;}
                if(result=="ACCEPTED end"){((PillButton)end).SetLoading(true);ConfirmHiddenEnd();return;}
                if(result=="ACCEPTED mute 0"||result=="ACCEPTED mute 1"||result=="PENDING mute 0"||result=="PENDING mute 1"){
                    SetMuted(result.EndsWith("1"));expectedMute=muted;expectedSince=DateTime.UtcNow;
                    controlsNeedRecovery=true;mic.Enabled=end.Enabled=true;RefreshState();return;
                }
                if(state!=null&&state.Active&&state.MicReady&&state.EndReady){
                    controlsNeedRecovery=false;pendingAction=hangup;pendingUntil=DateTime.UtcNow.AddSeconds(5);Apply(state);
                }else{
                    pendingAction=null;controlsNeedRecovery=true;mic.Enabled=end.Enabled=confirmed;SetFallback(true);clock.Text=result=="ACCEPTED end"?"Не подтверждено":"Нужно подключение";RefreshState();
                }
            });}catch{}
        });
    }
    void BeginControlLoading(bool hangup){
        var button=(PillButton)(hangup?end:mic);button.SetLoading(true);
        mic.Enabled=end.Enabled=false;if(button.IsHandleCreated)button.Update();
    }
    void DrainQueued(State state,Action<bool> dispatch,Action reconnect){
        if(IsDisposed||busy)return;
        if(queuedControl.HasValue){
            bool hangup=queuedControl.Value;queuedControl=null;
            if(!confirmed||hangupPending||(state!=null&&state.Available&&state.StartReady&&!state.Active)){
                ((PillButton)(hangup?end:mic)).SetLoading(false);
            }else{
                if(state==null||!state.Available||!state.Active)controlsNeedRecovery=true;
                dispatch(hangup);
            }
        }else if(queuedReconnect){
            queuedReconnect=false;
            if(fallbackShown)reconnect();
            else {((PillButton)backgroundFallback).SetLoading(false);openFallback.Enabled=backgroundFallback.Enabled=true;}
        }
    }
    public void TestControlClicks(){
        confirmed=true;busy=true;polling=true;Request(false);
        if(queuedControl!=false||!((PillButton)mic).Loading||mic.Enabled||end.Enabled)
            throw new InvalidOperationException("Mute click lost or lacked immediate loading");
        Request(true);if(queuedControl!=false)throw new InvalidOperationException("Duplicate click replaced first");
        busy=false;polling=false;int count=0;
        DrainQueued(new State{Available=true,Active=true},delegate(bool endCall){if(endCall)throw new InvalidOperationException("Wrong action");count++;},delegate{throw new InvalidOperationException("Unexpected reconnect");});
        DrainQueued(null,delegate{count++;},delegate{count++;});
        if(count!=1||queuedControl.HasValue)throw new InvalidOperationException("Click did not dispatch exactly once");
        ((PillButton)mic).SetLoading(false);mic.Enabled=end.Enabled=true;
        busy=true;polling=true;Request(true);
        if(queuedControl!=true||!((PillButton)end).Loading)throw new InvalidOperationException("Hang-up lacked loading");
        busy=false;polling=false;DrainQueued(new State{Available=true,StartReady=true},delegate{throw new InvalidOperationException("Dispatched after end");},delegate{});
        if(queuedControl.HasValue||((PillButton)end).Loading)throw new InvalidOperationException("Ended call kept loading");
        fallbackShown=true;busy=true;polling=true;ReconnectBackground();
        if(!queuedReconnect||!((PillButton)backgroundFallback).Loading)throw new InvalidOperationException("Reconnect click lost");
        busy=false;polling=false;count=0;DrainQueued(null,delegate{throw new InvalidOperationException("Wrong action");},delegate{count++;});
        if(count!=1||queuedReconnect)throw new InvalidOperationException("Reconnect not dispatched exactly once");
        using(var normal=new Bitmap(mic.Width,mic.Height))using(var loading=new Bitmap(mic.Width,mic.Height)){
            mic.Enabled=true;mic.CreateControl();mic.DrawToBitmap(normal,new Rectangle(0,0,mic.Width,mic.Height));
            ((PillButton)mic).SetLoading(true);mic.DrawToBitmap(loading,new Rectangle(0,0,mic.Width,mic.Height));
            int diff=0;for(int y=0;y<normal.Height;y++)for(int x=0;x<normal.Width;x++)if(normal.GetPixel(x,y)!=loading.GetPixel(x,y))diff++;
            if(diff<20)throw new InvalidOperationException("Loading glyph not visible immediately");
        }
    }
    // Revalidate the same unique native call on each explicit click; never retry a possibly delivered action.
    void DispatchNative(bool hangup){
        busy=true;BeginControlLoading(hangup);
        int hwnd=nativeHwnd,pid=nativePid;bool desired=!muted;
        ThreadPool.QueueUserWorkItem(delegate{
            bool attempted=false,accepted=false;
            try{
                var s=Read();object p;
                if(NativeActionTarget(s.Active,s.NativeReady,s.Hwnd,s.Pid,hwnd,pid)){
                    if(hangup){if(s.End.TryGetCurrentPattern(UIA.InvokePattern.Pattern,out p)){attempted=true;((UIA.InvokePattern)p).Invoke();accepted=true;}}
                    else if(s.Muted==desired)accepted=true;
                    else if(s.Mic.TryGetCurrentPattern(UIA.TogglePattern.Pattern,out p)){attempted=true;((UIA.TogglePattern)p).Toggle();accepted=true;}
                    else if(s.Mic.TryGetCurrentPattern(UIA.InvokePattern.Pattern,out p)){attempted=true;((UIA.InvokePattern)p).Invoke();accepted=true;}
                }
            }catch{}
            try{BeginInvoke((Action)delegate{
                busy=false;((PillButton)(hangup?end:mic)).SetLoading(false);
                if(hangup&&(accepted||attempted)){hangupPending=true;hangupSince=DateTime.UtcNow;((PillButton)end).SetLoading(true);}
                else if(!hangup&&accepted){expectedMute=desired;expectedSince=DateTime.UtcNow;SetMuted(desired);}
                else if(!accepted)clock.Text="Действие не подтверждено";
                RefreshState();
            });}catch{}
        });
    }
    void Request(bool hangup) {
        if(IsDisposed||!confirmed||hangupPending)return;
        if(busy){
            if(polling&&!queuedControl.HasValue&&!queuedReconnect){queuedControl=hangup;BeginControlLoading(hangup);}
            return;
        }
        if(nativeReady){DispatchNative(hangup);return;}
        if(controlsNeedRecovery||worker==null||worker.HasExited||!workerReady){RecoverControls(hangup);return;}
        if(worker==null||worker.HasExited){clock.Text="Обработчик недоступен";RefreshState();return;}
        busy=true;BeginControlLoading(hangup);
        var child=worker; bool desiredMute=!muted;
        ThreadPool.QueueUserWorkItem(delegate {
            string result=null;
            try{
                if(!workerReady)throw new InvalidOperationException();
                child.StandardInput.WriteLine(hangup?"end":(desiredMute?"mute 1":"mute 0"));child.StandardInput.Flush();
                var response=child.StandardOutput.ReadLineAsync();
                if(!response.Wait(hangup?12500:4000))throw new InvalidOperationException();
                result=response.Result;
            }catch{result=null;}
            try{BeginInvoke((Action)delegate {
                busy=false;((PillButton)(hangup?end:mic)).SetLoading(false); if(result=="OK end"){Hide();Close();Application.ExitThread();return;}
                if(result=="ACCEPTED end"){hangupPending=true;hangupSince=DateTime.UtcNow;((PillButton)end).SetLoading(true);RefreshState();return;}
                if(result=="ACCEPTED mute 0"||result=="ACCEPTED mute 1"){
                    SetMuted(result.EndsWith("1"));
                    expectedMute=muted;expectedSince=DateTime.UtcNow;tips.SetToolTip(mic,"Команда принята; состояние приложения обновляется.");
                }
                else if(result=="PENDING mute 0"||result=="PENDING mute 1"){
                    expectedMute=result.EndsWith("1");expectedSince=DateTime.UtcNow;
                    SetMuted(expectedMute.Value);tips.SetToolTip(mic,"Команда принята; состояние приложения обновляется.");
                }
                else {if(hangup && !Visible)Show();clock.Text="Действие не подтверждено";StopWorker();}
                RefreshState();
            });}catch{}
        });
    }
}