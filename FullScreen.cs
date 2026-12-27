using System;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;

partial class Bar {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int count);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int DwmBounds(IntPtr h,int key,out RECT bounds,int bytes);
    readonly DispatcherTimer screenTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
    readonly int thisPid=Process.GetCurrentProcess().Id;
    bool insideVideo;
    int clearTicks;

    static bool Covers(RECT r,int width,int height){
        return r.left<=1 && r.top<=1 && r.right>=width-1 && r.bottom>=height-1;
    }
    // 0: ignore, 1: regular application on primary screen, 2: fullscreen.
    int Classify(IntPtr h,int width,int height,bool foreground){
        if(h==IntPtr.Zero||!IsWindowVisible(h)||IsIconic(h))return 0;
        int pid;GetWindowThreadProcessId(h,out pid);
        if(pid==thisPid)return 0;
        RECT r;
        if(!GetWindowRect(h,out r)||r.bottom<=0||r.top>=height||r.left>=width||r.right<=0)return 0;
        if(!foreground && (StyleOf(h,ext)&0x80)!=0)return 0;
        var cls=new StringBuilder(128);GetClassName(h,cls,128);
        switch(cls.ToString()){
            case "Progman":case "WorkerW":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":
            case "Windows.UI.Core.CoreWindow":case "#32768":case "tooltips_class32":return 0;
        }
        int cloaked;
        if(DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0)return 0;
        RECT frame;
        if(DwmBounds(h,9,out frame,16)==0 && frame.right>frame.left && frame.bottom>frame.top)r=frame;
        if(Covers(r,width,height))return 2;
        if(r.right<=1||r.bottom<=1||r.left>=width-1||r.top>=height-1)return 0;
        return 1;
    }
    bool PrimaryFull(){
        int width=GetSystemMetrics(0),height=GetSystemMetrics(1);
        var fg=GetForegroundWindow();
        int state=Classify(fg,width,height,true);
        if(state!=0)return state==2;
        // Focus can be on another display while a video stays fullscreen here.
        EnumWindows((h,arg)=>{
            state=Classify(h,width,height,false);
            return state==0;
        },IntPtr.Zero);
        return state==2;
    }
    void SetVideoMode(bool full){
        if(full)clearTicks=0;
        if(insideVideo==full||exiting)return;
        if(!full && ++clearTicks<2)return;
        insideVideo=full;
        if(full){
            menu.IsOpen=false;panel.IsOpen=false;island.IsOpen=false;
            ClosePreview();
            if(shelf!=null)shelf.Hide();
            w.Hide();
        }else{
            if(cinema)return;
            w.ShowActivated=false;
            w.Show();
            if(shelf!=null)MoveDock();
        }
    }
    void MonitorScreen(){
        if(testing||exiting)return;
        try{SetVideoMode(PrimaryFull());}
        catch(Exception ex){Log("Tela cheia: "+ex.Message);screenTimer.Stop();if(insideVideo){clearTicks=2;SetVideoMode(false);}}
    }
    void InitScreen(){
        screenTimer.Tick+=delegate{MonitorScreen();};
        w.ContentRendered+=delegate{if(!testing&&!screenTimer.IsEnabled&&!exiting)screenTimer.Start();};
        w.Closing+=delegate{screenTimer.Stop();};
    }
}

