using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
[ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class DeviceEnumerator {}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IMMDeviceEnumerator {
 [PreserveSig]int EnumAudioEndpoints(int flow,int mask,out IMMDeviceCollection devices);
}
[ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IMMDeviceCollection { [PreserveSig]int GetCount(out uint n);[PreserveSig]int Item(uint i,out IMMDevice d);}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IMMDevice { [PreserveSig]int Activate(ref Guid iid,int context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object o); }
[ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IAudioSessionManager2 {
 [PreserveSig]int GetAudioSessionControl(IntPtr id,uint flags,out IntPtr ctl);[PreserveSig]int GetSimpleAudioVolume(IntPtr id,uint flags,out IntPtr vol);[PreserveSig]int GetSessionEnumerator(out IAudioSessionEnumerator list);
}
[ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IAudioSessionEnumerator { [PreserveSig]int GetCount(out int n);[PreserveSig]int GetSession(int i,[MarshalAs(UnmanagedType.IUnknown)]out object ctl); }
[ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IAudioSessionControl2 {
 [PreserveSig]int GetState(out int state);[PreserveSig]int GetDisplayName(out IntPtr s);[PreserveSig]int SetDisplayName(IntPtr s,ref Guid id);[PreserveSig]int GetIconPath(out IntPtr p);[PreserveSig]int SetIconPath(IntPtr p,ref Guid id);[PreserveSig]int GetGroupingParam(out Guid id);[PreserveSig]int SetGroupingParam(ref Guid id,ref Guid context);[PreserveSig]int RegisterAudioSessionNotification(IntPtr n);[PreserveSig]int UnregisterAudioSessionNotification(IntPtr n);[PreserveSig]int GetSessionIdentifier(out IntPtr s);[PreserveSig]int GetSessionInstanceIdentifier(out IntPtr s);[PreserveSig]int GetProcessId(out uint pid);
}
static class CallAudioState {
 static bool Official(uint pid){try{using(var p=Process.GetProcessById((int)pid))return p.ProcessName.Equals("ChatGPT",StringComparison.OrdinalIgnoreCase)&&p.MainModule.FileName.IndexOf(@"\WindowsApps\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)>=0;}catch{return false;}}
 public static int Read(){int mask=0;try{var en=(IMMDeviceEnumerator)new DeviceEnumerator();try{for(int flow=0;flow<2;flow++){IMMDeviceCollection c;if(en.EnumAudioEndpoints(flow,1,out c)<0)continue;try{uint count;c.GetCount(out count);for(uint i=0;i<count;i++){IMMDevice d;if(c.Item(i,out d)<0)continue;try{Guid guid=typeof(IAudioSessionManager2).GUID;object o;if(d.Activate(ref guid,23,IntPtr.Zero,out o)<0)continue;try{var m=(IAudioSessionManager2)o;IAudioSessionEnumerator list;if(m.GetSessionEnumerator(out list)<0)continue;try{int n;list.GetCount(out n);for(int j=0;j<n;j++){object raw;if(list.GetSession(j,out raw)<0)continue;try{var ctl=(IAudioSessionControl2)raw;uint pid;int state;if(ctl.GetProcessId(out pid)>=0&&Official(pid)&&ctl.GetState(out state)>=0&&state==1)mask|=1<<flow;}catch{}finally{Marshal.ReleaseComObject(raw);}}}finally{Marshal.ReleaseComObject(list);}}finally{Marshal.ReleaseComObject(o);}}finally{Marshal.ReleaseComObject(d);}}}finally{Marshal.ReleaseComObject(c);}}}finally{Marshal.ReleaseComObject(en);}}catch{return -1;}return mask;}
}