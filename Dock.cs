using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows.Input;

partial class Bar {
    delegate bool EnumProc(IntPtr h,IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc,IntPtr arg);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int count);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int id);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out RECT r);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,int cmd);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int key,out int value,int bytes);
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr target,IntPtr source,out IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb,ref ThumbProps props);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb,out System.Drawing.Size size);
    struct RECT { public int left,top,right,bottom; }
    struct ThumbProps {public uint flags;public RECT dest,src;public byte opacity;public int visible,client;}
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr wp,IntPtr lp,uint flags,uint ms,out IntPtr result);
    [DllImport("user32.dll",EntryPoint="GetClassLongPtrW")] static extern IntPtr ClassIcon(IntPtr h,int index);
    ImageSource WindowIcon(IntPtr h){
        try{
            IntPtr icon;
            SendMessageTimeout(h,0x7F,new IntPtr(1),IntPtr.Zero,2,25,out icon);
            if(icon==IntPtr.Zero)icon=ClassIcon(h,-14);
            if(icon==IntPtr.Zero)SendMessageTimeout(h,0x7F,IntPtr.Zero,IntPtr.Zero,2,25,out icon);
            if(icon==IntPtr.Zero)return null;
            var img=Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            img.Freeze();return img;
        }catch(Exception){return null;}
    }
    class Running { public IntPtr h;public string title,exe; }
    string signature;
    Window preview;
    IntPtr thumbnail;
    bool dockMenu,folded;
    readonly Dictionary<string,ImageSource> iconCache=new Dictionary<string,ImageSource>();
    readonly Dictionary<int,string> paths=new Dictionary<int,string>();
    List<Running> RunningWindows(){
        var result=new List<Running>();
        var live=new HashSet<int>();
        int self=Process.GetCurrentProcess().Id;
        EnumWindows((h,arg)=>{
            try{
                int id,cloak;GetWindowThreadProcessId(h,out id);
                if(id==self||!IsWindowVisible(h)||(StyleOf(h,ext)&0x80)!=0||GetWindow(h,4)!=IntPtr.Zero)return true;
                var name=new StringBuilder(260);
                if(GetWindowText(h,name,260)==0||name.ToString()=="Program Manager")return true;
                if(DwmGetWindowAttribute(h,14,out cloak,4)==0&&cloak!=0)return true;
                live.Add(id);
                string path="";
                if(!paths.TryGetValue(id,out path)){
                    path="";
                    try{using(var proc=Process.GetProcessById(id))path=proc.MainModule.FileName;}catch(Exception){}
                    if(paths.Count>240)paths.Clear();
                    paths[id]=path;
                }
                result.Add(new Running{h=h,title=name.ToString(),exe=path});
            }catch(Exception){}
            return true;
        },IntPtr.Zero);
        foreach(var gone in paths.Keys.Where(id=>!live.Contains(id)).ToArray())paths.Remove(gone);
        return result;
    }
    void ClosePreview(){
        if(thumbnail!=IntPtr.Zero){DwmUnregisterThumbnail(thumbnail);thumbnail=IntPtr.Zero;}
        if(preview!=null){preview.Close();preview=null;}
    }
    void PreviewWindow(Button b,Running item){
        ClosePreview();
        if(testing||dockMenu)return;
        try{
            var title=Text(item.title,12);title.Margin=new Thickness(9,0,9,0);title.VerticalAlignment=VerticalAlignment.Bottom;title.Height=25;
            preview=new Window{ShowActivated=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Topmost=true,Width=224,Height=155,Background=(Brush)Theme["Surface"],Content=Frame(title)};
            var point=b.TranslatePoint(new Point(b.ActualWidth/2,0),shelf);
            preview.Left=Math.Max(0,Math.Min(w.Width-224,shelf.Left+point.X-112));preview.Top=shelf.Top-164;
            preview.SourceInitialized+=delegate{var id=new WindowInteropHelper(preview).Handle;StyleTo(id,ext,StyleOf(id,ext)|0x08000080);};
            preview.Show();
            if(DwmRegisterThumbnail(new WindowInteropHelper(preview).Handle,item.h,out thumbnail)!=0){ClosePreview();return;}
            System.Drawing.Size size;
            if(DwmQueryThumbnailSourceSize(thumbnail,out size)!=0||size.Width<=0||size.Height<=0){ClosePreview();return;}
            double scale=Math.Min(212.0/size.Width,120.0/size.Height);
            double dpi=PresentationSource.FromVisual(preview).CompositionTarget.TransformToDevice.M11;
            int x=(int)(size.Width*scale/2),y=(int)(size.Height*scale/2);
            var props=new ThumbProps{flags=9,visible=1,dest=new RECT{left=(int)((112-x)*dpi),top=(int)((66-y)*dpi),right=(int)((112+x)*dpi),bottom=(int)((66+y)*dpi)}};
            if(DwmUpdateThumbnailProperties(thumbnail,ref props)!=0)ClosePreview();
        }catch(Exception){ClosePreview();}
    }
    void SwitchTo(Running item){
        ClosePreview();
        if(GetForegroundWindow()==item.h&&!IsIconic(item.h)){ShowWindowAsync(item.h,6);return;}
        if(IsIconic(item.h))ShowWindowAsync(item.h,9);
        SetForegroundWindow(item.h);
    }
    void Favorite(string path,bool add){
        if(add){
            if(opt.Pins.Contains(path))return;
            if(opt.Pins.Count>=10){MessageBox.Show("O dock comporta até 10 favoritos.");return;}
            opt.Pins.Add(path);
        }else opt.Pins.Remove(path);
        SaveDesktop();signature=null;
    }
    Button DockButton(string name,string glyph,Action run,string file="",Running task=null,bool favorite=false){
        var b=new Button{Width=48,Height=48,Style=(Style)w.FindResource(typeof(Button)),ToolTip=task==null?name:null,Padding=new Thickness(0)};
        var grid=new Grid{Width=46,Height=46};
        ImageSource image=null;
        if(file!=""&&!iconCache.TryGetValue(file,out image)){
            try{
                using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(file)){
                    image=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                    image.Freeze();iconCache[file]=image;
                }
            }catch(Exception){}
        }
        if(image==null && task!=null)image=WindowIcon(task.h);
        FrameworkElement content;
        if(image!=null)content=new Image{Source=image,Height=31,Width=31};
        else{
            var symbol=task==null?Text(glyph,25,true):Text(new string(name.Where(char.IsLetterOrDigit).Take(2).ToArray()).ToUpperInvariant(),16);
            symbol.SetResourceReference(TextBlock.ForegroundProperty,"Accent");content=symbol;
        }
        content.HorizontalAlignment=HorizontalAlignment.Center;content.VerticalAlignment=VerticalAlignment.Center;
        var scale=new ScaleTransform();b.Tag=scale;content.RenderTransform=scale;content.RenderTransformOrigin=new Point(.5,.62);grid.Children.Add(content);
        if(task!=null){
            var marker=new Border{Height=2,Width=GetForegroundWindow()==task.h?22:6,VerticalAlignment=VerticalAlignment.Bottom};
            marker.SetResourceReference(Border.BackgroundProperty,"Accent");grid.Children.Add(marker);
        }
        b.Content=grid;b.Click+=delegate{run();};
        var wait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};
        wait.Tick+=delegate{wait.Stop();if(task!=null&&b.IsMouseOver)PreviewWindow(b,task);};
        b.MouseEnter+=delegate{
            FocusDock(b);
            
            if(task!=null)wait.Start();
        };
        b.MouseLeave+=delegate{wait.Stop();ClosePreview();FocusDock(null);};
        if(file!=""){
            var popup=new ContextMenu{Style=(Style)w.FindResource(typeof(ContextMenu))};
            var option=new MenuItem{Header=favorite?"Desafixar":"Fixar no dock"};
            option.Click+=delegate{Favorite(file,!favorite);};popup.Items.Add(option);
            popup.Opened+=delegate{dockMenu=true;ClosePreview();};popup.Closed+=delegate{dockMenu=false;};
            MenuEffect(popup);b.ContextMenu=popup;
        }
        icons.Children.Add(b);return b;
    }
    void RefreshDock(){
        if(signature!=null && (shelf.IsMouseOver||dockMenu))return;
        var running=opt.Windows?RunningWindows():new List<Running>();
        var key=String.Join(",",running.Select(t=>t.h.ToString()+t.title).OrderBy(x=>x))+GetForegroundWindow()+w.Width.ToString();
        if(signature==key)return;
        signature=key;icons.Children.Clear();
        shelf.AllowDrop=true;shelf.Drop-=DropPin;shelf.Drop+=DropPin;
        DockButton("Pesquisar","\uF0D1",Search);
        DockButton("Arquivos","\uED70",()=>Launch("explorer.exe"));
        DockButton("YouTube Music","\uEF83",()=>Launch("https://music.youtube.com/"));
        DockButton("Downloads","\uEC5A",()=>Launch(downloads));
        int capacity=Math.Max(1,(int)((SystemParameters.WorkArea.Width-120)/48)-6);
        foreach(var file in opt.Pins.Take(capacity)){
            var item=running.FirstOrDefault(r=>String.Equals(r.exe,file,StringComparison.OrdinalIgnoreCase));
            if(item!=null)running.Remove(item);
            DockButton(Path.GetFileNameWithoutExtension(file),"\uEAE5",()=>{if(item==null)Launch(file);else SwitchTo(item);},file,item,true);
            capacity--;
        }
        icons.Children.Add(new Border{Height=26,Width=1,Margin=new Thickness(7,0,7,0),Background=(Brush)Theme["Edge"]});
        foreach(var item in running.Take(Math.Min(14,capacity)))DockButton(item.title,"\uF2C8",()=>SwitchTo(item),item.exe,item);
        DockButton("Dock e widgets","\uEC14",DesktopSettings);
        shelf.UpdateLayout();
    }
    void DropPin(object s,DragEventArgs e){
        var files=e.Data.GetData(DataFormats.FileDrop) as string[];
        if(files==null)return;
        foreach(var f in files)if(new[]{".lnk",".exe",".url"}.Contains(Path.GetExtension(f).ToLowerInvariant()))Favorite(f,true);
        e.Handled=true;
    }
    void MoveDock(){
        if(insideVideo){if(shelf.IsVisible)shelf.Hide();return;}
        var area=SystemParameters.WorkArea;
        shelf.Left=area.Left+(area.Width-shelf.ActualWidth)/2;
        var pointer=System.Windows.Forms.Cursor.Position;
        var matrix=PresentationSource.FromVisual(shelf).CompositionTarget.TransformToDevice;
        double x=pointer.X/matrix.M11,y=pointer.Y/matrix.M22;
        bool hover=x>=shelf.Left&&x<=shelf.Left+shelf.ActualWidth&&y>=area.Bottom-(folded?7:shelf.ActualHeight+14)&&y<=area.Bottom;
        IntPtr front=GetForegroundWindow();RECT rect;
        int pid;GetWindowThreadProcessId(front,out pid);
        bool overlap=false,full=false;
        if(pid!=Process.GetCurrentProcess().Id && (StyleOf(front,ext)&0x80)==0 && GetWindowRect(front,out rect)){
            var title=new StringBuilder(128);GetWindowText(front,title,128);
            if(title.Length>0&&title.ToString()!="Program Manager"){
                overlap=rect.bottom/matrix.M22>area.Bottom-shelf.ActualHeight-12 && rect.top/matrix.M22<area.Bottom && rect.left/matrix.M11<shelf.Left+shelf.ActualWidth && rect.right/matrix.M11>shelf.Left;
                full=rect.top<=0&&rect.left<=0&&rect.bottom/matrix.M22>=SystemParameters.PrimaryScreenHeight&&rect.right/matrix.M11>=w.Width;
            }
        }
        if(full&&!dockMenu){ClosePreview();shelf.Hide();return;}
        if(!shelf.IsVisible)shelf.Show();
        bool wasFolded=folded;
        folded=opt.Auto&&overlap&&!hover&&!dockMenu&&!shelf.IsMouseOver;
        if(wasFolded!=folded&&UseGlass)Material(shelf.Content as Border,"GlassDock");
        shelf.Top=area.Bottom-shelf.ActualHeight-9;
        shelf.Opacity=testing?0:folded?0:1;
        shelf.IsHitTestVisible=!folded;
        var handle=new WindowInteropHelper(shelf).Handle;
        int style=StyleOf(handle,ext);
        if(((style&32)!=0)!=folded)StyleTo(handle,ext,folded?style|32:style&~32);
    }
}




