using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Bar {
    class ContainerRow {
        public string id,name,image,state,status,engine,stats="";
    }
    List<ContainerRow> containers=new List<ContainerRow>();
    static string DockerExe(){
        return Installed(@"DockerDesktop\resources\bin\docker.exe")??Installed(@"Docker\Docker\resources\bin\docker.exe");
    }
    static string DockerRun(string engine,string args,int timeout){
        var exe=DockerExe();if(exe==null)throw new InvalidOperationException();
        var info=new ProcessStartInfo(exe,"--host npipe:////./pipe/"+engine+" "+args){
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=System.Text.Encoding.UTF8
        };
        foreach(string key in new[]{"DOCKER_HOST","DOCKER_CONTEXT","DOCKER_TLS_VERIFY","DOCKER_TLS"})info.EnvironmentVariables.Remove(key);
        using(var p=Process.Start(info)){
            var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(timeout)){p.Kill();throw new TimeoutException();}
            if(p.ExitCode!=0||!Task.WaitAll(new Task[]{output,errors},1500))throw new InvalidOperationException();
            return output.Result;
        }
    }
    static List<ContainerRow> ParseContainers(string engine,string data,string stats){
        var rows=new List<ContainerRow>();
        foreach(string line in data.Split('\n')){
            var fields=line.TrimEnd('\r').Split('\t');
            if(fields.Length!=5||!Regex.IsMatch(fields[0],"^[a-f0-9]{64}$"))continue;
            rows.Add(new ContainerRow{engine=engine,id=fields[0],name=fields[1],image=fields[2],state=fields[3],status=fields[4]});
        }
        foreach(string line in stats.Split('\n')){
            var fields=line.TrimEnd('\r').Split('\t');
            if(fields.Length!=3||fields[0].Length<12)continue;
            var row=rows.FirstOrDefault(x=>x.id.StartsWith(fields[0],StringComparison.Ordinal));
            if(row!=null)row.stats="CPU "+fields[1]+"    ·    RAM "+fields[2];
        }
        return rows.OrderByDescending(x=>x.state=="running").ThenBy(x=>x.name).ToList();
    }
    static List<ContainerRow> Containers(){
        if(DockerExe()==null)throw new InvalidOperationException();
        foreach(string engine in new[]{"dockerDesktopLinuxEngine","docker_engine"}){
            string data,stats="";
            try{data=DockerRun(engine,@"ps -a --no-trunc --format ""{{.ID}}\t{{.Names}}\t{{.Image}}\t{{.State}}\t{{.Status}}""",4000);}
            catch(Exception){continue;}
            if(data.Contains("\trunning\t")){
                try{stats=DockerRun(engine,@"stats --no-stream --no-trunc --format ""{{.ID}}\t{{.CPUPerc}}\t{{.MemUsage}}""",6500);}catch(Exception){}
            }
            return ParseContainers(engine,data,stats);
        }
        throw new InvalidOperationException();
    }
    void DrawContainers(Func<string,bool> match){
        foreach(var row in containers){
            if(!match(row.name+" "+row.image+" "+row.state+" "+row.status))continue;
            var box=DevCard(row.name+"   ·   "+row.status,row.image+(row.stats==""?"":"\n"+row.stats));
            var buttons=(WrapPanel)box.Children[2];
            if(row.state=="running"){
                buttons.Children.Add(Flat("Reiniciar",()=>ManageContainer(row,"restart","Reiniciar")));
                buttons.Children.Add(Flat("Parar",()=>ManageContainer(row,"stop","Parar")));
            }else if(row.state=="created"||row.state=="exited")buttons.Children.Add(Flat("Iniciar",()=>ManageContainer(row,"start","Iniciar"),true));
        }
    }
    bool changingDocker;
    async void ManageContainer(ContainerRow row,string action,string label){
        if(testing||changingDocker)return;
        if(action!="start"&&MessageBox.Show(config,label+" o container "+row.name+"? Isso interrompe os serviços dele.","Docker Desktop",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        changingDocker=true;var view=devRows;view.IsEnabled=false;devNote.Text=label+" · "+row.name+"…";
        try{await Task.Run(()=>DockerRun(row.engine,action+" "+row.id,30000));}
        catch(Exception){if(!exiting)MessageBox.Show("Não foi possível confirmar a operação em "+row.name+". Confira o estado no Docker Desktop.","Docker");}
        finally{changingDocker=false;view.IsEnabled=true;devDue=DateTime.MinValue;RefreshDev();}
    }
}
