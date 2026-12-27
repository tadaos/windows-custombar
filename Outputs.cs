using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

[ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface DeviceList {
    void Count(out uint count);
    void Item(uint i,out Device device);
}
[StructLayout(LayoutKind.Sequential)]
struct Key {public Guid fmt;public uint pid;}
[StructLayout(LayoutKind.Explicit,Size=24)]
struct Variant {
    [FieldOffset(0)] public ushort type;
    [FieldOffset(8)] public IntPtr ptr;
}
[ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Properties {
    void Count();void At();
    void GetValue(ref Key key,out Variant value);
}
[ComImport,Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
class PolicyClient {}
[ComImport,Guid("f8679f50-850a-41cf-9c72-430f290290c8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Policy {
    void Mix(); void Format();void Reset();void SetFormat();void Period();void SetPeriod();
    void Mode();void SetMode();void Property();void SetProperty();
    void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
}
static class Outputs {
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant v);
    static void Free(object o){if(o!=null)Marshal.ReleaseComObject(o);}
    public static void Select(string id){
        var p=(Policy)new PolicyClient();
        try{p.SetDefaultEndpoint(id,0);p.SetDefaultEndpoint(id,1);}
        finally{Free(p);}
    }
    public static List<Tuple<string,string,bool>> List(int flow=0){
        var result=new List<Tuple<string,string,bool>>();
        var devices=(Devices)new DeviceEnumerator();
        DeviceList list=null;Device def=null;
        try{
            string current=null;
            try{devices.GetDefaultAudioEndpoint(flow,1,out def);def.GetId(out current);}catch(COMException){}
            devices.EnumAudioEndpoints(flow,1,out list);
            uint n;list.Count(out n);
            var key=new Key{fmt=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),pid=14};
            for(uint i=0;i<n;i++){
                Device device=null;Properties props=null;Variant v=new Variant();
                try{
                    list.Item(i,out device);
                    string id;device.GetId(out id);
                    device.OpenPropertyStore(0,out props);props.GetValue(ref key,out v);
                    if(v.type==31)result.Add(Tuple.Create(id,Marshal.PtrToStringUni(v.ptr),id==current));
                }catch(COMException){}
                finally{PropVariantClear(ref v);Free(props);Free(device);}
            }
        }finally{Free(def);Free(list);Free(devices);}
        return result;
    }
}


