using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;

static class LocalServer
{
    static readonly string[] Names={"MTA Server64.exe","MTA Server.exe"};
    static string Config { get { return Path.Combine(Path.GetDirectoryName(Launcher.Root),"server-exe.txt"); } }
    public static string FileName { get; private set; }
    public static bool Valid(string path)
    {
        return !String.IsNullOrWhiteSpace(path) && Path.IsPathRooted(path) &&
            Names.Contains(Path.GetFileName(path),StringComparer.OrdinalIgnoreCase) && File.Exists(path);
    }

    public static void Load()
    {
        FileName=null;
        if(File.Exists(Config)) {
            // Do not silently start a different installation if a saved one moved.
            FileName=File.ReadAllText(Config).Trim();
            return;
        }
        var bases=new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetEnvironmentVariable("ProgramW6432")};
        foreach(var folder in new[]{"MTA San Andreas 1.6 Custom","MTA San Andreas 1.6"})
            foreach(var name in Names)
                foreach(var root in bases.Where(x=>!String.IsNullOrEmpty(x))) {
                    var path=Path.Combine(root,folder,"server",name);
                    if(Valid(path)) { FileName=path; return; }
                }
    }

    public static void Select(string path)
    {
        if(!Valid(path)) throw new IOException("Escolha MTA Server64.exe ou MTA Server.exe.");
        File.WriteAllText(Config,path);
        FileName=path;
    }

    // QueryFullProcessImageName works from this x86 panel even for Server64.
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights,bool inherit,int pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder path,ref int length);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    public static int Running()
    {
        if(!Valid(FileName)) return 0;
        int result=0;
        foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(FileName))) {
            using(process) {
                var handle=OpenProcess(0x1000,false,process.Id);
                try {
                    var buffer=new StringBuilder(32768);
                    int length=buffer.Capacity;
                    if(handle==IntPtr.Zero || !QueryFullProcessImageName(handle,0,buffer,ref length)) {
                        if(result==0) result=-1;
                    } else if(String.Equals(FileName,buffer.ToString(),StringComparison.OrdinalIgnoreCase)) result=process.Id;
                } finally { if(handle!=IntPtr.Zero) CloseHandle(handle); }
            }
        }
        return result;
    }

    public static ProcessStartInfo Prepare()
    {
        if(!Valid(FileName)) throw new IOException("Escolha o executável do servidor.");
        int pid=Running();
        if(pid!=0) throw new InvalidOperationException(pid>0 ? "Servidor já aberto. PID "+pid :
            "Não foi possível confirmar o caminho de outro servidor aberto.");
        // The server resolves mods and resources relative to its own directory.
        return new ProcessStartInfo(FileName) { WorkingDirectory=Path.GetDirectoryName(FileName),
            UseShellExecute=true,WindowStyle=ProcessWindowStyle.Normal };
    }

    public static int Start()
    {
        // Serialize the final check and start across simultaneous launcher windows.
        using(var guard=new System.Threading.Mutex(false,@"Local\MTA.Dev.LaunchServer")) {
            try { if(!guard.WaitOne(0)) throw new IOException("Outra janela está iniciando o servidor."); }
            catch(System.Threading.AbandonedMutexException) {}
            try {
                using(var p=Process.Start(Prepare())) {
                    if(p==null) throw new IOException("Não foi possível iniciar o servidor.");
                    return p.Id;
                }
            } finally { guard.ReleaseMutex(); }
        }
    }
}
