using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
static class DotWakeLauncher {
    [STAThread] static int Main(string[] args){
        string root=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        string app=Directory.Exists(Path.Combine(root,"app"))?Path.Combine(root,"app"):root;
        bool english=true;try{var lines=File.ReadAllLines(Path.Combine(app,"settings.txt"));if(lines.Length>=3)english=!System.Text.RegularExpressions.Regex.IsMatch(lines[2],"[а-яё]",System.Text.RegularExpressions.RegexOptions.IgnoreCase);}catch{}
        Func<string,string,string> t=(ru,en)=>english?en:ru;
        string python=Path.Combine(app,@".venv\Scripts\pythonw.exe"),script=Path.Combine(app,"WakeBackground.pyw");
        bool valid=File.Exists(Path.Combine(root,".dotwake-install"))&&File.Exists(python)&&File.Exists(script)&&File.Exists(Path.Combine(app,"CallPanelV39.exe"))&&File.Exists(Path.Combine(app,"DotWakeListener.exe"));
        if(args.Length==1&&args[0]=="--verify")return valid?0:1;
        if(args.Length==1&&args[0]=="--test-startup"){try{StartupOptions.Test();return 0;}catch(Exception ex){File.WriteAllText(Path.Combine(root,"startup-test-error.txt"),ex.ToString());return 1;}}
        bool silent=args.Length==1&&(args[0]=="--startup"||args[0]=="--watch-chatgpt");
        try{
            if(!valid&&silent)return 0;
            if(!valid)throw new Exception(t("Установка DotWake неполная. Запусти установщик.","DotWake installation is incomplete. Run setup."));
            Action launch=delegate{if(!StartupOptions.ListenerRunning()&&File.Exists(Path.Combine(app,"call-button.json")))Process.Start(new ProcessStartInfo{FileName=python,Arguments="\""+script+"\"",UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=app});};
            if(silent){if(args[0]=="--watch-chatgpt")StartupOptions.Watch(launch);else if(StartupOptions.Read()==StartupOptions.Mode.Windows)launch();return 0;}
            StartupOptions.EnsureWatcher();
            bool running=StartupOptions.ListenerRunning();
            if(running){Process.Start(new ProcessStartInfo{FileName=Path.Combine(app,"CallPanelV39.exe"),Arguments="--settings",UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=app});return 0;}
            if(!File.Exists(Path.Combine(app,"call-button.json"))){
                if(MessageBox.Show(t("Сначала откалибруй кнопку звонка. Открыть калибровку?","Calibrate the call button first. Open calibration?"),"DotWake",MessageBoxButtons.YesNo,MessageBoxIcon.Information)!=DialogResult.Yes)return 0;
                Process.Start(new ProcessStartInfo{FileName="powershell.exe",Arguments="-NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File \""+Path.Combine(app,"CallButton.ps1")+"\" -Mode Calibrate -Language "+(english?"en":"ru"),UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=app});return 0;
            }
            Process.Start(new ProcessStartInfo{FileName=python,Arguments="\""+script+"\"",UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=app});return 0;
        }catch(Exception ex){if(silent)return 1;MessageBox.Show(ex.Message,"DotWake",MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
    }
}
