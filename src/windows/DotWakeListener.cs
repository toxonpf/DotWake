using System;
using System.IO;
using System.ComponentModel;
using System.Runtime.InteropServices;

// Our own application host, using the unmodified private CPython DLL.
internal static class DotWakeListener {
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr LoadLibraryEx(string path, IntPtr reserved, uint flags);
    [DllImport("kernel32.dll", CharSet=CharSet.Ansi, ExactSpelling=true, SetLastError=true)]
    static extern IntPtr GetProcAddress(IntPtr library, string name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int PythonMain(int argc, IntPtr argv);
    static int Main(string[] args) {
        string root=AppDomain.CurrentDomain.BaseDirectory;
        string runtime=Path.Combine(root,@".venv\Scripts");
        string library=Path.Combine(runtime,"python312.dll");
        string python=Path.Combine(runtime,"python.exe");
        string script=Path.Combine(root,"wake_loop.py");
        IntPtr argv=IntPtr.Zero;
        IntPtr[] strings=new IntPtr[args.Length+2];
        try {
            if(!File.Exists(library)||!File.Exists(python)||!File.Exists(script))
                throw new FileNotFoundException("DotWake private runtime is incomplete.");
            Directory.SetCurrentDirectory(root);
            // Search the bundled DLL directory and trusted default directories, never PATH.
            IntPtr dll=LoadLibraryEx(library,IntPtr.Zero,0x00000100|0x00001000);
            if(dll==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
            IntPtr entry=GetProcAddress(dll,"Py_Main");
            if(entry==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
            var main=(PythonMain)Marshal.GetDelegateForFunctionPointer(entry,typeof(PythonMain));
            // Let the official embedded interpreter find its own python312._pth.
            // DotWake still owns the actual process and only runs wake_loop.py.
            argv=Marshal.AllocHGlobal((strings.Length+1)*IntPtr.Size);
            strings[0]=Marshal.StringToHGlobalUni(python);
            strings[1]=Marshal.StringToHGlobalUni(script);
            for(int i=0;i<args.Length;i++)strings[i+2]=Marshal.StringToHGlobalUni(args[i]);
            for(int i=0;i<strings.Length;i++)Marshal.WriteIntPtr(argv,i*IntPtr.Size,strings[i]);
            Marshal.WriteIntPtr(argv,strings.Length*IntPtr.Size,IntPtr.Zero);
            return main(strings.Length,argv);
        }catch(Exception ex){
            Console.Error.WriteLine("DotWake listener: "+ex.Message);
            return 1;
        }finally{
            foreach(var ptr in strings)if(ptr!=IntPtr.Zero)Marshal.FreeHGlobal(ptr);
            if(argv!=IntPtr.Zero)Marshal.FreeHGlobal(argv);
        }
    }
}