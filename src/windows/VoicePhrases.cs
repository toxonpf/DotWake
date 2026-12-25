using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
internal static class VoicePhrases {
 internal static string Normalize(string s){return Regex.Replace(s.Normalize(NormalizationForm.FormKC).ToLowerInvariant(),@"[\s,、]+"," ").Trim();}
 internal static string Language(string s){if(String.IsNullOrWhiteSpace(s)||s.Length>100)return null;s=Normalize(s);if(Regex.IsMatch(s,@"^[a-z]+( [a-z]+){0,9}$"))return "en";if(Regex.IsMatch(s,@"^[а-яё]+( [а-яё]+){0,9}$"))return "ru";if(Regex.IsMatch(s,@"^[\u3041-\u3096\u3099-\u309f\u30a1-\u30fa\u30fc-\u30ff\u3400-\u4dbf\u4e00-\u9fff々〆]+( [\u3041-\u3096\u3099-\u309f\u30a1-\u30fa\u30fc-\u30ff\u3400-\u4dbf\u4e00-\u9fff々〆]+){0,9}$"))return "ja";return null;}
 internal static string[] Defaults(string wake){string lang=Language(wake);return lang=="ru"?new[]{"дот выключи микрофон","дот включи микрофон"}:lang=="ja"?new[]{"ドット マイクをミュート","ドット マイクをオン"}:new[]{"dot microphone off","dot microphone on"};}
 static string Kana(string s){var chars=s.Replace(" ","").ToCharArray();for(int i=0;i<chars.Length;i++)if((chars[i]>=0x30a1&&chars[i]<=0x30f6)||(chars[i]>=0x30fd&&chars[i]<=0x30fe))chars[i]=(char)(chars[i]-0x60);return new string(chars);}
 internal static bool Same(string a,string b,string lang){a=Normalize(a);b=Normalize(b);if(lang=="ja"){a=Kana(a);b=Kana(b);}return a==b;}
 internal static bool Valid(string wake,string mute,string unmute){string lang=Language(wake);return lang!=null&&Language(mute)==lang&&Language(unmute)==lang&&!Same(mute,unmute,lang);}
 internal static bool AreDefaults(string wake,string mute,string unmute){var d=Defaults(wake);return Same(mute,d[0],Language(wake))&&Same(unmute,d[1],Language(wake));}
 internal static void Read(string folder,string wake,out bool enabled,out string mute,out string unmute){var d=Defaults(wake);enabled=true;mute=d[0];unmute=d[1];try{var v=File.ReadAllLines(Path.Combine(folder,"voice-mic.txt"),Encoding.UTF8);if(v.Length>0)enabled=v[0].Trim()!="0";if(v.Length==3&&Valid(wake,v[1],v[2])){mute=Normalize(v[1]);unmute=Normalize(v[2]);}}catch{}}
 internal static void Save(string path,bool enabled,string mute,string unmute){string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllLines(temp,new[]{enabled?"1":"0",Normalize(mute),Normalize(unmute)},new UTF8Encoding(false));if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
}