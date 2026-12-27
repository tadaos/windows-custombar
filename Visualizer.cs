using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

partial class Bar {
    bool audioTab;
    OutputSpectrum outputSpectrum;
    Border[] playerBands,monitorBands;
    TextBlock monitorStatus;
    readonly double[] rawBands=new double[Spectrum.Count],smoothBands=new double[Spectrum.Count];
    readonly DispatcherTimer visualTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
    void OpenMonitor(bool sound){audioTab=sound;OpenConfig(monitorPage);}
    Border[] AddBands(Panel parent,double height){
        var strip=new UniformGrid{Rows=1,Height=height,Margin=new Thickness(0,8,0,8)};
        var bars=new Border[Spectrum.Count];
        for(int i=0;i<bars.Length;i++){
            var bar=bars[i]=new Border{Margin=new Thickness(1,0,1,0),RenderTransformOrigin=new Point(.5,1),RenderTransform=new ScaleTransform(1,2/height)};
            bar.SetResourceReference(Border.BackgroundProperty,"Accent");strip.Children.Add(bar);
        }
        parent.Children.Add(strip);return bars;
    }
    void AudioPage(){
        var box=Group("Espectro de áudio");
        Switch(box,"Ativar no player e no widget de música",cfg.spectrum,SetSpectrum);
        box.Children.Add(Caption("Analisa o som de todos os apps na saída padrão, incluindo o YouTube Music. O áudio é processado em memória, sem usar o microfone ou salvar gravações.",13,true));
        if(cfg.spectrum){
            var live=Group("36 bandas   ·   Graves, médios e agudos");
            monitorBands=AddBands(live,112);
            var labels=new UniformGrid{Rows=1};
            foreach(string name in new[]{"Graves","Médios","Agudos"}){
                var t=Caption(name,12,true);t.TextAlignment=name=="Graves"?TextAlignment.Left:name=="Médios"?TextAlignment.Center:TextAlignment.Right;labels.Children.Add(t);
            }
            live.Children.Add(labels);
            Range(live,"Sensibilidade",50,180,cfg.sensitivity,"%",v=>cfg.sensitivity=v);
            monitorStatus=Caption("Aguardando saída…",13,true);live.Children.Add(monitorStatus);
        }else box.Children.Add(Caption("Desativado. O widget mantém o histórico de volume.",13,true));
        box.Children.Add(Strip(Flat("Configurações de som",()=>Launch("ms-settings:sound")),Flat("Widgets",()=>Navigate(4))));
    }
    void SetSpectrum(bool on){
        cfg.spectrum=on;SaveConfig();
        if(page==monitorPage&&config!=null&&config.IsVisible&&audioTab)Navigate(monitorPage);
        SyncSpectrum();
    }
    void InitVisualizer(){
        panel.Closed+=delegate{playerBands=null;};
        visualTimer.Tick+=delegate{SyncSpectrum();};
        w.Closed+=delegate{StopSpectrum();};
    }
    void StopSpectrum(){
        visualTimer.Stop();
        if(outputSpectrum!=null){outputSpectrum.Stop();outputSpectrum=null;}
        Array.Clear(smoothBands,0,smoothBands.Length);
        if(levels!=null)foreach(var bar in levels)bar.Height=2;
    }
    void SyncSpectrum(){
        if(testing||exiting)return;
        bool monitor=monitorBands!=null&&config!=null&&config.IsVisible&&config.WindowState!=WindowState.Minimized;
        if(!cfg.spectrum||lowPower||insideVideo||(!monitor&&levels==null&&playerBands==null)){
            if(outputSpectrum!=null)StopSpectrum();
            if(monitorStatus!=null)monitorStatus.Text="Pausado";
            return;
        }
        if(outputSpectrum==null){
            outputSpectrum=new OutputSpectrum();outputSpectrum.Start();visualTimer.Start();
        }
        if(monitor&&monitorStatus.Text!=outputSpectrum.status)monitorStatus.Text=outputSpectrum.status;
        outputSpectrum.Read(rawBands);
        for(int i=0;i<rawBands.Length;i++){
            double target=Math.Min(1,rawBands[i]*cfg.sensitivity/100.0);
            double v=smoothBands[i]+(target-smoothBands[i])*(target>smoothBands[i]?.72:.22);
            smoothBands[i]=v<.002?0:v;
            if(levels!=null)levels[i].Height=2+smoothBands[i]*22;
            if(playerBands!=null)((ScaleTransform)playerBands[i].RenderTransform).ScaleY=.05+smoothBands[i]*.95;
            if(monitor)((ScaleTransform)monitorBands[i].RenderTransform).ScaleY=.02+smoothBands[i]*.98;
        }
    }
}

