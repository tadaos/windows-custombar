using System;
using System.Linq;

partial class Bar {
    string CheckDev(){
        if(ProjectDir(@"C:\projeto;teste")!=null||ProjectDir(@"C:\projeto\")!=@"C:\projeto")throw new Exception("Pastas");
        string id=new string('a',64);
        var demo=ParseContainers("test",id+"\tweb\tnginx\trunning\tUp 10 minutes\r\n"+new string('b',64)+"\tapi\tapp\texited\tExited\nbad\tbad\tbad\tbad\tbad",id.Substring(0,12)+"\t1.2%\t40MiB / 2GiB");
        if(demo.Count!=2||!demo[0].stats.Contains("1.2%"))throw new Exception("Docker");
        foreach(bool v6 in new[]{false,true}){
            int size=v6?60:28;
            byte[] bytes=new byte[size];bytes[0]=1;
            int pos=v6?24:12;bytes[pos]=0x1f;bytes[pos+1]=0x90;bytes[size-4]=42;
            if(v6)bytes[19]=1;else{bytes[8]=127;bytes[11]=1;}
            var ptr=System.Runtime.InteropServices.Marshal.AllocHGlobal(size);
            try{
                System.Runtime.InteropServices.Marshal.Copy(bytes,0,ptr,size);
                var rows=new System.Collections.Generic.List<LocalPort>();
                ParseListeners(rows,v6,ptr,size);
                if(rows.Count!=1||rows[0].port!=8080||rows[0].pid!=42||rows[0].host!=(v6?"[::1]":"127.0.0.1"))throw new Exception("TCP");
            }finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(ptr);}
        }
        OpenDev(1);
        ports=new System.Collections.Generic.List<LocalPort>{new LocalPort{port=3000,pid=1234,process="node",bind="0.0.0.0",host="127.0.0.1"}};
        DrawDev();config.UpdateLayout();
        devQuery.Text="node";if(devRows.Children.Count!=1)throw new Exception("Portas");
        OpenDev(2);containers=demo;DrawDev();config.UpdateLayout();
        if(devRows.Children.Count!=2)throw new Exception("Containers");
        devQuery.Text="nginx";if(devRows.Children.Count!=1)throw new Exception("Filtro");
        OpenDev(0);config.UpdateLayout();
        return "projects+ports+docker OK";
    }
}

