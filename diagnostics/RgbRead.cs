// Standalone .NET Framework diagnostic for MAG B560M BAZOOKA. Read only.
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

class RgbRead {
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid id);
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List_SizeW(out int size, ref Guid id, string device, int flags);
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_ListW(ref Guid id, string device, [Out] char[] paths, int size, int flags);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string path, uint access, int share, IntPtr sa, int mode, int flags, IntPtr template);
    [DllImport("hid.dll", SetLastError=true)]
    [return:MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);
    [DllImport("hid.dll")] static extern byte HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, [Out] ushort[] caps);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool DeviceIoControl(SafeFileHandle h, uint code, IntPtr input, int inputSize, [In,Out] byte[] packet, int size, out int received, IntPtr overlapped);

    static void Zone(string name, byte[] p, int i) {
        Console.WriteLine("{0}: effect=0x{1:X2}, stored RGB=#{2:X2}{3:X2}{4:X2}", name,p[i],p[i+1],p[i+2],p[i+3]);
    }
    static int Main() {
        try {
            Guid id; int n;
            HidD_GetHidGuid(out id);
            if(CM_Get_Device_Interface_List_SizeW(out n,ref id,null,0)!=0) throw new Exception("HID list size unavailable");
            var paths=new char[n];
            if(CM_Get_Device_Interface_ListW(ref id,null,paths,n,0)!=0) throw new Exception("HID list unavailable");
            foreach(var path in new string(paths).Split('\0')) {
                if(!path.StartsWith(@"\\?\hid#vid_1462&pid_7d18#",StringComparison.OrdinalIgnoreCase)) continue;
                using(var h=CreateFileW(path,0x80000000u,3,IntPtr.Zero,3,0,IntPtr.Zero)) {
                    if(h.IsInvalid) throw new Win32Exception();
                    IntPtr data;
                    if(!HidD_GetPreparsedData(h,out data)) throw new Win32Exception();
                    var caps=new ushort[32];
                    try {
                        if(HidP_GetCaps(data,caps)!=0x110000) throw new Exception("Invalid HID capabilities");
                    } finally { HidD_FreePreparsedData(data); }
                    Console.WriteLine("1462:7D18 usage={0}/{1} feature={2}",caps[1],caps[0],caps[4]);
                    if(caps[1]!=1 || caps[0]!=0 || caps[4]!=725) throw new Exception("Unexpected HID layout");
                    var p=new byte[caps[4]]; p[0]=0x52;
                    const uint IOCTL_HID_GET_FEATURE=0xB0192;
                    int received;
                    if(!DeviceIoControl(h,IOCTL_HID_GET_FEATURE,IntPtr.Zero,0,p,p.Length,out received,IntPtr.Zero)) throw new Win32Exception();
                    Console.WriteLine("Report 0x52: {0} bytes",received);
                    if(received!=185) throw new Exception("Unexpected report length");
                    if(p[0]!=0x52) throw new Exception("Unexpected report");
                    Zone("JRGB1",p,1);
                    Zone("JRAINBOW1",p,31);
                    return 0;
                }
            }
            throw new Exception("1462:7D18 unavailable");
        } catch(Exception e) {Console.Error.WriteLine(e.Message); return 1;}
    }
}
