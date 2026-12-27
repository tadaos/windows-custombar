using System;
using System.Runtime.InteropServices;

static partial class Sensors {
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx([In,Out] long[] data);
    static long idle,total;
    public static int Cpu(){
        long i,k,u;
        if(!GetSystemTimes(out i,out k,out u)) return -1;
        long elapsed=k+u-total, rest=i-idle;
        total=k+u; idle=i;
        return elapsed<=0 ? -1 : (int)Math.Round(100.0*(elapsed-rest)/elapsed);
    }
    public static int Ram(){
        long[] info=new long[8]; info[0]=64;
        return GlobalMemoryStatusEx(info) ? (int)(info[0]>>32) : -1;
    }
    const string Nvidia=@"C:\Windows\System32\nvml.dll";
    [DllImport(Nvidia)] static extern int nvmlInit_v2();
    [DllImport(Nvidia)] static extern int nvmlDeviceGetHandleByIndex_v2(uint index,out IntPtr device);
    [DllImport(Nvidia)] static extern int nvmlDeviceGetUtilizationRates(IntPtr device,out Rates result);
    [DllImport(Nvidia)] static extern int nvmlShutdown();
    struct Rates { public uint gpu, memory; }
    static IntPtr device;
    static bool ready;
    public static void Start(){
        Cpu();
        try { ready=nvmlInit_v2()==0;
            if(ready) nvmlDeviceGetHandleByIndex_v2(0,out device);
        } catch(Exception) { device=IntPtr.Zero; }
    }
    public static int Gpu(){
        Rates rates;
        return device!=IntPtr.Zero && nvmlDeviceGetUtilizationRates(device,out rates)==0 ? (int)rates.gpu : -1;
    }
    public static void Stop(){ if(ready) nvmlShutdown(); }
}

[ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class DeviceEnumerator {}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices {
    void EnumAudioEndpoints(int flow,int mask,out DeviceList list);
    void GetDefaultAudioEndpoint(int flow,int role,out Device device);
}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device {
    void Activate(ref Guid id,int context,IntPtr args,[MarshalAs(UnmanagedType.Interface)] out Endpoint volume);
    void OpenPropertyStore(int mode,out Properties props);
    void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
}
[ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Endpoint {
    void Register(); void Unregister(); void Channels(); void SetDb();
    void SetMasterVolumeLevelScalar(float value,ref Guid source);
    void GetDb();
    void GetMasterVolumeLevelScalar(out float value);
    void SetChannelDb(); void SetChannel(); void GetChannelDb(); void GetChannel();
    void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute,ref Guid source);
    void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
}
static class Audio {
    public static bool Access(Action<Endpoint> use,int flow=0){
        Devices list=null; Device device=null; Endpoint endpoint=null;
        try {
            list=(Devices)new DeviceEnumerator();
            list.GetDefaultAudioEndpoint(flow,1,out device);
            Guid id=typeof(Endpoint).GUID;
            device.Activate(ref id,23,IntPtr.Zero,out endpoint);
            use(endpoint);
            return true;
        } catch(COMException) { return false; }
        catch(ArgumentException) { return false; }
        finally {
            if(endpoint!=null) Marshal.ReleaseComObject(endpoint);
            if(device!=null) Marshal.ReleaseComObject(device);
            if(list!=null) Marshal.ReleaseComObject(list);
        }
    }
}



