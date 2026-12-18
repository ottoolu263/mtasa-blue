using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.ComponentModel;
using System.Reflection;
using Screen = System.Windows.Forms.Screen;
using Rect = System.Drawing.Rectangle;

sealed class Player : INotifyPropertyChanged
{
    public string Id {get;set;}
    public string Name {get;set;}
    public int ProcessId;
    public IntPtr Window;
    public string State {get;set;}
    public string Pid { get { return ProcessId == 0 ? "—" : ProcessId.ToString(); } }
    public string Dir { get { return Path.Combine(Launcher.Root, Id); } }
    public string Ini { get { return Path.Combine(Dir, "profile.ini"); } }
    public string IconPath { get { return Path.Combine(Dir,"icon.ico"); } }
    public System.Windows.Media.ImageSource Icon {get;private set;}
    public void LoadIcon() { Icon=ProfileIcons.Read(uint.Parse(Id),64,IconPath); }
    public event PropertyChangedEventHandler PropertyChanged;
    public void Update() { if (PropertyChanged != null) PropertyChanged(this,new PropertyChangedEventArgs("")); }
}

static class Launcher
{
    internal static string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MTA-Dev","profiles");
    static string Server { get { return Path.Combine(Path.GetDirectoryName(Root), "server.txt"); } }
    static Window ui;
    static ListBox list;
    static Dictionary<string,Player> players = new Dictionary<string,Player>();
    static Dictionary<IntPtr,Rect> undo = new Dictionary<IntPtr,Rect>();
    delegate bool Callback(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback, IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr window,string name);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window,int index);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window,int mode);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,uint msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,int flags);
    [StructLayout(LayoutKind.Sequential)] struct Bounds { public int left,top,right,bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Bounds bounds);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern int GetPrivateProfileString(string section,string key,string fallback,StringBuilder value,int size,string path);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool WritePrivateProfileString(string section,string key,string value,string path);
    [DllImport("DevAudio.dll",CallingConvention=CallingConvention.Cdecl)] static extern int SetGameAudio(int pid,int volume,int mute);

    static T Find<T>(string name) where T:class { return (T)ui.FindName(name); }
    static TextBox Text(string name) { return Find<TextBox>(name); }
    static void Status(string value) { Find<TextBlock>("Status").Text=value; }
    static void Run(Action action) { try { action(); } catch(Exception e) { Status(e.Message); } }
    static void Button(string id, Action action) { Find<Button>(id).Click += delegate { Run(action); }; }
    static Player Selected()
    {
        if(list.SelectedItem==null) throw new Exception("Selecione um perfil.");
        return (Player)list.SelectedItem;
    }
    static string Setting(Player p,string key)
    {
        var buf=new StringBuilder(128);
        GetPrivateProfileString("profile",key,"",buf,buf.Capacity,p.Ini);
        return buf.ToString();
    }
    static string Nick(Player p)
    {
        var pending=Setting(p,"nickname");
        if(pending.Length>0) return pending;
        string file=Path.Combine(p.Dir,"config","coreconfig.xml");
        if(!File.Exists(file)) return "Dev_"+p.Id;
        var settings=new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null };
        using(var reader=XmlReader.Create(file,settings))
            if(reader.ReadToFollowing("nick")) return reader.ReadElementContentAsString();
        return "";
    }
    static void Edit()
    {
        if(list.SelectedItem==null) return;
        var p=Selected();
        Find<Image>("SelectedIcon").Source=p.Icon;
        Find<TextBlock>("Editor").Text="PERFIL "+p.Id+"   /   NOME";
        Text("Label").Text=Setting(p,"name");
        Text("Nick").Text="";
        Text("Nick").Text=Nick(p);
    }
    static bool Busy(Player p)
    {
        try {
            string file=Path.Combine(p.Dir,"instance.lock");
            if(!File.Exists(file)) return false;
            // Query the sharing mode during concurrent starts.
            using(var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite | FileShare.Delete)) return false;
        } catch(IOException) { return true; }
    }
    static void Save()
    {
        var p=Selected();
        string label=Text("Label").Text.Trim(), nick=Text("Nick").Text.Trim();
        if(label.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || label=="." || label==".." || label.Contains("[") || label.Contains("]"))
            throw new Exception("Nome inválido.");
        var changed=nick!=Nick(p);
        if(changed && !Regex.IsMatch(nick,@"\A[a-zA-Z0-9_-]{3,22}\z"))
            throw new Exception("Use de 3 a 22 letras, números, hífen ou sublinhado no nickname.");
        Directory.CreateDirectory(p.Dir);
        using(File.Open(Path.Combine(p.Dir,"instance.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            if(!File.Exists(p.Ini)) File.WriteAllText(p.Ini,"[profile]\r\n",Encoding.Unicode);
            if(!WritePrivateProfileString("profile","name",label,p.Ini) ||
               (changed && !WritePrivateProfileString("profile","nickname",nick,p.Ini)))
                throw new Exception("Não foi possível salvar o perfil.");
        }
        Refresh();
        Status("Perfil "+p.Id+" salvo. As alterações entram em vigor na próxima abertura.");
    }

    static Player Add(int n)
    {
        string id=n.ToString("D2");
        Player p;
        if(!players.TryGetValue(id,out p))
        {
            p=new Player { Id=id, Name="Jogador "+id, State="Disponível" };
            p.LoadIcon();
            players.Add(id,p);
            list.Items.Add(p);
        }
        return p;
    }
    // Check the marker AND the exact per-profile image path before any command.
    static int Owner(Player p, IntPtr hwnd)
    {
        if(hwnd==IntPtr.Zero || GetProp(hwnd,"MTA.Dev.Profile").ToInt32()!=int.Parse(p.Id)) return 0;
        int id;
        GetWindowThreadProcessId(hwnd,out id);
        try {
            using(var proc=Process.GetProcessById(id))
                return String.Equals(proc.MainModule.FileName,Path.Combine(p.Dir,"data","GTA San Andreas","gta_sa.exe"),StringComparison.OrdinalIgnoreCase) ? id : 0;
        } catch(Exception) { return 0; }
    }
    static void Refresh()
    {
        foreach(var dir in Directory.GetDirectories(Root).OrderBy(x=>x.Length).ThenBy(x=>x))
        {
            var id=Path.GetFileName(dir);
            int n;
            if(int.TryParse(id,out n) && n>0 && id.Length<=9 && n.ToString("D2")==id) Add(n);
        }
        var found=new Dictionary<string,IntPtr>();
        EnumWindows(delegate(IntPtr h,IntPtr data) {
            int n=GetProp(h,"MTA.Dev.Profile").ToInt32();
            Player p;
            if(n>0 && players.TryGetValue(n.ToString("D2"),out p) && Owner(p,h)!=0) found[p.Id]=h;
            return true;
        },IntPtr.Zero);
        int active=0;
        foreach(var p in players.Values)
        {
            found.TryGetValue(p.Id,out p.Window);
            p.ProcessId=Owner(p,p.Window);
            if(p.ProcessId!=0) active++;
            else p.Window=IntPtr.Zero;
            string label=Setting(p,"name");
            p.Name=label.Length==0 ? "Jogador "+p.Id : label;
            p.State=p.ProcessId!=0 ? (IsIconic(p.Window) ? "Minimizado" : "Em execução") : (Busy(p) ? "Em uso" : "Disponível");
            p.Update();
        }
        ServerStatus();
        Find<TextBlock>("Summary").Text=active+" em execução   /   "+players.Count+" perfis";
    }
    static void Start(int count)
    {
        var ids=count==0 ? list.SelectedItems.Cast<Player>().Select(p=>p.Id).ToArray() : null;
        if(ids!=null && ids.Length==0) throw new Exception("Selecione os perfis a abrir.");
        if(ids!=null && ids.Any(id=>Busy(players[id]))) throw new Exception("A seleção inclui um perfil em uso.");
        if(ids!=null) count=ids.Length;
        if(count<1) throw new Exception("Informe uma quantidade positiva.");
        if(count>4 && MessageBox.Show(ui,"Abrir "+count+" jogos simultaneamente?","MTA Dev",MessageBoxButton.YesNo)!=MessageBoxResult.Yes) return;
        string uri="";
        if(Find<CheckBox>("Connect").IsChecked==true)
        {
            string host=Text("Host").Text.Trim();
            ushort port;
            if(!Regex.IsMatch(host,@"\A[a-zA-Z0-9.-]+\z") || Uri.CheckHostName(host)==UriHostNameType.Unknown ||
               !ushort.TryParse(Text("Port").Text,out port) || port==0) throw new Exception("Verifique o host IPv4 ou DNS e a porta de 1 a 65535.");
            uri="mtasa://"+host+":"+port;
            File.WriteAllLines(Server,new[]{host,port.ToString()});
        }
        var dir=AppDomain.CurrentDomain.BaseDirectory;
        if(!File.Exists(Path.Combine(dir,"MTA-Dev.ready"))) throw new Exception("A build de desenvolvimento ainda não está pronta.");
        for(int i=0;i<count;i++)
        {
            var args=(ids==null ? "" : "--dev-profile="+ids[i]+" ")+uri;
            using(var proc=Process.Start(new ProcessStartInfo(Path.Combine(dir,"Multi Theft Auto.exe"),args.Trim()) { WorkingDirectory=dir,UseShellExecute=false })) {}
        }
        Status("Aberturas solicitadas — "+count+". Acompanhe os perfis na lista.");
    }
    static Player[] Games(bool all)
    {
        var group=all ? players.Values.AsEnumerable() : list.SelectedItems.Cast<Player>();
        var result=group.Where(p=>p.ProcessId!=0 && Owner(p,p.Window)==p.ProcessId).ToArray();
        if(result.Length==0) throw new Exception("Nenhuma janela de jogo identificada nessa seleção.");
        return result;
    }
    static void Command(int command,bool all)
    {
        foreach(var p in Games(all))
        {
            if(command==0)
            {
                if(!PostMessage(p.Window,16,IntPtr.Zero,IntPtr.Zero)) throw new Exception("O Windows recusou a solicitação de fechamento.");
            }
            else {
                ShowWindowAsync(p.Window,Math.Abs(command));
                if(command<0) SetForegroundWindow(p.Window);
            }
        }
    }
    static void Audio(int volume,int mute,bool solo)
    {
        var selected=Selected();
        if(solo && Owner(selected,selected.Window)==0) throw new Exception("Selecione um jogo aberto.");
        int skipped=0;
        foreach(var p in Games(solo))
            if(SetGameAudio(p.ProcessId,volume,solo ? (p==selected ? 0 : 1) : mute)<=0) skipped++;
        Status(skipped==0 ? "Áudio aplicado." : "Sem sessão de áudio exclusiva para "+skipped+" jogo(s).");
    }

    static Rect Cell(Rect area,int index,int cols,int rows)
    {
        int w=area.Width/cols,h=area.Height/rows;
        return new Rect(area.X+w*(index%cols),area.Y+h*(index/cols),w,h);
    }
    static void Arrange(string mode)
    {
        var games=Games(true).OrderBy(p=>p==list.SelectedItem ? 0 : int.Parse(p.Id)).ToArray();
        var screens=Screen.AllScreens;
        var area=Screen.FromHandle(games[0].Window).WorkingArea;
        if(mode=="Screens" && screens.Length<2) throw new Exception("É necessário um segundo monitor.");
        if(mode=="Grid" && games.Length>4) throw new Exception("A grade 2 × 2 comporta até quatro janelas.");
        var before=new Dictionary<IntPtr,Rect>();
        var target=new Dictionary<IntPtr,Rect>();
        for(int i=0;i<games.Length;i++)
        {
            IntPtr h=games[i].Window;
            Bounds b;
            if(IsIconic(h) || IsZoomed(h) || (GetWindowLong(h,-16)&0xC00000)==0 || !GetWindowRect(h,out b))
                throw new Exception("Use o modo janela com bordas e restaure os jogos antes de organizar.");
            var old=Rect.FromLTRB(b.left,b.top,b.right,b.bottom);
            before[h]=old;
            int total=games.Length;
            Rect cell=area;
            if(mode=="Undo")
            {
                if(!undo.TryGetValue(h,out cell)) throw new Exception("Não há posições salvas para este conjunto.");
                target[h]=cell;
                continue;
            }
            if(mode=="Grid") cell=Cell(area,i,2,2);
            if(mode=="Side") cell=Cell(area,i,total,1);
            if(mode=="Stack") cell=Cell(area,i,1,total);
            if(mode=="Main" && total>1)
            {
                int w=area.Width*3/5;
                cell=i==0 ? new Rect(area.Left,area.Top,w,area.Height) :
                    Cell(new Rect(area.Left+w,area.Top,area.Width-w,area.Height),i-1,1,total-1);
            }
            if(mode=="Screens")
            {
                int screen=i%screens.Length;
                int num=1+(total-1-screen)/screens.Length;
                cell=Cell(screens[screen].WorkingArea,i/screens.Length,num,1);
            }
            if(old.Width>cell.Width || old.Height>cell.Height)
                throw new Exception("A janela "+games[i].Id+" não cabe. Escolha uma resolução menor no jogo ou outro layout.");
            target[h]=new Rect(cell.Left+(cell.Width-old.Width)/2,cell.Top+(cell.Height-old.Height)/2,old.Width,old.Height);
        }
        undo=before;
        foreach(var p in games)
        {
            Rect cell=target[p.Window];
            // SWP_NOSIZE preserves the game's client area and render resolution.
            if(Owner(p,p.Window)!=p.ProcessId || !SetWindowPos(p.Window,IntPtr.Zero,cell.X,cell.Y,0,0,0x4015))
                throw new Exception("Não foi possível mover a janela "+p.Id+".");
        }
        Status("Posições aplicadas sem redimensionar as janelas.");
    }
    static void ServerStatus()
    {
        var label=Find<TextBlock>("ServerLocation");
        string path=LocalServer.FileName;
        bool valid=LocalServer.Valid(path);
        var start=Find<Button>("StartServer");
        int pid=LocalServer.Running();
        label.ToolTip=path;
        label.Text="Selecione o executável do servidor";
        if(valid) {
            var folder=Directory.GetParent(path);
            if(folder!=null && folder.Parent!=null && folder.Name.Equals("server",StringComparison.OrdinalIgnoreCase))
                folder=folder.Parent;
            label.Text=Path.GetFileName(path)+(folder==null ? "" : "   ·   "+folder.Name);
        }
        start.IsEnabled=valid && pid==0;
        start.Content=pid>0 ? "Ativo · PID "+pid : (pid<0 ? "Verificar processo" : "Iniciar servidor");
        start.ToolTip=pid<0 ? "O Windows não permitiu conferir o caminho do processo existente." :
            (pid>0 ? "O servidor já está em execução." : "Abrir o console normal do servidor local");
    }

    static void BrowseServer()
    {
        var dialog=new Microsoft.Win32.OpenFileDialog {
            Title="Selecionar o servidor local", Filter="MTA Server|MTA Server64.exe;MTA Server.exe|Executáveis|*.exe"
        };
        if(LocalServer.Valid(LocalServer.FileName)) dialog.InitialDirectory=Path.GetDirectoryName(LocalServer.FileName);
        if(dialog.ShowDialog(ui)!=true) return;
        LocalServer.Select(dialog.FileName);
        ServerStatus();
        Status("Servidor local salvo. O endereço de conexão dos jogadores continua independente.");
    }

    static void SetIcon(Player p,string source)
    {
        Directory.CreateDirectory(p.Dir);
        using(File.Open(Path.Combine(p.Dir,"instance.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            if(source==null) File.Delete(p.IconPath);
            else ProfileIcons.Import(source,p.IconPath);
        }
        p.LoadIcon();
        p.Update();
        Find<Image>("SelectedIcon").Source=p.Icon;
        Status("Ícone do perfil "+p.Id+" salvo.");
    }

    static void ChangeIcon(bool reset)
    {
        var p=Selected();
        if(Busy(p)) throw new IOException("Feche o perfil "+p.Id+" antes de alterar o ícone.");
        if(reset) { SetIcon(p,null); return; }
        var dialog=new Microsoft.Win32.OpenFileDialog { Title="Ícone do perfil "+p.Id, Filter="Ícone do Windows (*.ico)|*.ico" };
        if(dialog.ShowDialog(ui)==true) SetIcon(p,dialog.FileName);
    }

    static void Init()
    {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Launcher.xaml"))
            ui=(Window)XamlReader.Load(stream);
        Directory.CreateDirectory(Root);
        ui.Height=Math.Min(ui.Height,SystemParameters.WorkArea.Height);
        ui.Icon=ProfileIcons.Read(0,64,null);
        Find<Image>("Logo").Source=ui.Icon;
        LocalServer.Load();
        Button("BrowseServer",BrowseServer);
        Button("StartServer",delegate {
            int pid=LocalServer.Start();
            ServerStatus();
            Status("Servidor iniciado em console próprio. PID "+pid+".");
        });
        Button("ChooseIcon",()=>ChangeIcon(false));
        Button("DefaultIcon",()=>ChangeIcon(true));
        if(File.Exists(Server)) {
            var address=File.ReadAllLines(Server);
            if(address.Length==2) { Text("Host").Text=address[0]; Text("Port").Text=address[1]; }
        }
        list=Find<ListBox>("Players");
        list.SelectionChanged+=delegate { Run(Edit); };
        for(int i=1;i<=4;i++) Add(i);
        Refresh();
        list.SelectedIndex=0;
        int count=0;
        foreach(string name in new[]{"One","Two","Three","Four"}) {
            int number=++count;
            Button(name,()=>Start(number));
        }
        Button("Start",()=>{int n; if(!int.TryParse(Text("Count").Text,out n) || n<=0) throw new Exception("Informe uma quantidade positiva."); Start(n);});
        Button("Open",()=>Start(0));
        Button("New",delegate {
            int next=1;
            while(players.ContainsKey(next.ToString("D2"))) next++;
            Player p=Add(next);
            Directory.CreateDirectory(p.Dir);
            list.SelectedItem=p;
            list.ScrollIntoView(p);
            Text("Label").Focus();
        });
        Button("Save",Save);
        foreach(string key in new[]{"Profile","Config","Logs"}) {
            var folder=key=="Profile" ? "" : key.ToLowerInvariant();
            Button(key,delegate {
                string path=Path.Combine(Selected().Dir,folder);
                Directory.CreateDirectory(path);
                Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
            });
        }
        Button("Front",()=>Command(-9,false));
        Button("Min",()=>Command(6,false));
        Button("Restore",()=>Command(9,false));
        Button("Close",()=>Command(0,false));
        Button("CloseAll",()=>Command(0,true));
        Button("Mute",()=>Audio(-1,1,false));
        Button("Unmute",()=>Audio(-1,0,false));
        Button("Solo",()=>Audio(-1,0,true));
        Button("SetLevel",()=>Audio((int)Find<Slider>("Level").Value,-1,false));
        foreach(string key in new[]{"Main","Stack","Grid","Side","Screens","Undo"}) {
            var layout=key;
            Button(key,()=>Arrange(layout));
        }
    }
    static string Pixels(System.Windows.Media.ImageSource source)
    {
        var bmp=(System.Windows.Media.Imaging.BitmapSource)source;
        int stride=bmp.PixelWidth*4;
        var pixels=new byte[bmp.PixelHeight*stride];
        bmp.CopyPixels(pixels,stride,0);
        return Convert.ToBase64String(pixels);
    }

    static void VerifyIcons()
    {
        var p=Selected();
        string before=Pixels(p.Icon);
        if(players.Values.Select(item=>Pixels(item.Icon)).Distinct().Count()!=4 || before==Pixels(ui.Icon))
            throw new Exception("Os ícones não são distintos.");
        SetIcon(p,Path.Combine(Environment.CurrentDirectory,"Launcher.ico"));
        if(!File.Exists(p.IconPath) || before==Pixels(p.Icon)) throw new Exception("Falha ao trocar ícone.");
        string bad=Path.Combine(Root,"invalid.ico");
        File.WriteAllText(bad,"invalid");
        try { SetIcon(p,bad); throw new Exception("Ícone inválido aceito."); }
        catch(IOException) {}
        p.LoadIcon();
        if(before==Pixels(p.Icon)) throw new Exception("Ícone anterior perdido.");
        SetIcon(p,null);
        if(File.Exists(p.IconPath) || Pixels(p.Icon)!=before) throw new Exception("Falha ao restaurar ícone.");
    }

    [STAThread]
    static int Main(string[] args)
    {
        bool check=args.Length==1 && args[0]=="--test-ui";
        try {
            if(check) Root=Path.Combine(Environment.CurrentDirectory,"UITest-"+Guid.NewGuid(),"profiles");
            Init();
            if(check) {
                VerifyIcons();
                Text("Label").Text="Secundário";
                Text("Nick").Text="Dev_Teste";
                Save();
                if(Setting(Selected(),"name")!="Secundário" || Nick(Selected())!="Dev_Teste" || Nick(players["02"])!="Dev_02")
                    throw new Exception("Falha na gravação do perfil.");
                if(players.Values.Any(p=>p.ProcessId!=0)) throw new Exception("Processo não gerenciado detectado.");
                var content=(FrameworkElement)ui.Content;
                ui.Content=null;
                var surface=new Border { Background=ui.Background, Resources=ui.Resources, Child=content };
                TextElement.SetForeground(surface,ui.Foreground);
                TextElement.SetFontFamily(surface,ui.FontFamily);
                TextElement.SetFontSize(surface,ui.FontSize);
                surface.Measure(new Size(930,750));
                surface.Arrange(new System.Windows.Rect(0,0,930,750));
                surface.UpdateLayout();
                var image=new System.Windows.Media.Imaging.RenderTargetBitmap(930,750,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                image.Render(surface);
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
                using(var file=File.Create("Launcher.png")) encoder.Save(file);
                return 0;
            }
            var timer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(2) };
            timer.Tick+=delegate { Run(Refresh); };
            timer.Start();
            ui.ShowDialog();
            return 0;
        } catch(Exception e) {
            if(check) File.WriteAllText("Launcher-error.txt",e.ToString());
            else MessageBox.Show(e.Message,"MTA Dev Launcher");
            return 1;
        }
    }
}
