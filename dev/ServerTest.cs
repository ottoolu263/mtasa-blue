using System;
using System.IO;
using System.Diagnostics;
using System.Threading;

#if SERVER_STUB
// This stand-in has no network, console or UI. It only reports its working directory.
static class Stub
{
    static int Main()
    {
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        File.WriteAllText(Path.Combine(dir,"cwd.txt"),Environment.CurrentDirectory);
        for(int i=0;i<150 && !File.Exists(Path.Combine(dir,"finish"));i++) Thread.Sleep(100);
        return 0;
    }
}
#else
static class Launcher
{
    public static string Root;
    static int Main(string[] args)
    {
        string dir=Path.GetFullPath(args[0]);
        Root=Path.Combine(dir,"profiles");
        Directory.CreateDirectory(Root);
        string stub=Path.Combine(dir,"MTA Server64.exe");
        LocalServer.Select(stub);
        LocalServer.Load();
        if(LocalServer.FileName!=stub || LocalServer.Valid(Path.Combine(dir,"Test.exe"))) return 1;
        var info=LocalServer.Prepare();
        if(info.FileName!=stub || info.WorkingDirectory!=dir || info.Arguments.Length!=0) return 2;
        int pid=LocalServer.Start();
        using(var p=Process.GetProcessById(pid)) {
            try {
                string cwd=Path.Combine(dir,"cwd.txt");
                for(int i=0;i<100 && !File.Exists(cwd);i++) Thread.Sleep(50);
                if(LocalServer.Running()!=pid) return 3;
                try { LocalServer.Prepare(); return 4; }
                catch(InvalidOperationException) {}
            } finally {
                File.WriteAllText(Path.Combine(dir,"finish"),"");
                if(!p.WaitForExit(10000)) throw new TimeoutException();
            }
        }
        if(File.ReadAllText(Path.Combine(dir,"cwd.txt"))!=dir) return 5;
        if(LocalServer.Running()!=0) return 6;
        Console.WriteLine("Servidor simulado x64 iniciado, pasta correta, segunda abertura recusada e saída detectada.");
        return 0;
    }
}
#endif
