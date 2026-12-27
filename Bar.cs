using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Reflection;
using System.Threading;

partial class Bar {
    Window w;
    Slider volume;
    Button mute;
    bool syncing;
    DispatcherTimer timer=new DispatcherTimer();
    ContextMenu menu=new ContextMenu();
    TextBlock Label(string name){return (TextBlock)w.FindName(name);}
    static string Percent(int x){return x<0 ? "—" : x+"%";}
    void Update(){
        Metrics();
        Label("Clock").Text=DateTime.Now.ToString("HH:mm");
        if(volume.IsMouseCaptureWithin) return;
        syncing=true;
        try {
            bool ok=Audio.Access(e=>{
                float value; bool off;
                e.GetMasterVolumeLevelScalar(out value);
                e.GetMute(out off);
                volume.Value=Math.Round(value*100);
                Label("Level").Text=Percent((int)volume.Value);
                mute.Content=off ? "\uF29E" : "\uF2A2";
            });
            mute.IsEnabled=volume.IsEnabled=ok;
            if(!ok){Label("Level").Text="—"; mute.Content="\uF29E";}
        } finally {syncing=false;}
    }
    void Item(string name,Action action){
        var item=new MenuItem{Header=name};
        item.Click+=delegate{action();};
        menu.Items.Add(item);
    }
    void Position(){
        w.Left=0; w.Top=0; w.Width=SystemParameters.PrimaryScreenWidth;
    }
    Bar(){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Bar.xaml"))
            using(var reader=new System.IO.StreamReader(stream))
            w=(Window)XamlReader.Parse(reader.ReadToEnd().Replace("FONTPATH",new Uri(AppDomain.CurrentDomain.BaseDirectory).AbsoluteUri+"Fonts/"));
        menu.Style=(Style)w.FindResource(typeof(ContextMenu));
        Position();
        
        w.SourceInitialized+=delegate{dock=new AppBar(w);};
        volume=(Slider)w.FindName("Volume");
        mute=(Button)w.FindName("Mute");
        volume.ValueChanged+=delegate{
            if(syncing) return;
            Audio.Access(e=>{
                Guid source=Guid.Empty;
                e.SetMasterVolumeLevelScalar((float)volume.Value/100,ref source);
                Label("Level").Text=Percent((int)volume.Value);
            });
        };
        mute.Click+=delegate{
            Audio.Access(e=>{
                bool off; Guid source=Guid.Empty;
                e.GetMute(out off); e.SetMute(!off,ref source);
            });
            Update();
        };
        var button=(Button)w.FindName("Menu");
        menu.PlacementTarget=button; menu.Placement=PlacementMode.Bottom;
        button.Click+=delegate{menu.IsOpen=true;};
        InitManager();LoadLook();InitPanels();InitExtras();InitAI();InitDesktop();InitScreen();InitFlows();InitTools();InitEffects();InitVisualizer();
        w.Loaded+=delegate{CheckWallpaper();};
        Item("Pesquisar",Search);Item("Monitoramento",()=>OpenMonitor(false));Item("Produtividade",()=>OpenProductivity(0));Item("Desenvolvimento",()=>OpenDev(0));Item("Git",()=>OpenConfig(9));Item("Clipboard",()=>OpenConfig(10));
        Item("Perfis de ambiente",()=>OpenConfig(6));
        Item("Automações",()=>OpenConfig(8));
        Item("Voltar ao padrão",()=>SetManual(0));
        Item("Agentes de IA",()=>OpenConfig(7));
        Item("Central de configurações",()=>OpenConfig(0));
        Item("Organizar janelas",()=>Tile(true));
        Item("Restaurar janelas",Undo);
        Item("Dock e widgets",DesktopSettings);
        Item("Configurar barra",Settings);
        Item("Explorador de Arquivos",()=>Process.Start("explorer.exe"));
        Item("Bloco de Notas",()=>Process.Start("notepad.exe"));
        Item("Gerenciador de Tarefas",()=>Process.Start("taskmgr.exe"));
        menu.Items.Add(new Separator());
        var pin=new MenuItem{Header="Sempre visível",IsCheckable=true,IsChecked=true};
        pin.Click+=delegate{dock.Pinned=pin.IsChecked;};
        menu.Opened+=delegate{pin.IsEnabled=dock.Registered; pin.IsChecked=dock.Registered && dock.Pinned;};
        menu.Items.Add(pin);
        Item("Fechar barra",()=>w.Close());
        w.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){if(panel.IsOpen)panel.IsOpen=false;else island.IsOpen=false;}};
        timer.Interval=TimeSpan.FromSeconds(1);
        timer.Tick+=delegate{ToolsTick();FlowTick();};
        Update();
    }
    static void Log(string message){
        try{
            var file=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"barra.log");
            System.IO.File.AppendAllText(file,DateTime.Now.ToString("s")+" "+message+Environment.NewLine);
        }catch(Exception){}
    }
    void Reveal(){
        if(cinema)SetManual(0);
        if(insideVideo)return;
        w.WindowState=WindowState.Normal;
        if(!w.IsVisible)w.Show();
        if(w.Top<0 || w.Top>=SystemParameters.PrimaryScreenHeight || w.Left>=SystemParameters.PrimaryScreenWidth || w.Left+w.Width<=0)Position();
        w.Activate();
        Log("Barra reativada");
    }
    [STAThread] static void Main(string[] args){
        bool test=args.Length==2 && args[0]=="--test" && (args[1]=="--panels" || args[1]=="--dock" || args[1]=="--island");
        string report=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"diagnostico.log");
        bool first;
        using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,"WindowsCustom.Bar.Show.v2"+(test?"Test":""),out first)){
            if(!first){wake.Set();return;}
            if(!test)Log("Iniciando");
            try{
                Sensors.Start();
                var app=new Application(); InitTheme();
                var bar=new Bar();bar.testing=test;
                if(test){
                    var frame=new DispatcherFrame();
                    var delay=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
                    delay.Tick+=delegate{frame.Continue=false;delay.Stop();};
                    delay.Start();Dispatcher.PushFrame(frame);bar.Update();
                    bar.w.Measure(new Size(bar.w.Width,40));
                    bar.w.Arrange(new Rect(0,0,bar.w.Width,40));
                    string result=bar.player.Status+" outputs="+Outputs.List().Count+" VRAM="+Sensors.Vram+" ";
                    foreach(string name in new[]{"Cpu","Gpu","Ram","Net","Level","Clock"})
                        result+=name+" "+bar.Label(name).Text+" ";
                    if(args[1]=="--island")result+=bar.CheckIsland();
                    if(args.Length>1 && args[1]=="--panels"){
                        bar.w.Opacity=0;bar.w.ShowActivated=false;
                        bar.w.Show();
                        for(int j=0;j<4;j++){bar.ShowChart(j);bar.panel.IsOpen=false;}
                        bar.ShowOutputs();bar.panel.IsOpen=false;
                        bar.Settings();bar.panel.IsOpen=false;
                        bar.BuildFinder();bar.query.Text="12 * (5 + 2)";
                        if(bar.visible[0].title!="84" || Calculate("2 km em m")!="2000 m")throw new Exception("Calculadora");
                        bar.finder.Close();bar.Notice("\uF2A2","Teste","",42);bar.StopIsland();
                        bar.Notice("\uF092","Codex","Teste",task:new AgentRun{name="Codex",folder=@"C:\projetos\teste"});
                        if(!bar.island.IsOpen||!bar.island.IsHitTestVisible)throw new Exception("Aviso interativo");
                        bar.StopIsland();
                        result+=" launcher+island OK";
                        bar.Center();bar.panel.IsOpen=false;
                        bar.Mixer();bar.panel.IsOpen=false;
                        bar.ShowOutputs(1);bar.panel.IsOpen=false;
                        bar.ShowMusic();bar.refreshPanel();bar.panel.IsOpen=false;
                        result+=" player+central OK";
                        bar.usage=AgentUsage.Load();
                        bar.runs=Activity.Read();bar.PaintActivity();
                        foreach(var a in bar.usage)result+=" "+a.name+" runs="+bar.runs.FindAll(x=>x.name==a.name).Count;
                        result+=" busy="+bar.runs.FindAll(x=>x.Busy).Count+" tokens="+bar.runs.FindAll(x=>x.tokens>0).Count;
                        long mark=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+100;
                        var sample=new AgentRun{id="test",ended=mark,outcome="succeeded"};
                        var input=new System.Collections.Generic.List<AgentRun>{sample};
                        if(bar.NewEnds(input).Count!=0)throw new Exception("startup alert");
                        sample.ended++;
                        if(bar.NewEnds(input).Count!=1||bar.NewEnds(input).Count!=0)throw new Exception("alert");
                        result+=" alerts OK";
                        bar.BuildDesktop();
                        result+=" agents="+bar.usage.Count;
                        if(bar.shelf!=null){bar.RefreshDock();bar.MoveDock();result+=" dockTool="+AppBar.IsToolWindow(bar.shelf);}
                        var full=new RECT{left=0,top=0,right=2560,bottom=1440};
                        var normal=new RECT{left=-8,top=32,right=2568,bottom=1400};
                        var other=new RECT{left=2560,top=0,right=5120,bottom=1440};
                        if(!Covers(full,2560,1440)||Covers(normal,2560,1440)||Covers(other,2560,1440))throw new Exception("Geometria");
                        bar.SetVideoMode(true);
                        if(bar.w.IsVisible || (bar.shelf!=null && bar.shelf.IsVisible))throw new Exception("Ocultação");
                        bar.SetVideoMode(false);bar.SetVideoMode(false);
                        if(!bar.w.IsVisible||bar.w.ShowActivated||!AppBar.IsToolWindow(bar.w))throw new Exception("Restauração");
                        result+=" fullscreen OK";
                        bar.Meter();result+=" widgets="+bar.cards.Count;
                        bar.DesktopSettings();bar.panel.IsOpen=false;
                        result+=" "+bar.CheckFlows()+" "+bar.CheckTools();
                        bar.OpenConfig(0);
                        for(int n=0;n<15;n++){bar.Navigate(n);bar.config.UpdateLayout();}
                        result+=" "+bar.CheckGlass()+" "+bar.CheckDev()+" "+bar.CheckProductivity()+" "+bar.TestMonitor();bar.EditFlow(-1);bar.config.UpdateLayout();bar.config.Close();
                        result+=" "+bar.CheckWindows();
                        bar.ClearDesktop();
                        result+=" panels OK";bar.w.Close();
                    }
                    if(args.Length>1 && args[1]=="--dock"){
                        bar.w.Opacity=0; bar.w.ShowActivated=false;
                        result+="before="+System.Windows.Forms.Screen.PrimaryScreen.WorkingArea.Top;
                        bar.w.Show();
                        bar.w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
                        result+=" toolWindow="+AppBar.IsToolWindow(bar.w)+" "+AppBar.State+" pinned="+bar.w.Topmost+" during="+System.Windows.Forms.Screen.PrimaryScreen.WorkingArea.Top;
                        bar.w.Close();
                        result+=" after="+System.Windows.Forms.Screen.PrimaryScreen.WorkingArea.Top;
                    }
                    System.IO.File.WriteAllText(report,result+" menu="+bar.menu.Items.Count);
                    return;
                }
                bar.w.ContentRendered+=delegate{
                    Log("Visível="+bar.w.IsVisible+" posição="+bar.w.Left+","+bar.w.Top+" tamanho="+bar.w.ActualWidth+"x"+bar.w.ActualHeight+" toolWindow="+AppBar.IsToolWindow(bar.w)+" AppBar="+AppBar.State);
                };
                bar.timer.Tick+=delegate{if(wake.WaitOne(0))bar.Reveal();};
                bar.w.Closed+=delegate{bar.timer.Stop();Log("Fechada");};
                bar.timer.Start();
                app.Run(bar.w);
            } catch(Exception error){
                if(test)System.IO.File.WriteAllText(report,error.ToString());
                else {Log(error.ToString()); MessageBox.Show(error.Message,"Erro ao abrir a barra");}
            } finally {Sensors.Stop();}
        }
    }
}

































