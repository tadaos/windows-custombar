using System;
using System.Windows;
using System.Windows.Interop;
using System.Runtime.InteropServices;

sealed class AppBar {
    [StructLayout(LayoutKind.Sequential)]
    struct Data {
        public int size;
        public IntPtr hwnd;
        public uint callback, edge;
        public int left,top,right,bottom;
        public IntPtr param;
    }
    const uint New=0, Remove=1, QueryPos=2, SetPos=3, Activate=6, WindowPosChanged=9;
    [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg,ref Data data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int id);
    const int ExStyle=-20, ToolWindow=0x80, AppWindow=0x40000;
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr hwnd,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr hwnd,int index,int value);
    public static bool IsToolWindow(Window w){
        return (GetStyle(new WindowInteropHelper(w).Handle,ExStyle)&(ToolWindow|AppWindow))==ToolWindow;
    }
    readonly uint restart=RegisterWindowMessage("TaskbarCreated");
    readonly Window window;
    readonly HwndSource source;
    Data data;
    public static string State=""; 
    bool registered, busy, fullscreen, closed;
    bool pinned=true;
    public bool Registered { get{return registered;} }
    public bool Pinned {get{return pinned;} set {pinned=value; Refresh();}}
    void Refresh(){window.Topmost=registered && pinned && !fullscreen;}
    public AppBar(Window w){
        window=w;
        source=HwndSource.FromHwnd(new WindowInteropHelper(w).Handle);
        data.size=Marshal.SizeOf(typeof(Data));
        data.hwnd=source.Handle;
        // Keep the app bar out of Alt+Tab without changing focus or mouse behavior.
        SetStyle(data.hwnd,ExStyle,(GetStyle(data.hwnd,ExStyle) | ToolWindow) & ~AppWindow);
        data.callback=RegisterWindowMessage("WindowsCustom.TopBar");
        data.edge=1; // ABE_TOP
        source.AddHook(Message);
        w.Closing+=delegate {closed=true; Unregister();};
        Dock();
    }
    void Unregister(){
        if(!registered)return;
        registered=false;
        SHAppBarMessage(Remove,ref data);
    }
    bool suspended;
    public void Suspend(bool pause){
        suspended=pause;
        if(pause){Unregister();Refresh();}else Dock();
    }
    void Dock(){
        if(busy || closed || suspended)return;
        busy=true;
        try {
            if(!registered) registered=SHAppBarMessage(New,ref data)!=UIntPtr.Zero;
            State=registered?"registered":"new failed";
            if(!registered)return;
            var scale=source.CompositionTarget.TransformToDevice;
            int height=(int)Math.Ceiling(window.Height*scale.M22);
            data.left=data.top=0;
            data.right=GetSystemMetrics(0);
            data.bottom=height;
            if(SHAppBarMessage(QueryPos,ref data)==UIntPtr.Zero){Unregister();return;}
            State="queried"; data.bottom=data.top+height;
            if(SHAppBarMessage(SetPos,ref data)==UIntPtr.Zero){Unregister();return;}
            State="reserved"; window.Left=data.left/scale.M11;
            window.Top=data.top/scale.M22;
            window.Width=(data.right-data.left)/scale.M11;
        } finally {Refresh(); busy=false;}
    }
    IntPtr Message(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(closed || busy)return IntPtr.Zero;
        if(msg==restart){registered=false;fullscreen=false;Dock();}
        else if(msg==0x7e || msg==0x2e0)window.Dispatcher.BeginInvoke(new Action(Dock));
        else if(registered && msg==data.callback){
            if(wp.ToInt64()==1)Dock(); // ABN_POSCHANGED
            if(wp.ToInt64()==2){fullscreen=lp!=IntPtr.Zero; Refresh();}
        } else if(registered && (msg==6 || msg==0x47)){
            var copy=data;
            SHAppBarMessage(msg==6?Activate:WindowPosChanged,ref copy);
        }
        return IntPtr.Zero;
    }
}




