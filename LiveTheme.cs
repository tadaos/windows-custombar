using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;
using D=System.Drawing;
using Imaging=System.Drawing.Imaging;

partial class Bar {
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,EnumProc callback,IntPtr arg);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    Color? liveColor;
    TextBlock liveStatus;
    bool sampling;
    DateTime nextSample;
    int previewFrame;
    string liveSource="Aguardando amostra…";
    void DynamicOptions(StackPanel box){
        Switch(box,"Tema dinâmico",cfg.liveTheme,on=>{
            cfg.liveTheme=on;if(on)adaptive=true;
            liveColor=null;nextSample=DateTime.MinValue;liveSource="Aguardando amostra…";
            SaveLook();SaveConfig();Tint(true);Navigate(1);CheckWallpaper();
        });
        liveStatus=Caption("",13,true);box.Children.Add(liveStatus);ShowSource();
    }
    void ShowSource(){
        if(liveStatus!=null)liveStatus.Text=!cfg.liveTheme?"Acompanha as cores da animação a cada 5 segundos.":!adaptive?"Pausado pela cor fixa.":insideVideo||lowPower?"Pausado neste modo.":liveSource;
    }
    static Color? Reduce(D.Image source){
        using(var small=new D.Bitmap(72,48)){
            using(var g=D.Graphics.FromImage(small))g.DrawImage(source,0,0,72,48);
            var bits=small.LockBits(new D.Rectangle(0,0,72,48),Imaging.ImageLockMode.ReadOnly,Imaging.PixelFormat.Format32bppArgb);
            var px=new byte[72*48*4];
            try{Marshal.Copy(bits.Scan0,px,0,px.Length);}finally{small.UnlockBits(bits);}
            var color=Wallpaper.SamplePixels(px);
            return color==Color.FromRgb(211,211,216)?(Color?)null:color;
        }
    }
    static Color? EngineColor(){
        IntPtr target=IntPtr.Zero;
        int width=GetSystemMetrics(0),height=GetSystemMetrics(1);
        if(width<=0||height<=0||(long)width*height>10000000)return null;
        string dir=Path.GetDirectoryName(Wallpaper.Config);
        EnumWindows((parent,arg)=>{
            var cls=new StringBuilder(64);GetClassName(parent,cls,64);
            if(cls.ToString()!="WorkerW"&&cls.ToString()!="Progman")return true;
            EnumChildWindows(parent,(h,state)=>{
                RECT r;
                if(!IsWindowVisible(h)||!GetWindowRect(h,out r)||!Covers(r,width,height)||Math.Abs(r.left)>1||Math.Abs(r.top)>1)return true;
                int pid;GetWindowThreadProcessId(h,out pid);
                try{
                    using(var process=Process.GetProcessById(pid)){
                        string name=process.ProcessName.ToLowerInvariant();
                        if((name=="wallpaper32"||name=="wallpaper64")&&String.Equals(process.MainModule.FileName,Path.Combine(dir,name+".exe"),StringComparison.OrdinalIgnoreCase))target=h;
                    }
                }catch(Exception){}
                return target==IntPtr.Zero;
            },IntPtr.Zero);
            return target==IntPtr.Zero;
        },IntPtr.Zero);
        if(target==IntPtr.Zero||IsHungAppWindow(target))return null;
        using(var bmp=new D.Bitmap(width,height,Imaging.PixelFormat.Format32bppRgb)){
            using(var g=D.Graphics.FromImage(bmp)){
                var dc=g.GetHdc();
                try{if(!PrintWindow(target,dc,2))return null;}finally{g.ReleaseHdc(dc);}
            }
            return Reduce(bmp);
        }
    }
    static Color? AnimatedPreview(string file,int index){
        if(string.IsNullOrEmpty(file)||!file.EndsWith(".gif",StringComparison.OrdinalIgnoreCase)||new FileInfo(file).Length>16000000)return null;
        using(var image=D.Image.FromFile(file)){
            int count=image.GetFrameCount(Imaging.FrameDimension.Time);
            if(count<2)return null;
            image.SelectActiveFrame(Imaging.FrameDimension.Time,(int)((long)index*Math.Max(1,count/12)%count));
            return Reduce(image);
        }
    }
    async void LiveTick(){
        if(((!cfg.liveTheme||!adaptive)&&!RgbWallpaper)||sampling||DateTime.UtcNow<nextSample)return;
        sampling=true;
        var file=lastPreview;int frame=previewFrame++;
        try{
            Color? c=await Task.Run(()=>EngineColor());
            string source="Wallpaper Engine ao vivo";
            if(!c.HasValue){
                c=await Task.Run(()=>AnimatedPreview(file,frame));
                source="Prévia animada · cores aproximadas";
            }
            if(((!cfg.liveTheme||!adaptive)&&!RgbWallpaper)||file!=lastPreview||insideVideo||lowPower||exiting)return;
            liveSource=c.HasValue?source+"    "+c.Value.ToString().Remove(1,2):"Sem quadro disponível · paleta adaptativa";
            if(c.HasValue)rgbSample=c;
            if(cfg.liveTheme&&adaptive&&c!=liveColor){liveColor=c;Tint(true);}
        }catch(Exception){liveSource="Amostra indisponível · paleta adaptativa";liveColor=null;Tint(true);}
        finally{sampling=false;nextSample=DateTime.UtcNow.AddSeconds(5);ShowSource();}
    }
}
