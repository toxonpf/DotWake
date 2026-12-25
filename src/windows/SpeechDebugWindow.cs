using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Text;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Timer=System.Windows.Forms.Timer;

internal sealed class SpeechDebugWindow:Form {
    const string MapName=@"Local\DotWake.SpeechDebug.Data",EventName=@"Local\DotWake.SpeechDebug.Visible";
    static readonly Color Bg=Color.FromArgb(32,32,32),Field=Color.FromArgb(48,48,48),Ink=Color.FromArgb(244,244,244),Sub=Color.FromArgb(180,180,180);
    readonly MemoryMappedFile map;readonly MemoryMappedViewAccessor view;readonly EventWaitHandle visible;readonly Timer timer=new Timer{Interval=180};
    readonly Label state,device,partial,command,decision;readonly TextBox transcript;readonly Meter level;readonly bool english;
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
    string T(string ru,string en){return english?en:ru;}
    internal static void Open(){
        Process.Start(new ProcessStartInfo{FileName=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"CallPanelV39.exe"),Arguments="--debug",UseShellExecute=false,CreateNoWindow=true});
    }
    internal static void Run(){
        bool created;using(var mutex=new Mutex(true,@"Local\DotWake.SpeechDebug.Window",out created)){if(!created)return;using(var window=new SpeechDebugWindow())Application.Run(window);}
    }
    SpeechDebugWindow(){
        english=WakeSettings.PhraseLanguage(WakeSettings.Read().Phrase)!="ru";
        Text="DotWake Speech Debug";StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.None;ClientSize=new Size(480,503);BackColor=Bg;ForeColor=Ink;Font=new Font("Segoe UI",10);DoubleBuffered=true;TopMost=true;
        var title=LabelAt(T("Диагностика речи","Speech diagnostics"),22,16,380,36,20,true,Ink);
        title.MouseDown+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);}};
        var close=new Button{Text="×",Bounds=new Rectangle(422,17,36,32),FlatStyle=FlatStyle.Flat,BackColor=Field,ForeColor=Ink,AccessibleName=T("Закрыть","Close")};close.FlatAppearance.BorderSize=0;close.Click+=delegate{Close();};Controls.Add(close);
        state=LabelAt(T("Ожидание слушателя…","Waiting for listener…"),22,58,435,26,11,true,Ink);
        device=LabelAt("",22,86,435,24,9,false,Sub);level=new Meter{Bounds=new Rectangle(22,115,435,9)};Controls.Add(level);
        LabelAt(T("Сейчас распознаёт (вся речь)","Live speech (unrestricted)"),22,141,435,23,10,true,Sub);partial=TextField(22,166,435,45);
        LabelAt(T("Распознанная речь","Recognized speech"),22,222,435,23,10,true,Sub);
        transcript=new TextBox{Bounds=new Rectangle(22,246,435,110),Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=Field,ForeColor=Ink,Font=new Font("Segoe UI",12),AccessibleName=T("Распознанная речь","Recognized speech")};Controls.Add(transcript);
        LabelAt(T("Отдельное распознавание команды","Separate command recognizer"),22,365,435,21,10,true,Sub);command=TextField(22,389,435,37);
        decision=LabelAt("",22,432,435,29,10,true,Ink);
        LabelAt(T("Только пока окно открыто. Аудио и текст не сохраняются.","Only while this window is open. No audio or text is saved."),22,466,435,32,9,false,Sub);
        map=MemoryMappedFile.CreateOrOpen(MapName,8192,MemoryMappedFileAccess.ReadWrite);view=map.CreateViewAccessor(0,8192);view.Write(0,0);view.Write(4,0);
        visible=new EventWaitHandle(true,EventResetMode.ManualReset,EventName);visible.Set();
        timer.Tick+=delegate{Read();};timer.Start();FormClosed+=delegate{timer.Stop();visible.Reset();view.Write(4,0);view.Dispose();map.Dispose();visible.Dispose();timer.Dispose();};
    }
    Label LabelAt(string s,int x,int y,int w,int h,int size,bool bold,Color color){var l=new Label{Text=s,Bounds=new Rectangle(x,y,w,h),AutoEllipsis=true,Font=new Font(bold?"Segoe UI Semibold":"Segoe UI",size),ForeColor=color,BackColor=Bg};Controls.Add(l);return l;}
    Label TextField(int x,int y,int w,int h){var l=LabelAt("—",x,y,w,h,13,false,Ink);l.BackColor=Field;l.Padding=new Padding(10,8,10,4);return l;}
    static Dictionary<string,object> Frame(MemoryMappedViewAccessor reader){
        int seq=reader.ReadInt32(0),length=reader.ReadInt32(4);if(seq==0||(seq&1)!=0||length<1||length>8184)return null;
        var data=new byte[length];reader.ReadArray(8,data,0,length);if(reader.ReadInt32(0)!=seq)return null;
        return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(data));
    }
    static string Val(Dictionary<string,object> row,string key){object v;return row.TryGetValue(key,out v)?Convert.ToString(v):"";}
    void Read(){try{
        var row=Frame(view);if(row==null)return;
        double stamp=Convert.ToDouble(row["time"]);double now=(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds;
        if(now-stamp>4){state.Text=T("Нет данных от слушателя","No listener data");partial.Text=command.Text="—";decision.Text="";level.Value=0;return;}
        string mode=Val(row,"mode"),what=Val(row,"decision");
        state.Text=mode=="call"?T("Команды микрофона","Microphone commands"):mode=="wake"?T("Ожидает фразу вызова","Listening for wake phrase"):T("Распознавание приостановлено","Recognition paused");
        device.Text=Val(row,"device");partial.Text=String.IsNullOrEmpty(Val(row,"partial"))?"—":Val(row,"partial");
        string history=Val(row,"heard").Replace("\n",Environment.NewLine);
        if(transcript.Text!=history){transcript.Text=history;transcript.SelectionStart=transcript.TextLength;transcript.ScrollToCaret();}
        command.Text=String.IsNullOrEmpty(Val(row,"command"))?"—":Val(row,"command");
        decision.Text=what=="wake"?T("Совпала фраза вызова","Wake phrase matched"):what=="mute"?T("Микрофон выключен","Microphone muted"):what=="unmute"?T("Микрофон включён","Microphone unmuted"):what=="pending"?T("Команда распознана, выполняется","Command matched, applying"):what=="failed"?T("Действие не подтверждено","Action not confirmed"):what=="ignored"?T("Команда не распознана","No command match"):what=="diagnostic-error"?T("Диагностика недоступна","Diagnostics unavailable"):"";
        level.Value=Math.Max(0,Math.Min(100,Convert.ToInt32(row["level"])));
    }catch{}}
    sealed class Meter:Control{
        int value;public int Value{get{return value;}set{this.value=value;Invalidate();}} public Meter(){DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(Field);using(var brush=new SolidBrush(value>85?Color.FromArgb(248,173,135):Color.FromArgb(165,213,180)))e.Graphics.FillRectangle(brush,0,0,Width*value/100,Height);}
    }
    internal static void Test(){
        using(var m=MemoryMappedFile.CreateNew(null,8192))using(var v=m.CreateViewAccessor(0,8192)){
            var bytes=Encoding.UTF8.GetBytes("{\"mode\":\"wake\",\"heard\":\"обычная речь\",\"command\":\"привет дот\",\"level\":12}");
            v.Write(0,1);v.Write(4,bytes.Length);v.WriteArray(8,bytes,0,bytes.Length);if(Frame(v)!=null)throw new Exception("Torn frame accepted");
            v.Write(0,2);var frame=Frame(v);if(frame==null||Val(frame,"heard")!="обычная речь"||Val(frame,"command")!="привет дот")throw new Exception("Debug frame lost");
        }
    }
}
