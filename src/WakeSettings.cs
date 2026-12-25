using System;
using System.IO;
using System.Text;
using System.Drawing;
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
        var s=Read();
        using(var f=new Form{Text="Настройки DotWake",FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=owner==null?FormStartPosition.CenterScreen:FormStartPosition.CenterParent,ClientSize=new Size(390,271),BackColor=Color.FromArgb(47,44,44),ForeColor=Color.White,Font=new Font("Segoe UI",10),MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=owner==null,TopMost=true}){
            var auto=new CheckBox{Text="Подхватывать имя из ChatGPT, если доступно",Location=new Point(18,16),Size=new Size(355,30),Checked=s.Automatic,ForeColor=Color.White};
            var name=new TextBox{Text=s.Name,Location=new Point(18,80),Width=354,MaxLength=60,BackColor=Color.FromArgb(62,59,59),ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle};
            var phrase=new TextBox{Text=s.Phrase,Location=new Point(18,151),Width=354,MaxLength=100,BackColor=name.BackColor,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle};
            var hint=new Label{Text="Ручное имя используется, если автоподхват недоступен.",Location=new Point(18,49),Size=new Size(354,30),ForeColor=Color.Silver,Font=new Font("Segoe UI",9)};
            var pl=new Label{Text="Фраза вызова / Wake phrase",Location=new Point(18,125),AutoSize=true};
            var note=new Label{Text="Изменения применяются при следующем ожидании фразы.",Location=new Point(18,185),Size=new Size(354,32),ForeColor=Color.Silver,Font=new Font("Segoe UI",9)};
            var ok=new Button{Text="Сохранить",Location=new Point(250,230),Size=new Size(122,30),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(72,85,80),ForeColor=Color.White};
            var cancel=new Button{Text="Отмена",Location=new Point(120,230),Size=new Size(120,30),FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
            f.Controls.AddRange(new Control[]{auto,hint,name,pl,phrase,note,ok,cancel});f.AcceptButton=ok;f.CancelButton=cancel;
            ok.Click+=delegate{try{s.Name=name.Text;s.Phrase=phrase.Text;s.Automatic=auto.Checked;s.Save();f.DialogResult=DialogResult.OK;}catch(Exception ex){MessageBox.Show(f,ex.Message,"Настройки",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
            return (owner==null?f.ShowDialog():f.ShowDialog(owner))==DialogResult.OK;
        }
    }
}