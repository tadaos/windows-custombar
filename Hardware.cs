using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Runtime.InteropServices;
using System.Text;

static partial class Sensors {
    [DllImport(Nvidia)] static extern int nvmlDeviceGetFanSpeed(IntPtr device,out uint percent);
    [DllImport(Nvidia)] static extern int nvmlDeviceGetPowerUsage(IntPtr device,out uint mw);
    [DllImport(Nvidia)] static extern int nvmlDeviceGetClockInfo(IntPtr device,int type,out uint mhz);
    [DllImport(Nvidia,CharSet=CharSet.Ansi,ExactSpelling=true)] static extern int nvmlDeviceGetName(IntPtr device,StringBuilder name,uint size);
    public static string model;
    public static double temperature=-1,watts=-1,fan=-1,clockMHz=-1;
    public static void CardDetails(){
        if(device==IntPtr.Zero)return;
        if(model==null){
            var name=new StringBuilder(128);
            try{model=nvmlDeviceGetName(device,name,128)==0?name.ToString():"GPU";}catch(EntryPointNotFoundException){model="GPU";}
        }
        uint n;
        try{watts=nvmlDeviceGetPowerUsage(device,out n)==0?n/1000.0:-1;}catch(EntryPointNotFoundException){}
        try{fan=nvmlDeviceGetFanSpeed(device,out n)==0?(double)n:-1;}catch(EntryPointNotFoundException){}
        try{clockMHz=nvmlDeviceGetClockInfo(device,0,out n)==0?(double)n:-1;}catch(EntryPointNotFoundException){}
    }
}

partial class Bar {
    const int monitorPage=13;
    class Reading {public DateTime time;public double[] values;}
    readonly Queue<Reading> samplesLog=new Queue<Reading>();
    readonly string[] metricNames={"CPU","GPU","RAM","Temperatura da GPU","Potência da GPU","Ventoinha da GPU","Download","Upload"};
    readonly string[] metricUnits={"%","%","%"," °C"," W","%","",""};
    int rangeMinutes=1;
    Action drawHardware;
    void RecordHardware(int cpu,int gpu,int ram){
        Sensors.CardDetails();
        var now=DateTime.UtcNow;
        samplesLog.Enqueue(new Reading{time=now,values=new double[]{cpu,gpu,ram,Sensors.temperature,Sensors.watts,Sensors.fan,traffic.available?traffic.down:-1,traffic.available?traffic.up:-1}});
        while(samplesLog.Count>920||samplesLog.Peek().time<now.AddMinutes(-15))samplesLog.Dequeue();
        if(drawHardware!=null&&config!=null&&config.IsVisible&&config.WindowState!=WindowState.Minimized)drawHardware();
    }
    string Metric(int i,double value){
        if(value<0)return "—";
        return i>=6?Traffic.Rate(value):value.ToString(i==4?"0.0":"0")+metricUnits[i];
    }
    void MonitorPage(){
        var tabs=new WrapPanel{Margin=new Thickness(0,0,0,9)};
        tabs.Children.Add(Flat("Hardware",()=>OpenMonitor(false),!audioTab));
        tabs.Children.Add(Flat("Audio Visualizer",()=>OpenMonitor(true),audioTab));pane.Children.Add(tabs);
        if(audioTab){AudioPage();return;}
        var box=Group(Sensors.model??"Sistema");
        var details=Caption("",13,true);box.Children.Add(details);
        var ranges=new WrapPanel{Margin=new Thickness(0,7,0,0)};
        foreach(int minutes in new[]{1,5,15}){
            int duration=minutes;
            ranges.Children.Add(Flat(duration+" min",()=>{rangeMinutes=duration;Navigate(monitorPage);},rangeMinutes==duration));
        }
        box.Children.Add(ranges);
        var grid=new UniformGrid{Columns=2};pane.Children.Add(grid);
        var graphs=new Canvas[8];var numbers=new TextBlock[8];var peaks=new TextBlock[8];
        for(int i=0;i<graphs.Length;i++){
            var stack=new StackPanel();
            var top=new DockPanel();
            numbers[i]=Caption("",16);numbers[i].SetResourceReference(TextBlock.ForegroundProperty,"Accent");
            DockPanel.SetDock(numbers[i],Dock.Right);top.Children.Add(numbers[i]);top.Children.Add(Caption(metricNames[i],14));
            stack.Children.Add(top);
            var canvas=graphs[i]=new Canvas{Width=304,Height=40,ClipToBounds=true};
            stack.Children.Add(new Viewbox{Child=canvas,Height=36,Stretch=Stretch.Fill,Margin=new Thickness(0,4,0,3)});
            peaks[i]=Caption("",12,true);stack.Children.Add(peaks[i]);
            var card=Frame(stack);card.Padding=new Thickness(14,7,14,7);card.Margin=new Thickness(i%2==0?0:5,0,i%2==0?5:0,10);
            grid.Children.Add(card);
        }
        pane.Children.Add(Caption("Histórico local desta sessão. Leituras indisponíveis aparecem como —. A potência e a ventoinha se referem à placa de vídeo.",12,true));
        drawHardware=()=>{
            var since=DateTime.UtcNow.AddMinutes(-rangeMinutes);
            var data=samplesLog.Where(r=>r.time>=since).ToList();
            details.Text=Environment.ProcessorCount+" processadores lógicos     ·     RAM "+Sensors.MemoryInfo()+
                (Sensors.Vram==""?"":"\nVRAM "+Sensors.Vram)+(Sensors.clockMHz<0?"":"     ·     GPU "+Sensors.clockMHz+" MHz");
            for(int i=0;i<graphs.Length;i++){
                var available=data.Where(r=>r.values[i]>=0).ToList();
                double max=available.Count==0?0:available.Max(r=>r.values[i]);
                numbers[i].Text=data.Count==0?"—":Metric(i,data[data.Count-1].values[i]);
                peaks[i].Text=available.Count==0?"Sem leituras":"Média  "+Metric(i,available.Average(r=>r.values[i]))+"      Pico  "+Metric(i,max);
                var graphArea=graphs[i];graphArea.Children.Clear();
                for(int y=1;y<=39;y+=19)graphArea.Children.Add(new Line{X2=304,Y1=y,Y2=y,Stroke=(Brush)Theme["Edge"],StrokeThickness=.7});
                double ceiling=i==4||i>=6?Math.Max(1,max*1.1):Math.Max(100,max);
                Polyline line=null;
                foreach(var reading in data){
                    if(reading.values[i]<0){line=null;continue;}
                    if(line==null){
                        line=new Polyline{Stroke=(Brush)Theme["Accent"],StrokeThickness=1.65,StrokeLineJoin=PenLineJoin.Round};
                        graphArea.Children.Add(line);
                    }
                    double x=(reading.time-since).TotalMinutes/rangeMinutes*302;
                    double y=38-36*reading.values[i]/ceiling;
                    if(line.Points.Count==0)line.Points.Add(new Point(Math.Max(0,x-2),y));
                    line.Points.Add(new Point(x,y));
                }
            }
        };
        drawHardware();
    }
}

