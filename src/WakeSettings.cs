using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Text.RegularExpressions;

internal sealed class WakeSettings {
    public string Name="Dot", Phrase="hey dot"; public bool Automatic;
    static string PathName {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings.txt");}}
    public static WakeSettings Read(){
        var s=new WakeSettings();try{var lines=File.ReadAllLines(PathName,Encoding.UTF8);
        if(lines.Length==3&&ValidName(lines[1])&&ValidPhrase(lines[2])){s.Automatic=lines[0]=="auto";s.Name=lines[1];s.Phrase=Normalize(lines[2]);}}catch{}return s;
    }
    public static string Normalize(string value){return Regex.Replace(value.Trim().ToLowerInvariant(),@"[\s,]+"," ");}
    public static bool ValidName(string value){return !String.IsNullOrWhiteSpace(value)&&value.Length<=60&&!value.Contains("\r")&&!value.Contains("\n");}
    public static bool ValidPhrase(string value){return !String.IsNullOrWhiteSpace(value)&&value.Length<=100&&Regex.IsMatch(Normalize(value),@"^(?:[a-z]+( [a-z]+){0,9}|[а-яё]+( [а-яё]+){0,9})$",RegexOptions.IgnoreCase);}
    public void Save(){
        if(!ValidName(Name)||!ValidPhrase(Phrase))throw new ArgumentException("Введите имя и английскую или русскую фразу (до 10 слов).");
        string temp=PathName+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllLines(temp,new[]{Automatic?"auto":"manual",Name.Trim(),Normalize(Phrase)},new UTF8Encoding(false));
        try{if(File.Exists(PathName))File.Replace(temp,PathName,null);else File.Move(temp,PathName);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static void Test(){
        if(!ValidPhrase("Димка, мальчик мой")||Normalize(" ДИМКА,  мальчик мой ")!="димка мальчик мой"||!ValidPhrase("hey dot")||ValidPhrase("hey дот")||ValidPhrase("1")||ValidName(" "))throw new InvalidOperationException("Settings validation");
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
    sealed class SettingsDialog:Form {
        static readonly Color Bg=Color.FromArgb(32,32,32), Field=Color.FromArgb(48,48,48), Edge=Color.FromArgb(65,65,65), Ink=Color.FromArgb(244,244,244), Muted=Color.FromArgb(177,177,177);
        readonly WakeSettings value;bool english;
        readonly Label heading,subtitle,nameLabel,autoLabel,autoHint,phraseLabel,status;
        readonly TextBox name,phrase;
        readonly ToggleBox automatic;
        readonly QuietButton ok,cancel,language,close;
        [DllImport("user32.dll")]static extern bool ReleaseCapture();
        [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int message,IntPtr w,IntPtr l);
        string T(string ru,string en){return english?en:ru;}
        public SettingsDialog(WakeSettings s){
            value=s;english=Regex.IsMatch(s.Phrase,@"^[a-z ]+$",RegexOptions.IgnoreCase);
            Text="DotWake Settings";StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.None;ClientSize=new Size(460,416);BackColor=Bg;ForeColor=Ink;Font=new Font("Segoe UI",10);TopMost=true;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.Dpi;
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
            cancel=ButtonAt("",211,366,106,34,false);cancel.DialogResult=DialogResult.Cancel;
            ok=ButtonAt("",326,366,109,34,true);AcceptButton=ok;CancelButton=cancel;
            phrase.TextChanged+=delegate{UpdateStatus();};automatic.CheckedChanged+=delegate{automatic.Invalidate();};ok.Click+=delegate{SaveValue();};
            ApplyLanguage();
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
            automatic.AccessibleName=autoLabel.Text;phraseLabel.Text=T("Фраза вызова","Wake phrase");name.AccessibleName=nameLabel.Text;phrase.AccessibleName=phraseLabel.Text;
            language.Text=english?"RU":"EN";language.AccessibleName=english?"Switch to Russian":"Переключить на английский";close.AccessibleName=T("Закрыть","Close");
            cancel.Text=T("Отмена","Cancel");ok.Text=T("Сохранить","Save");UpdateStatus();
        }
        void UpdateStatus(){string v=Normalize(phrase.Text);status.ForeColor=Muted;status.Text=ValidPhrase(v)?(Regex.IsMatch(v,@"^[a-z ]+$")?T("Модель: английская · применяется автоматически","English model · applies automatically"):T("Модель: русская · применяется автоматически","Russian model · applies automatically")):T("Введите английскую или русскую фразу до 10 слов.","Enter an English or Russian phrase of up to 10 words.");}
        void SaveValue(){
            if(!ValidName(name.Text)||!ValidPhrase(phrase.Text)){status.ForeColor=Color.FromArgb(248,155,151);status.Text=T("Проверь имя и фразу: до 60 символов и 10 слов.","Check the name and phrase: up to 60 characters and 10 words.");return;}
            try{value.Name=name.Text;value.Phrase=phrase.Text;value.Automatic=automatic.Checked;value.Save();DialogResult=DialogResult.OK;Close();}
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
        readonly Label heading,nameLabel,autoLabel,hint,phraseLabel,validation;
        readonly TextBox name,phrase;
        readonly CheckBox automatic;
        readonly EditorButton back,language,save,cancel;
        public event Action Saved,Back;
        string T(string ru,string en){return english?en:ru;}
        public InlineSettings(WakeSettings settings){
            value=settings;english=Regex.IsMatch(settings.Phrase,@"^[a-z ]+$",RegexOptions.IgnoreCase);
            Size=new Size(306,286);BackColor=Surface;DoubleBuffered=true;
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
            validation=Lbl("",2,220,302,27,8,false,Sub);phrase.TextChanged+=delegate{ValidateHint();};
            cancel=Btn("",2,250,142,34,false);save=Btn("",155,250,149,34,true);
            cancel.Click+=delegate{if(Back!=null)Back();};save.Click+=delegate{SaveNow();};
            Localize();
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
            nameLabel.Text=T("Имя Дота","Dot name");autoLabel.Text=T("Автоимя из ChatGPT","Use ChatGPT name");automatic.AccessibleName=autoLabel.Text;hint.Text=T("Ручное имя используется как запасное.","The manual name is used as a fallback.");
            phraseLabel.Text=T("Фраза вызова","Wake phrase");name.AccessibleName=nameLabel.Text;phrase.AccessibleName=phraseLabel.Text;
            back.AccessibleName=T("Назад","Back");cancel.Text=T("Отмена","Cancel");save.Text=T("Сохранить","Save");ValidateHint();
        }
        void ValidateHint(){string v=Normalize(phrase.Text);validation.ForeColor=Sub;
            validation.Text=ValidPhrase(v)?(Regex.IsMatch(v,@"^[a-z ]+$")?T("Модель: английская","English recognition model"):T("Модель: русская","Russian recognition model")):T("Английская или русская фраза до 10 слов.","English or Russian phrase, up to 10 words.");
        }
        void SaveNow(){
            if(!ValidName(name.Text)||!ValidPhrase(phrase.Text)){validation.ForeColor=Color.FromArgb(255,155,150);validation.Text=T("Проверь имя и фразу.","Check your name and phrase.");return;}
            try{value.Name=name.Text;value.Phrase=Normalize(phrase.Text);value.Automatic=automatic.Checked;value.Save();if(Saved!=null)Saved();}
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
