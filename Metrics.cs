using System;
using System.Runtime.InteropServices;
using System.Net.NetworkInformation;
using System.Collections.Generic;
using System.Diagnostics;

static partial class Sensors {
    struct Memory {public ulong total,free,used;}
    [DllImport(Nvidia)] static extern int nvmlDeviceGetTemperature(IntPtr device,int sensor,out uint degrees);
    [DllImport(Nvidia)] static extern int nvmlDeviceGetMemoryInfo(IntPtr device,out Memory memory);
    public static string Temp="",Vram="";
    public static void ReadCard(){
        Temp=Vram="";temperature=-1;
        if(device==IntPtr.Zero)return;
        uint t; Memory m;
        if(nvmlDeviceGetTemperature(device,0,out t)==0){temperature=t;Temp=t+" °C";}
        if(nvmlDeviceGetMemoryInfo(device,out m)==0)Vram=String.Format("{0:0.0} / {1:0.0} GiB",m.used/1073741824.0,m.total/1073741824.0);
    }
    public static string MemoryInfo(){
        long[] info=new long[8];info[0]=64;
        return GlobalMemoryStatusEx(info)?String.Format("{0:0.0} GiB livres de {1:0.0} GiB",info[2]/1073741824.0,info[1]/1073741824.0):"";
    }
}
class Traffic {
    Dictionary<string,long[]> last=new Dictionary<string,long[]>();
    Stopwatch watch=Stopwatch.StartNew();
    public double down,up;
    public bool available;
    public void Read(){
        var next=new Dictionary<string,long[]>();
        double seconds=Math.Max(0.001,watch.Elapsed.TotalSeconds);
        watch.Restart();
        down=up=0;available=false;
        try{
            foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){
                if(n.OperationalStatus!=OperationalStatus.Up || (n.NetworkInterfaceType!=NetworkInterfaceType.Ethernet && n.NetworkInterfaceType!=NetworkInterfaceType.Wireless80211) || n.Description.IndexOf("virtual",StringComparison.OrdinalIgnoreCase)>=0)continue;
                try{
                    var s=n.GetIPStatistics();
                    long[] old;
                    if(last.TryGetValue(n.Id,out old)){
                        down+=Math.Max(0,s.BytesReceived-old[0])/seconds;
                        up+=Math.Max(0,s.BytesSent-old[1])/seconds;
                        available=true;
                    }
                    next[n.Id]=new long[]{s.BytesReceived,s.BytesSent};
                }catch(NetworkInformationException){}
            }
        }catch(NetworkInformationException){}
        last=next;
    }
    public static string Rate(double b){
        return b>=1000000?(b/1000000).ToString("0.0")+" MB/s":(b/1000).ToString("0")+" KB/s";
    }
}
