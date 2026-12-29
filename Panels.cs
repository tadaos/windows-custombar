using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

partial class Bar {
    readonly Traffic traffic=new Traffic();
    Player player;
    string[] ids={"Cpu","Gpu","Ram","Net"};
    string[] names={"Processador","Placa de vídeo","Memória RAM","Rede · download e upload"};
    string[] colors={"#D7D0CC","#D7D0CC","#D7D0CC","#E9E4E1","#918680"};
    List<double>[] history=Enumerable.Range(0,5).Select(i=>new List<double>()).ToArray();
    Popup panel=new Popup{Placement=PlacementMode.Bottom,VerticalOffset=6,AllowsTransparency=true,StaysOpen=false};
    int chart=-1;
    StackPanel body;
    Canvas graph;
    TextBlock value,description;
    string[] widgets={"Music","CpuBox","GpuBox","RamBox","NetBox","AudioBox","Clock","RgbBox"};
    string[] captions={"Música do navegador","CPU","GPU","RAM","Rede","Áudio","Relógio","Iluminação RGB"};
    string path=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"barra.ini");
    HashSet<string> hidden=new HashSet<string>();
    int tick;
    Button Btn(string name){return (Button)w.FindName(name);}
    static Brush ColorOf(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
    void Layout(){
        foreach(string key in widgets)((FrameworkElement)w.FindName(key)).Visibility=ShowPart(key)?Visibility.Visible:Visibility.Collapsed;
        Btn("Ai").Visibility=ShowPart("Ai")?Visibility.Visible:Visibility.Collapsed;
        bool small=w.Width<1120;
        volume.Width=small?52:88;
        Label("Net").MinWidth=small?0:135;
        ((FrameworkElement)w.FindName("Transport")).Visibility=w.Width<850?Visibility.Collapsed:Visibility.Visible;
    }
    void InitPanels(){
        try{if(File.Exists(path))hidden=new HashSet<string>(File.ReadAllLines(path));}catch(IOException){}
        player=new Player(w);
        Btn("Choose").Click+=delegate{ShowMusic();};
        Btn("RgbBox").Click+=delegate{ShowRgb();};
        Btn("Center").Click+=delegate{Center();};
        panel.PreviewKeyDown+=(sender,args)=>{if(args.Key==System.Windows.Input.Key.Escape){panel.IsOpen=false;args.Handled=true;}};
        Layout();w.SizeChanged+=delegate{Layout();};
        for(int i=0;i<4;i++){
            int index=i;
            Btn(ids[i]+"Box").Click+=delegate{ShowChart(index);};
        }
        Btn("Output").Click+=delegate{ShowOutputs();};
        w.Deactivated+=delegate{panel.IsOpen=false;};
        w.Closing+=delegate{panel.IsOpen=false;};
        panel.Closed+=delegate{chart=-1;refreshPanel=null;};
    }
    TextBlock Line(string text,double size,string color){
        var label=new TextBlock{Text=text,FontSize=size,Foreground=ColorOf(color),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,5)};
        body.Children.Add(label);return label;
    }
    void BeginPanel(Button anchor,string heading){
        panel.IsOpen=false;
        island.IsOpen=false;
        body=new StackPanel{Width=312};
        // Popup text must not inherit the icon font from its anchor.
        System.Windows.Documents.TextElement.SetFontFamily(body,w.FontFamily);
        System.Windows.Documents.TextElement.SetFontSize(body,13);
        panel.PlacementTarget=anchor;
        panel.Child=new Border{Child=body,Background=(Brush)Theme["Flyout"],BorderBrush=(Brush)Theme["Edge"],BorderThickness=new Thickness(1),Padding=new Thickness(18,14,18,14)};
        ((Border)panel.Child).SetResourceReference(Border.BackgroundProperty,"Flyout");
        ((Border)panel.Child).SetResourceReference(Border.BorderBrushProperty,"Edge");
        ((Border)panel.Child).SetResourceReference(Border.CornerRadiusProperty,"Radius8");
        Line(heading,15,"#FAF9F8").FontFamily=Label("Clock").FontFamily;
    }
    void Settings(){
        BeginPanel(Btn("Menu"),"Configurar barra");Appearance();IslandSettings();
        Line("Mostrar na barra",12,"#BDB4AF");
        for(int i=0;i<widgets.Length;i++){
            string key=widgets[i];
            var box=new CheckBox{Style=(Style)w.FindResource(typeof(CheckBox)),Content=captions[i],Foreground=Brushes.White,IsChecked=!hidden.Contains(key),Margin=new Thickness(0,7,0,7)};
            box.Click+=delegate{
                if(box.IsChecked==true)hidden.Remove(key);else hidden.Add(key);
                Layout();tick=0;
                try{File.WriteAllLines(path,hidden);}
                catch(Exception){Line("Não foi possível salvar as opções.",12,"#FFBD90");}
            };
            body.Children.Add(box);
        }
        panel.IsOpen=true;
    }
    void ShowOutputs(int flow=0){
        BeginPanel(flow==0?Btn("Output"):Btn("Center"),flow==0?"Saída de áudio":"Entrada de áudio");
        try{
            foreach(var item in Outputs.List(flow)){
                var b=new Button{HorizontalContentAlignment=HorizontalAlignment.Left,Background=item.Item3?(Brush)Theme["Selected"]:Brushes.Transparent,Content=new TextBlock{Text=(item.Item3?"✓  ":"    ")+item.Item2,TextWrapping=TextWrapping.Wrap},Style=(Style)w.FindResource(typeof(Button)),Margin=new Thickness(0,4,0,0)};
                b.Click+=delegate{
                    try{Outputs.Select(item.Item1);panel.IsOpen=false;}
                    catch(Exception){Line("Use as configurações do Windows para trocar o dispositivo.",12,"#FFBD90");}
                };
                body.Children.Add(b);
            }
        }catch(Exception){Line("Dispositivos indisponíveis",13,"#FFBD90");}
        var more=new Button{Content="Configurações de som",Style=(Style)w.FindResource(typeof(Button)),Margin=new Thickness(0,12,0,0)};
        more.Click+=delegate{panel.IsOpen=false;Launch("ms-settings:sound");};
        body.Children.Add(more);panel.IsOpen=true;
    }
    void ShowChart(int i){
        BeginPanel(Btn(ids[i]+"Box"),names[i]);
        chart=i;
        value=Line("",18,colors[i]); value.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
        graph=new Canvas{Width=312,Height=85,Margin=new Thickness(0,10,0,10),ClipToBounds=true};
        body.Children.Add(graph);
        description=Line("",13,"#E6E1DE");
        Line(i==3?"60 amostras  ·  ↓ destaque   ↑ cinza":"60 amostras  ·  escala de 0 a 100%",11,"#BDB4AF");
        body.Children.Add(ActionButton("\uEBF0","Hardware Dashboard",()=>OpenMonitor(false)));
        Draw();panel.IsOpen=true;
    }
    void Draw(){
        int i=chart;if(i<0)return;
        graph.Children.Clear();
        for(int y=2;y<=82;y+=20)graph.Children.Add(new Line{X2=312,Y1=y,Y2=y,Stroke=ColorOf("#383330")});
        double max=i==3?Math.Max(1,history[3].Concat(history[4]).DefaultIfEmpty().Max()):100;
        for(int k=i;k<=(i==3?4:i);k++){
            var data=history[k];
            var curve=new Polyline{Stroke=k==4?ColorOf(colors[k]):(Brush)Theme["Accent"],StrokeThickness=2};
            for(int j=0;j<data.Count;j++)curve.Points.Add(new Point((60-data.Count+j)*311.0/59,82-80*data[j]/max));
            graph.Children.Add(curve);
        }
        value.Text=Label(ids[i]).Text;
        description.Text=i==1?"VRAM   "+Sensors.Vram+(w.Width<1120?"   ·   "+Sensors.Temp:""):i==2?Sensors.MemoryInfo():i==0?Environment.ProcessorCount+" processadores lógicos":"Pico   "+Traffic.Rate(max);
    }
    void Metrics(){
        if(tick++%2==0 && ShowPart("Music"))player.Poll();
        traffic.Read();Sensors.ReadCard();
        int cpu=Sensors.Cpu(),gpu=Sensors.Gpu(),ram=Sensors.Ram();
        RecordHardware(cpu,gpu,ram);
        Label("Cpu").Text=Percent(cpu);Label("Ram").Text=Percent(ram);
        Label("Gpu").Text=Percent(gpu)+(w.Width>=1120?"   "+Sensors.Temp:"");
        Btn("GpuBox").ToolTip=Sensors.Temp+"   VRAM "+Sensors.Vram;
        Label("Net").Text=traffic.available?"↓ "+Traffic.Rate(traffic.down)+"  ↑ "+Traffic.Rate(traffic.up):"—";
        double[] samples={cpu,gpu,ram,traffic.down,traffic.up};
        for(int i=0;i<5;i++){
            history[i].Add(Math.Max(0,samples[i]));
            if(history[i].Count>60)history[i].RemoveAt(0);
        }
        Draw();
    }
}








