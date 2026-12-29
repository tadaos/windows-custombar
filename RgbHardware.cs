using System;
using System.IO;
using System.ComponentModel;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Windows.Media;

// Only JRAINBOW1 on the tested 185-byte MAG B560M controller.
static class CabinetRgb {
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

    [DllImport("hid.dll",SetLastError=true)]
    static extern byte HidD_SetFeature(SafeFileHandle h,byte[] packet,int size);
    static byte[] Read(SafeFileHandle h){
        var p=new byte[725];p[0]=0x52;
        int n;
        if(!DeviceIoControl(h,0xB0192,IntPtr.Zero,0,p,p.Length,out n,IntPtr.Zero))throw new Win32Exception();
        if(n!=185||p[0]!=0x52||p[184]!=0)throw new IOException("Relatório MSI inesperado");
        Array.Resize(ref p,n);return p;
    }
    static void Send(SafeFileHandle h,byte[] p){
        if(p.Length!=185||p[0]!=0x52||p[184]!=0)throw new InvalidDataException();
        if(HidD_SetFeature(h,p,p.Length)==0)throw new Win32Exception();
    }
    internal static byte[] Frame(byte[] old,Color c,bool rainbow){
        var p=(byte[])old.Clone();
        p[31]=(byte)(rainbow?26:1);
        p[39]=(byte)((p[39]&127)|(rainbow?0:128));
        if(!rainbow){
            p[32]=p[36]=c.R;p[33]=p[37]=c.G;p[34]=p[38]=c.B;
        }
        return p;
    }
    public static void Apply(Color color,bool rainbow,bool write){
        Guid id; int n;
        HidD_GetHidGuid(out id);
        if(CM_Get_Device_Interface_List_SizeW(out n,ref id,null,0)!=0) throw new Exception("HID list size unavailable");
        var paths=new char[n];
        if(CM_Get_Device_Interface_ListW(ref id,null,paths,n,0)!=0) throw new Exception("HID list unavailable");
        foreach(var path in new string(paths).Split('\0')) {
            if(!path.StartsWith(@"\\?\hid#vid_1462&pid_7d18#",StringComparison.OrdinalIgnoreCase)) continue;
            using(var h=CreateFileW(path,write?0xC0000000u:0x80000000u,3,IntPtr.Zero,3,0,IntPtr.Zero)) {
                if(h.IsInvalid) throw new Win32Exception();
                IntPtr data;
                if(!HidD_GetPreparsedData(h,out data)) throw new Win32Exception();
                var caps=new ushort[32];
                try {
                    if(HidP_GetCaps(data,caps)!=0x110000) throw new Exception("Invalid HID capabilities");
                } finally { HidD_FreePreparsedData(data); }
                if(caps[1]!=1 || caps[0]!=0 || caps[4]!=725) throw new Exception("Unexpected HID layout");
                var old=Read(h);
                if(!write)return;
                var target=Frame(old,color,rainbow);
                // Only volatile settings. Byte 62 changes on every transfer.
                Send(h,old);
                try{
                    Send(h,target);
                    Thread.Sleep(100);
                    var check=Read(h);
                    for(int i=31;i<42;i++)if(check[i]!=target[i])throw new IOException("JRAINBOW1 não confirmou a cor");
                }catch{Send(h,old);throw;}
                return;
            }
        }
        throw new IOException("Controlador MSI ausente");
    }
}

// OpenRGB SDK v4, localhost only. Resolve controller and mode IDs on each connection.
sealed class LocalRgb : IDisposable {
    const string Ram="HyperX Predator RGB",Gpu="MSI GeForce RTX 4070 Gaming X Trio";
    readonly TcpClient client=new TcpClient();
    BinaryReader input;
    BinaryWriter output;
    public void Dispose(){client.Close();}
    public void Connect(){
        client.ReceiveTimeout=2000;client.SendTimeout=2000;client.NoDelay=true;
        client.Connect(System.Net.IPAddress.Loopback,6742);
        input=new BinaryReader(client.GetStream());output=new BinaryWriter(client.GetStream());
        // v4 carries the brightness limits and current brightness required by MSI GPUs.
        if(BitConverter.ToInt32(Ask(0,40),0)<4)throw new IOException("OpenRGB incompatível");
        Send(0,50,Encoding.ASCII.GetBytes("TadaoBar\0"));
    }
    void Send(int id,int cmd,byte[] data){
        output.Write(0x4247524F);output.Write(id);output.Write(cmd);output.Write(data.Length);output.Write(data);
    }
    static byte[] Take(BinaryReader r,int n){
        if(n<0||n>1048576)throw new InvalidDataException();
        var b=r.ReadBytes(n);if(b.Length!=n)throw new EndOfStreamException();return b;
    }
    byte[] Ask(int id,int cmd){
        Send(id,cmd,cmd==1||cmd==40?BitConverter.GetBytes(4):new byte[0]);
        for(int i=0;i<8;i++){
            if(input.ReadInt32()!=0x4247524F)throw new InvalidDataException();
            int device=input.ReadInt32(),reply=input.ReadInt32();
            byte[] data=Take(input,input.ReadInt32());
            if(device==id&&reply==cmd)return data;
            if(reply==100)throw new IOException("Dispositivos alterados");
        }
        throw new InvalidDataException();
    }
    static string Name(BinaryReader r){return Encoding.UTF8.GetString(Take(r,r.ReadUInt16())).TrimEnd('\0');}
    class Device {
        public int id,count,active;
        public byte[] colors;
        public Dictionary<string,byte[]> modes=new Dictionary<string,byte[]>();
    }
    Device Find(string name){
        int count=BitConverter.ToInt32(Ask(0,0),0);
        if(count<1||count>64)throw new IOException("OpenRGB sem dispositivos");
        for(int id=0;id<count;id++){
            byte[] raw=Ask(id,1);
            using(var r=new BinaryReader(new MemoryStream(raw))){
                if(r.ReadInt32()!=raw.Length)throw new InvalidDataException();
                int type=r.ReadInt32();
                if(Name(r)!=name||type!=(name==Ram?1:2))continue;
                for(int k=0;k<5;k++)Name(r);
                int n=r.ReadUInt16();
                var d=new Device{id=id,active=r.ReadInt32()};
                for(int i=0;i<n;i++){
                    int start=(int)r.BaseStream.Position;
                    string mode=Name(r);
                    Take(r,48);
                    Take(r,4*r.ReadUInt16());
                    int size=(int)r.BaseStream.Position-start;
                    var buf=new byte[size+8];
                    BitConverter.GetBytes(buf.Length).CopyTo(buf,0);
                    BitConverter.GetBytes(i).CopyTo(buf,4);
                    Buffer.BlockCopy(raw,start,buf,8,size);d.modes[mode]=buf;
                }
                int zones=r.ReadUInt16();
                if(zones!=(name==Ram?4:1))throw new IOException("Zonas inesperadas");
                for(int i=0;i<zones;i++){
                    Name(r);Take(r,16);
                    if(r.ReadUInt16()!=0)throw new InvalidDataException();
                    int segments=r.ReadUInt16();
                    for(int j=0;j<segments;j++){Name(r);Take(r,12);}
                }
                d.count=r.ReadUInt16();
                if(d.count!=(name==Ram?20:1))throw new IOException("Quantidade de LEDs inesperada");
                for(int i=0;i<d.count;i++){Name(r);Take(r,4);}
                if(r.ReadUInt16()!=d.count)throw new IOException("Paleta incompleta");
                d.colors=Take(r,4*d.count);
                return d;
            }
        }
        throw new IOException("Dispositivo ausente no OpenRGB");
    }
    public void Apply(bool ram,Color color,bool rainbow,bool write,bool force=false){
        string name=ram?Ram:Gpu;
        var d=Find(name);
        string mode=rainbow?(ram?"Rainbow":"Rainbow Wave"):"Direct";
        byte[] target=d.modes[mode];
        int index=BitConverter.ToInt32(target,4);
        if(ram&&rainbow){
            // Static sets effect brightness, which Rainbow alone can leave at zero.
            var preset=d.modes["Static"];
            if(BitConverter.ToUInt16(preset,preset.Length-6)!=1)throw new InvalidDataException();
            new byte[]{90,160,255,0}.CopyTo(preset,preset.Length-4);
            if(write){Send(d.id,1101,preset);Thread.Sleep(500);}
        }
        if(!ram){
            int fields=10+BitConverter.ToUInt16(target,8);
            int maximum=BitConverter.ToInt32(target,fields+5*4);
            if(maximum!=5)throw new IOException("Brilho da GPU inesperado");
            BitConverter.GetBytes(maximum).CopyTo(target,fields+9*4);
        }
        if(!write)return;
        if(force||rainbow||index!=d.active){
            Send(d.id,1101,target);
            for(int attempt=0;attempt<5;attempt++){
                Thread.Sleep(80);
                var actual=Find(name);
                if(actual.id!=d.id)throw new IOException("Lista de dispositivos alterada");
                if(actual.active==index)break;
                if(attempt==4)throw new IOException("Modo não confirmado");
            }
        }
        if(!rainbow){
            byte[] rgb=new byte[6+d.count*4];
            BitConverter.GetBytes(rgb.Length).CopyTo(rgb,0);
            BitConverter.GetBytes((ushort)d.count).CopyTo(rgb,4);
            for(int i=6;i<rgb.Length;i+=4){rgb[i]=color.R;rgb[i+1]=color.G;rgb[i+2]=color.B;}
            Send(d.id,1050,rgb);
        }
        var result=Find(name);
        if(result.active!=index)throw new IOException("Modo não confirmado");
        if(!rainbow){
            for(int i=0;i<result.colors.Length;i+=4)
                if(result.colors[i]!=color.R||result.colors[i+1]!=color.G||result.colors[i+2]!=color.B)
                    throw new IOException("Cor não confirmada pelo OpenRGB");
        }
    }
}
