using System;using System.IO;using System.IO.Compression;using System.Reflection;using System.Diagnostics;using System.Windows.Forms;using System.Drawing;
static class Installer {
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length==1&&args[0]=="--verify"){using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("DotWake.Payload"))using(var z=new ZipArchive(s,ZipArchiveMode.Read))return z.GetEntry("Install.ps1")!=null&&z.GetEntry("CallPanelV38.exe")!=null&&z.GetEntry("settings.txt")==null&&z.GetEntry("call-button.json")==null?0:1;}
  using(var f=new Form{Text="Установка DotWake",ClientSize=new Size(448,235),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterScreen,MaximizeBox=false,MinimizeBox=false,Font=new Font("Segoe UI",10),BackColor=Color.FromArgb(47,44,44),ForeColor=Color.White}){
   var title=new Label{Text="DotWake",Font=new Font("Segoe UI",19,FontStyle.Bold),Location=new Point(18,15),AutoSize=true};
   var desc=new Label{Text="Локальный голосовой вызов Dot. Нужен Python 3.12 x64 и интернет.",Location=new Point(20,52),Size=new Size(408,48)};
   var path=new TextBox{Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DotWake"),Location=new Point(20,108),Width=364};
   var browse=new Button{Text="…",Location=new Point(389,106),Size=new Size(38,27)};browse.Click+=delegate{using(var d=new FolderBrowserDialog()){if(d.ShowDialog(f)==DialogResult.OK)path.Text=Path.Combine(d.SelectedPath,"DotWake");}};
   var startup=new CheckBox{Text="Автозапуск после калибровки",Location=new Point(20,147),Size=new Size(410,25)};
   var go=new Button{Text="Установить",Location=new Point(306,190),Size=new Size(123,30),BackColor=Color.FromArgb(73,100,90),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
   f.Controls.AddRange(new Control[]{title,desc,path,browse,startup,go});f.AcceptButton=go;
   go.Click+=delegate{try{
    string dest=Path.GetFullPath(path.Text);if(Directory.Exists(dest)&&Directory.GetFileSystemEntries(dest).Length>0)throw new Exception("Папка должна быть пустой.");
    string temp=Path.Combine(Path.GetTempPath(),"DotWake-Setup-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
    using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("DotWake.Payload"))using(var z=new ZipArchive(s,ZipArchiveMode.Read))z.ExtractToDirectory(temp);
    string script=Path.Combine(temp,"Install.ps1");
    Process.Start(new ProcessStartInfo{FileName="powershell.exe",Arguments="-NoProfile -NoExit -ExecutionPolicy Bypass -File \""+script+"\" -Destination \""+dest+"\""+(startup.Checked?" -Autostart":""),UseShellExecute=true,WorkingDirectory=temp});f.Close();
   }catch(Exception ex){MessageBox.Show(f,ex.Message,"Установка",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
   Application.Run(f);
  }return 0;
 }
}