using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;

partial class Bar {
    const int ext=-20;
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int StyleOf(IntPtr window,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int StyleTo(IntPtr window,int index,int style);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int cx,int cy,uint flags);
    Window shelf;
    StackPanel icons;
    readonly List<Window> cards=new List<Window>();
    readonly List<Action> paint=new List<Action>();
    readonly DispatcherTimer desktopTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
    int step;
    bool exiting;
    class Options {
        public bool Agents=true,Dock=true,Auto=true,Windows=true,Widgets=true,Clock=true,Calendar=true,Stats=true,Music=true,Disk=true,Tasks=false,Right=true;
        public string City="",Notes="";
        public List<string> Pins=new List<string>();
    }
    Options opt=new Options();
    string deskFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"desktop.json");
    void SaveDesktop(){
        if(testing)return;
        try{File.WriteAllText(deskFile,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(opt));}
        catch(Exception){MessageBox.Show("Não foi possível salvar desktop.json.","Dock e widgets");}
    }
    void InitDesktop(){
        try{if(File.Exists(deskFile))opt=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(deskFile))??new Options();}catch(Exception){}
        if(opt.Pins==null)opt.Pins=new List<string>();
        w.ContentRendered+=delegate{
            if(testing||exiting||desktopTimer.IsEnabled)return;
            w.Dispatcher.BeginInvoke(new Action(()=>{
                if(exiting)return;
                try{BuildDesktop();desktopTimer.Start();}catch(Exception ex){Log("Desktop: "+ex);}
            }));
        };
        desktopTimer.Tick+=delegate{
            try{
                if(step++%10==0){
                    if(shelf!=null)RefreshDock();
                    foreach(var update in paint)update();
                    PlaceCards();
                }
                if(shelf!=null)MoveDock();
                if(levels!=null)Meter();
            }catch(Exception ex){Log("Desktop: "+ex.Message);desktopTimer.Stop();}
        };
        w.Closing+=delegate{exiting=true;desktopTimer.Stop();ClearDesktop();};
    }
    Window Surface(bool dock){
        var win=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowActivated=false,ShowInTaskbar=false,AllowsTransparency=true,Background=Brushes.Transparent,Topmost=dock,FontFamily=w.FontFamily,SizeToContent=SizeToContent.WidthAndHeight,Left=0,Top=0,UseLayoutRounding=true};
        win.SourceInitialized+=delegate{
            var h=new WindowInteropHelper(win).Handle;
            StyleTo(h,ext,(StyleOf(h,ext)&~0x40000)|0x80|0x08000000|(dock?0:0x20));
        };
        win.Loaded+=delegate{Material(win.Content as Border,dock?"GlassDock":"GlassWidget");};
        if(testing)win.Opacity=0;
        return win;
    }
    void ClearDesktop(){
        ClosePreview();dockMenu=false;folded=false;
        if(shelf!=null){shelf.Close();shelf=null;}
        foreach(var win in cards)win.Close();
        paint.Clear();cards.Clear();levels=null;signature=null;
    }
    void BuildDesktop(){
        ClearDesktop();
        if(opt.Dock&&!quiet){
            shelf=Surface(true);icons=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(8,5,8,5)};
            shelf.Content=Frame(icons);
            RefreshDock();shelf.UpdateLayout();
            shelf.Measure(new Size(4096,200));var area=SystemParameters.WorkArea;
            shelf.Left=area.Left+(area.Width-shelf.DesiredSize.Width)/2;shelf.Top=area.Bottom-shelf.DesiredSize.Height-9;
            shelf.Show();shelf.UpdateLayout();MoveDock();
        }
        if(!lowPower&&environment!=5&&(opt.Widgets||environment!=0)){
            BuildCards();
            foreach(var fn in paint)fn();
            PlaceCards();
        }
    }
    void PlaceCards(){
        var area=WidgetArea();
        double y=area.Top+26;
        int column=0;
        foreach(var win in cards){
            int[] xy;
            if(cfg.positions.TryGetValue((string)win.Tag,out xy) && xy!=null && xy.Length==2){
                win.Left=Math.Max(area.Left,Math.Min(area.Right-win.ActualWidth,area.Left+xy[0]));
                win.Top=Math.Max(area.Top,Math.Min(area.Bottom-win.ActualHeight,area.Top+xy[1]));
                SetWindowPos(new WindowInteropHelper(win).Handle,new IntPtr(1),0,0,0,0,0x13);
                continue;
            }
            if(win.WindowState==WindowState.Minimized)win.WindowState=WindowState.Normal;
            win.UpdateLayout();
            if(y+win.ActualHeight>area.Bottom-85){column++;y=area.Top+32;}
            win.Left=opt.Right?Math.Max(area.Left,area.Right-28-win.ActualWidth-column*314):area.Left+28+column*314;
            win.Top=y;y+=win.ActualHeight+12;
            SetWindowPos(new WindowInteropHelper(win).Handle,new IntPtr(1),0,0,0,0,0x13);
        }
    }
    void Choice(string name,bool value,Action<bool> change){
        var box=new CheckBox{Style=(Style)w.FindResource(typeof(CheckBox)),Content=name,Foreground=Brushes.White,IsChecked=value,Margin=new Thickness(0,4,0,4)};
        box.Click+=delegate{change(box.IsChecked==true);SaveDesktop();try{BuildDesktop();}catch(Exception ex){Log("Layout: "+ex.Message);}};
        body.Children.Add(box);
    }
    void DesktopSettings(){
        BeginPanel(Btn("Menu"),"Dock e widgets");
        Choice("Dock inferior",opt.Dock,x=>opt.Dock=x);
        Choice("Recolher sobre janelas",opt.Auto,x=>opt.Auto=x);
        Choice("Exibir janelas abertas",opt.Windows,x=>opt.Windows=x);
        Line("Arraste atalhos para o dock ou use o botão direito em um aplicativo aberto.",12,"#BDB4AF");
        Section("Área de trabalho");
        Choice("Mostrar widgets",opt.Widgets,x=>opt.Widgets=x);
        Choice("Alinhar à direita",opt.Right,x=>opt.Right=x);
        Choice("Relógio e data",opt.Clock,x=>opt.Clock=x);
        Choice("AI agents · cotas disponíveis",opt.Agents,x=>opt.Agents=x);
        Choice("Calendário",opt.Calendar,x=>opt.Calendar=x);
        Choice("Desempenho",opt.Stats,x=>opt.Stats=x);
        Choice("Música e nível de áudio",opt.Music,x=>opt.Music=x);
        Choice("Armazenamento",opt.Disk,x=>opt.Disk=x);
        Choice("Tarefas",opt.Tasks,x=>opt.Tasks=x);
        var actions=Row(2);
        actions.Children.Add(ActionButton("\uEEB9","Tarefas",()=>EditDesktop(false)));
        actions.Children.Add(ActionButton("\uEB9D","Clima",()=>EditDesktop(true)));
        panel.IsOpen=true;
    }
    void EditDesktop(bool city){
        panel.IsOpen=false;
        var dialog=new Window{Owner=w,WindowStartupLocation=WindowStartupLocation.CenterScreen,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Topmost=true,ShowInTaskbar=false,Background=(Brush)Theme["Surface"],Width=420,SizeToContent=SizeToContent.Height,FontFamily=w.FontFamily};
        var box=new StackPanel{Margin=new Thickness(20)};
        box.Children.Add(Text(city?"Previsão do tempo":"Tarefas",18));
        var info=Text(city?"Cidade enviada ao Open-Meteo para consultar o clima. Deixe em branco para desativar.":"Uma tarefa por linha. Use [x] para marcar como feita.",13);
        info.TextWrapping=TextWrapping.Wrap;info.Margin=new Thickness(0,12,0,12);box.Children.Add(info);
        var input=new TextBox{Text=city?opt.City:opt.Notes,MaxLength=city?80:1000,AcceptsReturn=!city,Height=city?34:180,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=(Brush)Theme["Hover"],Foreground=Brushes.White,CaretBrush=Brushes.White,Padding=new Thickness(6),FontSize=14};
        box.Children.Add(input);
        box.Children.Add(ActionButton("\uEB7B","Salvar",()=>{
            if(city){opt.City=input.Text.Trim();forecast="";nextWeather=DateTime.MinValue;}
            else{opt.Notes=input.Text.Trim();opt.Tasks=opt.Notes.Length>0;}
            SaveDesktop();dialog.Close();BuildDesktop();
        }));
        box.Children.Add(ActionButton("\uEB99","Cancelar",()=>dialog.Close()));
        dialog.Content=Frame(box);dialog.Loaded+=delegate{input.Focus();};dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)dialog.Close();};
        dialog.ShowDialog();
    }
}




