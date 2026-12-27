using System;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;

[ComImport,Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface RenderClient {
    void Initialize(int mode,uint flags,long duration,long period,IntPtr format,IntPtr session);
    void BufferSize();void Latency();void Padding();void Supported();
    void GetMixFormat(out IntPtr format);
    void DevicePeriod();void Start();void Stop();void Reset();void EventHandle();
    void GetService(ref Guid id,[MarshalAs(UnmanagedType.Interface)]out LoopPackets result);
}
[ComImport,Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface LoopPackets {
    void GetBuffer(out IntPtr data,out uint frames,out uint flags,IntPtr devicePos,IntPtr performancePos);
    void ReleaseBuffer(uint frames);
    void GetNextPacketSize(out uint frames);
}

// Hann window, radix-2 FFT and logarithmically spaced peak bands.
sealed class Spectrum {
    public const int Count=36,Size=4096;
    readonly double[] ring=new double[Size],re=new double[Size],im=new double[Size],window=new double[Size];
    readonly int[] edges=new int[Count+1];
    int cursor;
    public Spectrum(int rate){
        for(int i=0;i<Size;i++)window[i]=.5-.5*Math.Cos(2*Math.PI*i/(Size-1));
        for(int i=0;i<=Count;i++){
            double hz=40*Math.Pow(Math.Min(18000,rate*.48)/40.0,i/(double)Count);
            edges[i]=Math.Max(i==0?1:edges[i-1]+1,(int)Math.Round(hz*Size/rate));
        }
    }
    public void Push(double value){ring[cursor]=double.IsNaN(value)||double.IsInfinity(value)?0:value;cursor=(cursor+1)&(Size-1);}
    public void Analyze(double[] bands){
        for(int i=0,j=0;i<Size;i++){
            re[j]=ring[(cursor+i)&(Size-1)]*window[i];im[j]=0;
            int bit=Size/2;
            while((j&bit)!=0){j^=bit;bit>>=1;}
            j|=bit;
        }
        for(int step=2;step<=Size;step*=2){
            double wr=Math.Cos(2*Math.PI/step),wi=-Math.Sin(2*Math.PI/step);
            for(int offset=0;offset<Size;offset+=step){
                double a=1,b=0;
                for(int i=offset;i<offset+step/2;i++){
                    int j=i+step/2;
                    double x=a*re[j]-b*im[j],y=b*re[j]+a*im[j];
                    re[j]=re[i]-x;im[j]=im[i]-y;re[i]+=x;im[i]+=y;
                    double next=a*wr-b*wi;b=a*wi+b*wr;a=next;
                }
            }
        }
        for(int k=0;k<Count;k++){
            double power=0;
            for(int j=edges[k];j<edges[k+1];j++)power=Math.Max(power,re[j]*re[j]+im[j]*im[j]);
            double db=10*Math.Log10(1e-12+power*16/(Size*Size));
            bands[k]=Math.Max(0,Math.Min(1,(db+70)/65));
        }
    }
}

sealed class OutputSpectrum {
    readonly double[] latest=new double[Spectrum.Count];
    volatile bool stop;
    public volatile string status="Conectando…";
    public void Start(){
        var worker=new Thread(Run){IsBackground=true,Name="Espectro da saída"};
        worker.SetApartmentState(ApartmentState.MTA);worker.Start();
    }
    public void Stop(){stop=true;}
    public void Read(double[] target){lock(latest)Array.Copy(latest,target,latest.Length);}
    void Run(){
        while(!stop){
            try{Listen(false);}
            catch(Exception){
                lock(latest)Array.Clear(latest,0,latest.Length);
                status="Saída indisponível · tentando reconectar";
                for(int i=0;i<50&&!stop;i++)Thread.Sleep(100);
            }
        }
    }
    static void Release(object o){if(o!=null)Marshal.ReleaseComObject(o);}
    public static string Probe(){
        try{return new OutputSpectrum().Listen(true);}catch(Exception e){return "unavailable "+e.HResult.ToString("X");}
    }
    string Listen(bool probe){
        Devices devices=null;Device device=null;RenderClient client=null;LoopPackets packets=null;
        IntPtr fmt=IntPtr.Zero;bool started=false;
        try{
            devices=(Devices)new DeviceEnumerator();devices.GetDefaultAudioEndpoint(0,1,out device);
            string endpoint;device.GetId(out endpoint);
            Guid id=typeof(RenderClient).GUID;object raw;
            ((MeterDevice)device).Activate(ref id,23,IntPtr.Zero,out raw);client=(RenderClient)raw;
            client.GetMixFormat(out fmt);
            int tag=(ushort)Marshal.ReadInt16(fmt),channels=Marshal.ReadInt16(fmt,2),rate=Marshal.ReadInt32(fmt,4);
            int stride=Marshal.ReadInt16(fmt,12),bits=Marshal.ReadInt16(fmt,14);
            if(tag==65534&&Marshal.ReadInt16(fmt,16)>=22)tag=Marshal.ReadInt32(fmt,24);
            if(rate<8000||rate>384000||channels<1||channels>32||stride!=channels*bits/8||
               !(tag==3&&bits==32||tag==1&&(bits==16||bits==24||bits==32)))throw new NotSupportedException();
            if(probe)return rate+"Hz/"+channels+"ch/"+bits+"bit";
            client.Initialize(0,0x20000,1500000,0,fmt,IntPtr.Zero);
            id=typeof(LoopPackets).GUID;client.GetService(ref id,out packets);
            var fft=new Spectrum(rate);var bands=new double[Spectrum.Count];
            byte[] bytes=new byte[0];
            var timer=Stopwatch.StartNew();long check=0,last=0;
            client.Start();started=true;status="Saída padrão   ·   "+(rate/1000.0).ToString("0.#")+" kHz";
            while(!stop){
                Thread.Sleep(36);
                if(timer.ElapsedMilliseconds-check>2000){
                    check=timer.ElapsedMilliseconds;
                    Device current=null;
                    try{
                        devices.GetDefaultAudioEndpoint(0,1,out current);
                        string name;current.GetId(out name);if(endpoint!=name)break;
                    }finally{Release(current);}
                }
                uint count;packets.GetNextPacketSize(out count);bool fresh=false;
                while(count>0&&!stop){
                    IntPtr data;uint frames,flags;
                    packets.GetBuffer(out data,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
                    try{
                        bool silence=(flags&2)!=0||data==IntPtr.Zero;
                        int length=checked((int)frames*stride);
                        if(!silence){
                            if(bytes.Length<length)bytes=new byte[length];
                            Marshal.Copy(data,bytes,0,length);
                        }
                        for(int offset=0;offset<length;offset+=stride){
                            double sum=0;
                            if(!silence)for(int c=0;c<channels;c++){
                                int p=offset+c*(bits/8);
                                sum+=tag==3?BitConverter.ToSingle(bytes,p):bits==16?BitConverter.ToInt16(bytes,p)/32768.0:
                                    bits==24?((bytes[p]<<8)|(bytes[p+1]<<16)|(bytes[p+2]<<24))/2147483648.0:BitConverter.ToInt32(bytes,p)/2147483648.0;
                            }
                            fft.Push(sum/channels);
                        }
                        fresh=true;
                    }finally{packets.ReleaseBuffer(frames);}
                    packets.GetNextPacketSize(out count);
                }
                if(fresh){fft.Analyze(bands);last=timer.ElapsedMilliseconds;}
                else if(timer.ElapsedMilliseconds-last>110)Array.Clear(bands,0,bands.Length);
                lock(latest)Array.Copy(bands,latest,bands.Length);
            }
            return "";
        }finally{
            if(started)try{client.Stop();}catch(Exception){}
            if(fmt!=IntPtr.Zero)Marshal.FreeCoTaskMem(fmt);
            Release(packets);Release(client);Release(device);Release(devices);
        }
    }
}

