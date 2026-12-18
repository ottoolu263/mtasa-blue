using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

static class ProfileIcons
{
    [DllImport("DevAudio.dll", CharSet=CharSet.Unicode, ExactSpelling=true, CallingConvention=CallingConvention.Cdecl)]
    static extern IntPtr CreateProfileIcon(uint id, int size, string file);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern IntPtr LoadImage(IntPtr instance,string file,uint type,int width,int height,uint flags);

    public static BitmapSource Read(uint id, int size, string file)
    {
        var h=CreateProfileIcon(id,size,file);
        if(h==IntPtr.Zero) throw new IOException("Não foi possível gerar o ícone.");
        try {
            var image=Imaging.CreateBitmapSourceFromHIcon(h,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        } finally { DestroyIcon(h); }
    }

    // Validate a private copy before replacing the icon in use. Windows loads
    // this same ICO at small and large sizes when the profile starts.
    public static void Import(string source,string target)
    {
        var info=new FileInfo(source);
        if(info.Length>4194304 || !String.Equals(info.Extension,".ico",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Selecione um arquivo .ico de até 4 MB.");
        string temp=target+"."+Guid.NewGuid()+".ico";
        try {
            File.Copy(source,temp);
            foreach(int size in new[]{16,32,64}) {
                var h=LoadImage(IntPtr.Zero,temp,1,size,size,0x10);
                if(h==IntPtr.Zero) throw new IOException("O Windows não conseguiu abrir esse ícone.");
                DestroyIcon(h);
            }
            if(File.Exists(target)) File.Replace(temp,target,null);
            else File.Move(temp,target);
        } finally { File.Delete(temp); }
    }
#if ICON_BUILD
    // Embed a multi-resolution icon so Explorer and WPF use the same mark.
    [STAThread]
    static void Main(string[] args)
    {
        int[] sizes={16,20,24,32,40,48,64,128,256};
        using(var output=new BinaryWriter(File.Create(args[0]))) {
            output.Write((ushort)0);
            output.Write((ushort)1);
            output.Write((ushort)sizes.Length);
            int offset=6+16*sizes.Length;
            foreach(int size in sizes) {
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(Read(0,size,null)));
                using(var stream=new MemoryStream()) {
                    png.Save(stream);
                    output.Write((byte)(size%256));
                    output.Write((byte)(size%256));
                    output.Write((ushort)0);
                    output.Write((ushort)1);
                    output.Write((ushort)32);
                    output.Write((int)stream.Length);
                    output.Write(offset);
                    long next=output.BaseStream.Position;
                    output.BaseStream.Position=offset;
                    output.Write(stream.ToArray());
                    offset+=(int)stream.Length;
                    output.BaseStream.Position=next;
                }
            }
        }
    }
#endif
}
