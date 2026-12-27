using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Net;
using System.Windows;
using System.Windows.Controls;

partial class Bar {
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr table,ref int size,bool sort,int family,int kind,uint reserved);
    class LocalPort {
        public int port,pid;
        public string process,bind,host;
    }
    List<LocalPort> ports=new List<LocalPort>();
    static void ReadListeners(List<LocalPort> result,bool v6){
        int size=0,family=v6?23:2;
        uint rc=GetExtendedTcpTable(IntPtr.Zero,ref size,false,family,3,0);
        for(int attempt=0;attempt<4&&rc==122&&size>=4;attempt++){
            int capacity=size;var table=Marshal.AllocHGlobal(capacity);
            try{
                rc=GetExtendedTcpTable(table,ref size,false,family,3,0);
                if(rc!=0)continue;
                ParseListeners(result,v6,table,capacity);
            }finally{Marshal.FreeHGlobal(table);}
        }
        if(rc!=0&&!(v6&&rc==50))throw new System.ComponentModel.Win32Exception((int)rc,"TCP "+family+" rc="+rc);
    }
    static void ParseListeners(List<LocalPort> result,bool v6,IntPtr table,int capacity){
        int stride=v6?56:24;
        int count=Marshal.ReadInt32(table);
        if(count<0||count>(capacity-4)/stride)throw new InvalidOperationException();
        for(int i=0;i<count;i++){
            var row=IntPtr.Add(table,4+stride*i);
            int offset=v6?20:8;
            int port=Marshal.ReadByte(row,offset)*256+Marshal.ReadByte(row,offset+1);
            int pid=Marshal.ReadInt32(row,stride-4);
            var bytes=new byte[v6?16:4];Marshal.Copy(IntPtr.Add(row,v6?0:4),bytes,0,bytes.Length);
            var ip=new IPAddress(bytes);
            bool any=ip.Equals(IPAddress.Any)||ip.Equals(IPAddress.IPv6Any);
            string host=any?(v6?"[::1]":"127.0.0.1"):IPAddress.IsLoopback(ip)?(v6?"[::1]":ip.ToString()):null;
            result.Add(new LocalPort{port=port,pid=pid,bind=ip.ToString(),host=host});
        }
    }
    static List<LocalPort> Listeners(){
        var list=new List<LocalPort>();ReadListeners(list,false);ReadListeners(list,true);
        foreach(var group in list.GroupBy(x=>x.pid)){
            string name="Processo";
            try{using(var p=Process.GetProcessById(group.Key))name=p.ProcessName;}catch(Exception){}
            foreach(var item in group)item.process=name;
        }
        return list.OrderByDescending(x=>x.host!=null&&x.port>=1024&&x.port<=10000).ThenBy(x=>x.port).ToList();
    }
    void DrawPorts(Func<string,bool> match){
        foreach(var item in ports){
            string caption=item.process+"   ·   PID "+item.pid+"   ·   "+item.bind;
            if(!match(item.port+" "+caption))continue;
            var row=new DockPanel{Margin=new Thickness(0,2,0,2)};
            var port=Caption(":"+item.port,15);port.Width=74;port.SetResourceReference(TextBlock.ForegroundProperty,"Accent");row.Children.Add(port);
            if(item.host!=null){
                string url="http://"+item.host+":"+item.port+"/";
                var open=Flat("Abrir",()=>Launch(url));open.ToolTip=url;
                DockPanel.SetDock(open,Dock.Right);row.Children.Add(open);
            }
            row.Children.Add(Caption(caption,13));
            var card=Frame(row);card.Padding=new Thickness(12,4,8,4);card.Margin=new Thickness(0,0,0,5);devRows.Children.Add(card);
        }
    }
}


