using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Diagnostics;

internal static class UpdateClient {
    const string Repo="toxonpf/DotWake", Api="https://api.github.com/repos/"+Repo+"/releases?per_page=100";
    internal sealed class Release { public string Tag,Url,Hash; public long Size; }
    internal static string Current(string root){return File.ReadAllText(Path.Combine(root,"version.txt")).Trim();}
    static bool Parse(string tag,out Version version,out bool beta){
        version=null;beta=false;var m=Regex.Match(tag??"",@"^v?(\d+\.\d+\.\d+)(-beta)?$");
        if(!m.Success)return false;beta=m.Groups[2].Success;return Version.TryParse(m.Groups[1].Value,out version);
    }
    internal static bool Newer(string candidate,string current){
        Version c,v;bool cb,vb;if(!Parse(candidate,out c,out cb)||!Parse(current,out v,out vb))return false;
        int order=c.CompareTo(v);return order>0||(order==0&&vb&&!cb);
    }
    static string Field(Dictionary<string,object> d,string name){object v;return d.TryGetValue(name,out v)?Convert.ToString(v):"";}
    static bool Flag(Dictionary<string,object> d,string name){object v;return d.TryGetValue(name,out v)&&v is bool&&(bool)v;}
    internal static Release SelectRelease(string json,string installed){
        Version v;bool b;if(!Parse(installed,out v,out b))throw new InvalidDataException("Invalid installed version");
        var serializer=new JavaScriptSerializer{MaxJsonLength=4*1024*1024};
        var releases=serializer.DeserializeObject(json) as object[];if(releases==null)throw new InvalidDataException("Invalid release response");
        Dictionary<string,object> best=null;string tag=installed;
        foreach(object row in releases){var r=row as Dictionary<string,object>;if(r==null||Flag(r,"draft"))continue;string t=Field(r,"tag_name");
            if(t.StartsWith("v",StringComparison.Ordinal)&&Newer(t,tag)){tag=t;best=r;}}
        if(best==null)return null;
        object value;if(!best.TryGetValue("assets",out value))throw new InvalidDataException("Release has no installer");
        var assets=value as object[];if(assets==null)throw new InvalidDataException("Release has no installer");
        foreach(object row in assets){var a=row as Dictionary<string,object>;if(a==null||Field(a,"name")!="DotWake-Setup.exe"||Field(a,"state")!="uploaded")continue;
            string url=Field(a,"browser_download_url"),hash=Field(a,"digest");long size;
            if(url!="https://github.com/"+Repo+"/releases/download/"+tag+"/DotWake-Setup.exe"||!Regex.IsMatch(hash,@"^sha256:[0-9a-fA-F]{64}$")||!Int64.TryParse(Field(a,"size"),out size)||size<1024||size>512L*1024*1024)
                throw new InvalidDataException("Release installer has no valid SHA-256 or size");
            return new Release{Tag=tag,Url=url,Hash=hash.Substring(7).ToUpperInvariant(),Size=size};
        }
        throw new InvalidDataException("Release has no verified installer");
    }
    static HttpWebResponse Fetch(Uri uri,bool asset){
        for(int hop=0;hop<5;hop++){
            bool valid=uri.Scheme=="https"&&(asset?(uri.Host=="github.com"||uri.Host=="release-assets.githubusercontent.com"||uri.Host=="objects.githubusercontent.com"):uri.Host=="api.github.com");
            if(!valid||!String.IsNullOrEmpty(uri.UserInfo)||!uri.IsDefaultPort)throw new InvalidDataException("Unexpected download host");
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(uri);request.AllowAutoRedirect=false;request.UserAgent="DotWake-Updater";request.Timeout=20000;request.ReadWriteTimeout=30000;
            request.Accept=asset?"application/octet-stream":"application/vnd.github+json";
            var response=(HttpWebResponse)request.GetResponse();
            int code=(int)response.StatusCode;if(code>=300&&code<400){string next=response.Headers["Location"];response.Dispose();if(String.IsNullOrEmpty(next))throw new InvalidDataException("Missing redirect");uri=new Uri(uri,next);continue;}
            if(response.StatusCode!=HttpStatusCode.OK){response.Dispose();throw new InvalidDataException("Unexpected response");}return response;
        }
        throw new InvalidDataException("Too many redirects");
    }
    internal static Release Check(string root){
        using(var response=Fetch(new Uri(Api),false))using(var stream=response.GetResponseStream())using(var memory=new MemoryStream()){
            var buffer=new byte[32768];int n;while((n=stream.Read(buffer,0,buffer.Length))>0){if(memory.Length+n>4*1024*1024)throw new InvalidDataException("Release response too large");memory.Write(buffer,0,n);}
            return SelectRelease(Encoding.UTF8.GetString(memory.ToArray()),Current(root));
        }
    }
    static string AppFolder(string root){string app=Path.Combine(root,"app");return File.Exists(Path.Combine(app,"version.txt"))?app:root;}
    static string StartupCache(string root){return Path.Combine(AppFolder(root),"update-available.txt");}
    internal static bool StartupEnabled(string root){try{return File.ReadAllText(Path.Combine(AppFolder(root),"update-check.txt")).Trim()!="0";}catch{return true;}}
    internal static string CachedTag(string root){try{string tag=File.ReadAllText(StartupCache(root)).Trim();return Newer(tag,Current(root))?tag:null;}catch{return null;}}
    internal static string CheckAtStartup(string root,Func<string,Release> check=null){
        if(!StartupEnabled(root))return null;
        Release release=check==null?Check(root):check(root);
        string tag=release!=null&&Newer(release.Tag,Current(root))?release.Tag:null;
        try{string path=StartupCache(root);if(tag!=null)File.WriteAllText(path,tag,new UTF8Encoding(false));else if(File.Exists(path))File.Delete(path);}catch{}
        return tag;
    }
    internal static void Verify(string file,Release r){
        if(new FileInfo(file).Length!=r.Size)throw new InvalidDataException("Installer size mismatch");
        using(var stream=File.OpenRead(file))using(var sha=SHA256.Create()){
            string digest=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
            if(!String.Equals(digest,r.Hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Installer SHA-256 mismatch");
        }
    }
    internal static string Download(Release r,Action<int> progress){
        string dir=Path.Combine(Path.GetTempPath(),"DotWake-Update-"+Guid.NewGuid().ToString("N")),file=Path.Combine(dir,"DotWake-Setup.exe");
        Directory.CreateDirectory(dir);
        try{
            using(var response=Fetch(new Uri(r.Url),true))using(var stream=response.GetResponseStream())using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                var buffer=new byte[65536];long done=0;int n,previous=-1;while((n=stream.Read(buffer,0,buffer.Length))>0){
                    done+=n;if(done>r.Size)throw new InvalidDataException("Installer exceeds expected size");output.Write(buffer,0,n);
                    int pct=(int)(100*done/r.Size);if(pct!=previous){previous=pct;progress(pct);}
                }
            }
            Verify(file,r);return file;
        }catch{try{if(File.Exists(file))File.Delete(file);Directory.Delete(dir,false);}catch{}throw;}
    }
    // Shared UI controller: check first, install only on a second explicit click.
    internal sealed class ButtonFlow {
        readonly Button button;readonly Label status;readonly Func<bool> english;readonly string root;Release available;bool busy;
        internal ButtonFlow(Button b,Label label,Func<bool> en){
            button=b;status=label;english=en;string baseDir=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);string parent=Path.GetDirectoryName(baseDir);root=Path.GetFileName(baseDir).Equals("app",StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(parent,".dotwake-install"))?parent:baseDir;button.Click+=delegate{Click();};Refresh();
        }
        string T(string ru,string en){return english()?en:ru;}
        internal void Refresh(){if(busy)return;string tag=available!=null?available.Tag:CachedTag(root);button.Text=tag==null?T("Проверить обновления","Check for updates"):T("Установить ","Install ")+tag;button.AccessibleName=button.Text;try{status.Text=tag==null?"DotWake "+Current(root):T("Доступна ","Available ")+tag;}catch{status.Text=T("Версия не определена","Version unavailable");}}
        void Post(Action a){try{if(!button.IsDisposed&&button.IsHandleCreated)button.BeginInvoke(a);}catch{}}
        void Click(){
            if(busy)return;busy=true;button.Enabled=false;
            if(available==null){
                string requested=CachedTag(root);
                status.Text=T("Проверяем GitHub…","Checking GitHub…");
                Task.Factory.StartNew(delegate{
                    try{var release=Check(root);if(release==null){try{File.Delete(StartupCache(root));}catch{}}Post(delegate{available=release;busy=false;button.Enabled=true;Refresh();status.Text=release==null?T("Установлена актуальная версия","You’re up to date"):T("Доступна ","Available ")+release.Tag;if(release!=null&&requested==release.Tag)Click();});}
                    catch(Exception ex){Post(delegate{busy=false;button.Enabled=true;Refresh();status.Text=T("Не удалось проверить обновления","Could not check for updates");status.AccessibleDescription=ex.Message;});}
                });return;
            }
            var chosen=available;status.Text=T("Загрузка…","Downloading…");
            Task.Factory.StartNew(delegate{
                try{
                    string file=Download(chosen,pct=>Post(delegate{status.Text=T("Загрузка ","Downloading ")+pct+"%";}));
                    Post(delegate{
                        try{
                            status.Text=T("Запуск проверенного установщика…","Starting verified installer…");
                            Process.Start(new ProcessStartInfo{FileName=file,Arguments="--update \""+root+"\" \""+chosen.Tag+"\" "+(english()?"en":"ru"),UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)});
                        }catch(Exception ex){busy=false;button.Enabled=true;status.Text=ex.Message;}
                    });
                }catch(Exception ex){Post(delegate{busy=false;button.Enabled=true;status.Text=T("Загрузка или проверка не удалась","Download or verification failed");status.AccessibleDescription=ex.Message;});}
            });
        }
    }
    internal static void Test(){
        string folder=Path.Combine(Path.GetTempPath(),"DotWake-update-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);try{File.WriteAllText(Path.Combine(folder,"version.txt"),"0.1.0-beta");int calls=0;Func<string,Release> fake=delegate{calls++;return new Release{Tag="v0.1.1-beta"};};if(CheckAtStartup(folder,fake)!="v0.1.1-beta"||CachedTag(folder)!="v0.1.1-beta"||calls!=1)throw new Exception("Startup check failed");File.WriteAllText(Path.Combine(folder,"update-check.txt"),"0");if(CheckAtStartup(folder,fake)!=null||calls!=1)throw new Exception("Disabled startup check ran");File.WriteAllText(Path.Combine(folder,"update-check.txt"),"1");if(CheckAtStartup(folder,delegate{return null;})!=null||CachedTag(folder)!=null)throw new Exception("Stale release cache");}finally{foreach(string name in new[]{"version.txt","update-check.txt","update-available.txt"})if(File.Exists(Path.Combine(folder,name)))File.Delete(Path.Combine(folder,name));Directory.Delete(folder);}
        if(!Newer("v0.1.10-beta","0.1.9-beta")||Newer("v0.1.9-beta","0.1.10-beta")||!Newer("v0.1.10","0.1.10-beta")||Newer("v0.1.10-beta","0.1.10"))throw new Exception("Version comparison");
        var json="[{\"tag_name\":\"v0.2.0-beta\",\"draft\":true},{\"tag_name\":\"v0.1.11-beta\",\"draft\":false,\"assets\":[{\"name\":\"DotWake-Setup.exe\",\"state\":\"uploaded\",\"browser_download_url\":\"https://github.com/toxonpf/DotWake/releases/download/v0.1.11-beta/DotWake-Setup.exe\",\"digest\":\"sha256:"+new string('a',64)+"\",\"size\":12345}]}]";
        var release=SelectRelease(json,"0.1.10-beta");if(release==null||release.Tag!="v0.1.11-beta"||SelectRelease(json,"0.1.11-beta")!=null)throw new Exception("Release selection");
        try{SelectRelease(json.Replace("sha256:","invalid:"),"0.1.10-beta");throw new Exception("Missing digest was accepted");}catch(InvalidDataException){}
        try{SelectRelease(json.Replace("github.com/toxonpf/DotWake","example.com/toxonpf/DotWake"),"0.1.10-beta");throw new Exception("Foreign URL was accepted");}catch(InvalidDataException){}
    }
}
