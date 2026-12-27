using System;
using System.Linq;
using System.Windows.Media;

partial class Bar {
    string TestMonitor(){
        int previous=-1;var values=new double[Spectrum.Count];
        foreach(double hz in new double[]{80,1000,8000,0}){
            var spectrum=new Spectrum(48000);
            for(int i=0;i<Spectrum.Size;i++)spectrum.Push(.4*Math.Sin(2*Math.PI*hz*i/48000));
            spectrum.Analyze(values);
            if(hz==0){if(values.Max()!=0)throw new Exception("Spectrum silence");}
            else{
                int band=Array.IndexOf(values,values.Max());
                if(band<=previous||values.Max()<.75||values.Any(v=>double.IsNaN(v)||v>1||v<0))throw new Exception("Spectrum band");
                previous=band;
            }
        }
        bool before=cfg.spectrum;
        try{
            OpenMonitor(false);config.UpdateLayout();
            if(samplesLog.Count==0||samplesLog.Last().values.Length!=8)throw new Exception("Sensors");
            cfg.spectrum=true;OpenMonitor(true);config.UpdateLayout();
            if(monitorBands.Length!=36)throw new Exception("Visualizer");
            ShowMusic();if(playerBands==null||playerBands.Length!=36)throw new Exception("Player spectrum");panel.IsOpen=false;
        }finally{cfg.spectrum=before;}
        return "hardware+FFT+player OK "+Sensors.model+" fan="+Sensors.fan+" W="+Sensors.watts+" MHz="+Sensors.clockMHz+" mix="+OutputSpectrum.Probe();
    }
}
