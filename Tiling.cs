using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Screen=System.Windows.Forms.Screen;

partial class Bar {
    struct XY {public int x,y;}
    [StructLayout(LayoutKind.Sequential)]
    struct Placement {public int size,flags,show;public XY min,max;public RECT normal;}
    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h,ref Placement p);
    [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h,ref Placement p);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int id,ref int value,int size);
    class Original {public Placement position;public int pid;public int? border;}
    Dictionary<IntPtr,Original> originals=new Dictionary<IntPtr,Original>();
    List<IntPtr> sequence=new List<IntPtr>();
    readonly DispatcherTimer tiler=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(850)};
    bool automatic;
    string previousSet="", tileMessage="Nenhuma janela foi movida.";
    string[] layouts={"Principal","Grade","Colunas","Linhas"};
    class Prefs {
        public int mode=0,gap=12,ratio=58,monitor=0,widgetMonitor=0,keys=0;
        public string skip="",accent="";
        public bool border=false,liveTheme=false,glass=false,motion=true,zoom=true;
        public bool spectrum=false;
        public int sensitivity=100;
        public int rgbMode=0,rgbLevel=85,rgbMask=7;
        public int rgbThemeBoost=60,rgbWallpaperBoost=60;
        public string rgbHex="#00EEFF";
        public int transparency=25,zoomAmount=32;
        public List<string> order=new List<string>();
        public Dictionary<string,int[]> positions=new Dictionary<string,int[]>();
    }
    Prefs cfg=new Prefs();
    string cfgPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"central.json");
    static int Clamp(int n,int a,int b){return Math.Max(a,Math.Min(n,b));}
    void Validate(Prefs p){
        p.mode=Clamp(p.mode,0,3);p.gap=Clamp(p.gap,0,48);p.ratio=Clamp(p.ratio,30,70);
        p.monitor=Clamp(p.monitor,0,Screen.AllScreens.Length-1);
        p.widgetMonitor=Clamp(p.widgetMonitor,0,Screen.AllScreens.Length-1);
        p.transparency=Clamp(p.transparency,10,45);p.zoomAmount=Clamp(p.zoomAmount,10,40);
        p.sensitivity=Clamp(p.sensitivity,50,180);
        p.rgbThemeBoost=Clamp(p.rgbThemeBoost,0,100);
        p.rgbWallpaperBoost=Clamp(p.rgbWallpaperBoost,0,100);
        p.rgbMode=Clamp(p.rgbMode,0,2);p.rgbLevel=Clamp(p.rgbLevel,0,100);p.rgbMask&=7;
        if(!System.Text.RegularExpressions.Regex.IsMatch(p.rgbHex??"","^#[0-9a-fA-F]{6}$"))p.rgbHex="#00EEFF";
        p.keys=Clamp(p.keys,0,2);
        if(p.skip==null)p.skip="";
        if(p.order==null)p.order=new List<string>();
        if(p.positions==null)p.positions=new Dictionary<string,int[]>();
        if(!System.Text.RegularExpressions.Regex.IsMatch(p.accent??"","^#[0-9a-fA-F]{6}$"))p.accent="";
    }
    void SaveConfig(){
        if(testing)return;
        try{File.WriteAllText(cfgPath,new JavaScriptSerializer().Serialize(cfg));}
        catch(Exception e){Log(e.Message);Report("Não foi possível salvar central.json.");}
    }
    static Screen[] Displays(){return Screen.AllScreens.OrderByDescending(x=>x.Primary).ThenBy(x=>x.Bounds.Left).ToArray();}
    Screen Display(int index){var all=Displays();return all[index<0||index>=all.Length?0:index];}
    static List<Rectangle> Zones(Rectangle area,int count,int mode,int gap,int ratio){
        var list=new List<Rectangle>();
        if(count<1)return list;
        int x=area.X+gap,y=area.Y+gap,width=area.Width-gap,height=area.Height-gap;
        Action<int,int,int,int> add=(a,b,c,d)=>list.Add(new Rectangle(a,b,c-gap,d-gap));
        if(mode==0 && count>1){
            int split=width*ratio/100;
            add(x,y,split,height);
            for(int i=0;i<count-1;i++){
                int t=height*i/(count-1);
                add(x+split,y+t,width-split,height*(i+1)/(count-1)-t);
            }
        }else{
            int columns=mode==2?count:mode==3?1:(int)Math.Ceiling(Math.Sqrt(count));
            int rows=(count+columns-1)/columns;
            for(int r=0;r<rows;r++){
                int rowCount=Math.Min(columns,count-r*columns);
                for(int c=0;c<rowCount;c++){
                    int l=width*c/rowCount,t=height*r/rows;
                    add(x+l,y+t,width*(c+1)/rowCount-l,height*(r+1)/rows-t);
                }
            }
        }
        return list;
    }
    static string AppName(Running item){
        if(!String.IsNullOrEmpty(item.exe))return Path.GetFileNameWithoutExtension(item.exe);
        int id;GetWindowThreadProcessId(item.h,out id);
        try{using(var proc=System.Diagnostics.Process.GetProcessById(id))return proc.ProcessName;}catch(Exception){return "";}
    }
    List<Running> Eligible(){
        var display=Display(cfg.monitor);
        var excluded=cfg.skip.Split(new[]{',',';','\n'},StringSplitOptions.RemoveEmptyEntries)
            .Select(x=>System.Text.RegularExpressions.Regex.Replace(x.Trim(),@"(?i)\.exe$","")).ToArray();
        var list=RunningWindows().Where(item=>{
            var h=item.h;
            if(IsIconic(h)||IsHungAppWindow(h)||(StyleOf(h,-16)&0x40000)==0||(StyleOf(h,ext)&8)!=0)return false;
            if(Screen.FromHandle(h).DeviceName!=display.DeviceName)return false;
            RECT r;var bounds=display.Bounds;
            if(GetWindowRect(h,out r)){
                RECT frame;if(DwmBounds(h,9,out frame,16)==0)r=frame;
                if(r.left<=bounds.Left&&r.top<=bounds.Top&&r.right>=bounds.Right&&r.bottom>=bounds.Bottom)return false;
            }
            return !excluded.Contains(AppName(item),StringComparer.OrdinalIgnoreCase);
        }).ToList();
        sequence.RemoveAll(h=>!list.Any(t=>t.h==h));
        foreach(var item in list)if(!sequence.Contains(item.h))sequence.Add(item.h);
        return list.OrderBy(t=>sequence.IndexOf(t.h)).ToList();
    }
    bool Same(IntPtr h,Original o){int pid;return GetWindowThreadProcessId(h,out pid)!=0&&pid==o.pid;}
    bool MoveOne(IntPtr h,Rectangle target){
        int pid;GetWindowThreadProcessId(h,out pid);
        if(pid==0 || (testing&&pid!=thisPid))return false;
        Original saved;
        if(!originals.TryGetValue(h,out saved)||!Same(h,saved)){
            Placement p=new Placement{size=Marshal.SizeOf(typeof(Placement))};
            if(!GetWindowPlacement(h,ref p))return false;
            saved=new Original{position=p,pid=pid};
            originals[h]=saved;
        }
        if(IsZoomed(h)){
            var p=saved.position;p.show=4;p.flags=4;
            if(!SetWindowPlacement(h,ref p))return false;
        }
        RECT raw,frame;
        if(GetWindowRect(h,out raw)&&DwmBounds(h,9,out frame,16)==0){
            int left=Clamp(frame.left-raw.left,0,20),right=Clamp(raw.right-frame.right,0,20);
            int top=Clamp(frame.top-raw.top,0,20),bottom=Clamp(raw.bottom-frame.bottom,0,20);
            target=new Rectangle(target.X-left,target.Y-top,target.Width+left+right,target.Height+top+bottom);
        }
        return SetWindowPos(h,IntPtr.Zero,target.X,target.Y,target.Width,target.Height,0x4014);
    }
    void Borders(){
        var fg=GetForegroundWindow();
        var color=((System.Windows.Media.SolidColorBrush)Theme["Accent"]).Color;
        foreach(var pair in originals){
            var o=pair.Value;var h=pair.Key;
            if(!Same(h,o))continue;
            if(cfg.border&&h==fg){
                int old;
                if(!o.border.HasValue&&DwmGetWindowAttribute(h,34,out old,4)==0)o.border=old;
                int rgb=color.R|(color.G<<8)|(color.B<<16);
                if(o.border.HasValue)DwmSetWindowAttribute(h,34,ref rgb,4);
            }else if(o.border.HasValue){
                int old=o.border.Value;DwmSetWindowAttribute(h,34,ref old,4);o.border=null;
            }
        }
    }
    bool UndoOne(IntPtr h){
        Original o=originals[h];
        if(!Same(h,o)){originals.Remove(h);return false;}
        if(o.border.HasValue){int old=o.border.Value;DwmSetWindowAttribute(h,34,ref old,4);}
        var p=o.position;
        if(IsIconic(h))p.show=7;else if(p.show==1)p.show=4;
        p.flags|=4;
        if(!SetWindowPlacement(h,ref p))return false;
        originals.Remove(h);return true;
    }
    void Undo(){
        modeTiled=false;
        automatic=false;
        int n=0;
        foreach(var h in originals.Keys.ToList())if(UndoOne(h))n++;
        previousSet="";sequence.Clear();
        Report(n+" janela(s) restaurada(s). Modo automático desligado.");
    }
    void Report(string s){tileMessage=s;if(feedback!=null)feedback.Text=s;}
    void Tile(bool force){
        if(testing)return;
        if((GetAsyncKeyState(1)&0x8000)!=0&&!force)return;
        var display=Display(cfg.monitor);
        var items=Eligible();
        var area=display.WorkingArea;
        string key=String.Join(",",items.Select(i=>i.h.ToString()))+area+cfg.mode+"|"+cfg.gap+"|"+cfg.ratio;
        if(!force&&previousSet==key)return;
        previousSet=key;
        if(items.Count==0){Report("Nenhuma janela compatível neste monitor.");return;}
        var zones=Zones(area,items.Count,cfg.mode,cfg.gap,cfg.ratio);
        if(zones.Any(z=>z.Width<280||z.Height<170)){
            Report("Pouco espaço. Use Grade ou exclua alguns aplicativos.");return;
        }
        int n=0;
        for(int i=0;i<items.Count;i++)if(MoveOne(items[i].h,zones[i]))n++;
        Borders();
        Report(n+" de "+items.Count+" janelas posicionadas no monitor "+(cfg.monitor+1)+".");
    }
    void Rotate(int direction){
        var list=Eligible();
        if(list.Count<2)return;
        var h=GetForegroundWindow();int i=sequence.IndexOf(h);if(i<0)i=0;
        int j=(i+direction+sequence.Count)%sequence.Count;
        var other=sequence[j];sequence[j]=sequence[i];sequence[i]=other;Tile(true);
    }
    readonly List<int> assigned=new List<int>();
    readonly uint[] shortcuts={0x4A,0x54,0x52,0x25,0x27,0x26,0x28};
    readonly string[] keyNames={"J","T","R","←","→","↑","↓"};
    void BindKeys(){
        if(testing)return;
        var h=new WindowInteropHelper(w).Handle;
        foreach(int id in assigned)UnregisterHotKey(h,id);
        assigned.Clear();
        if(cfg.keys==2)return;
        for(int i=0;i<shortcuts.Length;i++)
            if(RegisterHotKey(h,1680+i,cfg.keys==0?0x4007u:0x400Du,shortcuts[i]))assigned.Add(1680+i);
    }
    void HotAction(int id){
        if(id==0){OpenConfig(0);return;}
        if(id==1)Tile(true);
        if(id==2)Undo();
        if(id==3||id==4)Rotate(id==3?-1:1);
        if(id==5||id==6){cfg.mode=0;cfg.ratio=Clamp(cfg.ratio+(id==5?5:-5),30,70);SaveConfig();Tile(true);}
        if(config!=null&&config.IsVisible&&page==0)Navigate(0);
    }
    void InitManager(){
        try{if(File.Exists(cfgPath))cfg=new JavaScriptSerializer().Deserialize<Prefs>(File.ReadAllText(cfgPath))??new Prefs();Validate(cfg);}catch(Exception){cfg=new Prefs();}
        ApplyOrder();
        w.SourceInitialized+=delegate{
            if(testing)return;
            BindKeys();
            HwndSource.FromHwnd(new WindowInteropHelper(w).Handle).AddHook(ManagerMessage);
            tiler.Tick+=delegate{
                try{if(automatic)Tile(false);if(originals.Count>0)Borders();}
                catch(Exception ex){automatic=false;Log("Mosaico: "+ex.Message);}
            };
            tiler.Start();
        };
        w.Closing+=delegate{
            tiler.Stop();
            foreach(int id in assigned)UnregisterHotKey(new WindowInteropHelper(w).Handle,id);
            if(config!=null)config.Close();
            Undo();
        };
    }
    IntPtr ManagerMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        int id=unchecked((int)wp.ToInt64());
        if(msg==0x312&&assigned.Contains(id)){handled=true;w.Dispatcher.BeginInvoke(new Action(()=>HotAction(id-1680)));}
        return IntPtr.Zero;
    }
}


