using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

partial class Bar {
    const int devPage=11;
    int devTab;
    TextBlock devNote;
    TextBox devQuery;
    StackPanel devRows;
    bool devBusy;
    DateTime devDue;
    readonly string projectsFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"projetos.txt");
    readonly List<string> favorites=new List<string>();
    static readonly string localPrograms=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@"AppData\Local\Programs");
    static string Installed(string sub){
        foreach(var dir in new[]{localPrograms,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}){
            var path=Path.Combine(dir,sub);if(File.Exists(path))return path;
        }
        return null;
    }
    static string ProjectDir(string path){
        try{
            if(!CanOpenFolder(path)||path.IndexOfAny(new[]{';','\r','\n'})>=0)return null;
            path=Path.GetFullPath(path).TrimEnd('\\');
            return path.Length>3?path:null;
        }catch(Exception){return null;}
    }
    void LoadProjects(){
        if(testing)return;
        try{if(File.Exists(projectsFile))favorites.AddRange(File.ReadLines(projectsFile).Take(100).Select(ProjectDir).Where(x=>x!=null).Distinct(StringComparer.OrdinalIgnoreCase));}catch(Exception){devNote.Text="Não foi possível ler os projetos.";}
    }
    void ToggleProject(string dir,bool add){
        var next=favorites.Where(x=>!String.Equals(x,dir,StringComparison.OrdinalIgnoreCase)).ToList();
        if(add)next.Insert(0,dir);
        if(next.Count>100){devNote.Text="Limite de 100 favoritos.";return;}
        File.WriteAllLines(projectsFile,next);favorites.Clear();favorites.AddRange(next);DrawDev();
    }
    void OpenDev(int tab){devTab=tab;OpenConfig(devPage);}
    void DevPage(){
        pane.Children.Add(Strip(Flat("Project Hub",()=>OpenDev(0),devTab==0),Flat("Portas locais",()=>OpenDev(1),devTab==1),Flat("Docker",()=>OpenDev(2),devTab==2)));
        var top=Group(new[]{"Favoritos e projetos recentes","Serviços TCP em escuta","Docker Desktop local"}[devTab]);
        var actions=new WrapPanel();top.Children.Add(actions);
        if(devTab==0)actions.Children.Add(Flat("Adicionar pasta",()=>{
            using(var dialog=new System.Windows.Forms.FolderBrowserDialog{Description="Selecione a pasta do projeto",ShowNewFolderButton=false}){
                if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
                var dir=ProjectDir(dialog.SelectedPath);
                if(dir==null){devNote.Text="Escolha uma subpasta local sem ponto e vírgula.";return;}
                ToggleProject(dir,true);
            }
        },true));
        actions.Children.Add(Flat("Atualizar",()=>{if(devTab==0)DrawDev();else{devDue=DateTime.MinValue;RefreshDev();}}));
        if(devTab==2){
            var desktop=Installed(@"DockerDesktop\Docker Desktop.exe")??Installed(@"Docker\Docker\Docker Desktop.exe");
            if(desktop!=null)actions.Children.Add(Flat("Abrir Docker Desktop",()=>Launch(desktop)));
        }
        devNote=Caption("",13,true);devNote.Margin=new Thickness(0,6,0,10);top.Children.Add(devNote);
        devQuery=Field(top,new[]{"Buscar por nome ou pasta","Filtrar por porta, PID ou processo","Filtrar por nome, imagem ou estado"}[devTab],"",100);
        devRows=new StackPanel();pane.Children.Add(devRows);
        devQuery.TextChanged+=delegate{DrawDev();};
        if(devTab==0){favorites.Clear();LoadProjects();devNote.Text="Recentes das sessões de IA e do Git. Fixe uma pasta para mantê-la no topo."; }
        else devNote.Text="Consultando…";
        devDue=DateTime.MinValue;DrawDev();RefreshDev();
    }
    StackPanel DevCard(string title,string subtitle){
        var box=new StackPanel();
        var heading=Caption(title,15);heading.SetResourceReference(TextBlock.ForegroundProperty,"Accent");box.Children.Add(heading);
        var detail=Caption(subtitle,13,true);detail.Margin=new Thickness(0,5,0,6);box.Children.Add(detail);
        var buttons=new WrapPanel();box.Children.Add(buttons);
        var card=Frame(box);card.Padding=new Thickness(16,11,16,11);card.Margin=new Thickness(0,0,0,9);devRows.Children.Add(card);
        return box;
    }
    void DrawDev(){
        if(devRows==null)return;
        devRows.Children.Clear();
        string filter=devQuery.Text.Trim();
        Func<string,bool> match=s=>s.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0;
        if(devTab==0){
            var code=Installed(@"Microsoft VS Code\Code.exe");var cursor=Installed(@"cursor\Cursor.exe");
            var folders=favorites.Concat(new[]{repo,AppDomain.CurrentDomain.BaseDirectory}).Concat(runs.OrderByDescending(a=>a.last).Select(a=>a.folder));
            foreach(var dir in folders.Select(ProjectDir).Where(x=>x!=null&&match(x)).Distinct(StringComparer.OrdinalIgnoreCase).Take(100)){
                bool pinned=favorites.Contains(dir,StringComparer.OrdinalIgnoreCase);
                bool exists=Directory.Exists(dir);
                if(!exists&&!pinned)continue;
                var row=(WrapPanel)DevCard(Path.GetFileName(dir)+(pinned?"   ·   Fixado":"")+(exists?"":"   ·   Indisponível"),dir).Children[2];
                row.Children.Add(Flat(pinned?"Desafixar":"Fixar",()=>ToggleProject(dir,!pinned),pinned));
                if(!exists)continue;
                string quote="\""+dir+"\"";
                if(code!=null)row.Children.Add(Flat("VS Code",()=>Launch(code,quote)));
                if(cursor!=null)row.Children.Add(Flat("Cursor",()=>Launch(cursor,quote)));
                row.Children.Add(Flat("Terminal",()=>Launch("wt.exe","-d "+quote)));
                row.Children.Add(Flat("Pasta",()=>Launch("explorer.exe",quote)));
                if(RepoRoot(dir))row.Children.Add(Flat(repo==dir?"Git ativo":"Monitorar Git",()=>{OpenConfig(9);PinRepo(dir);}));
            }
        }else if(devTab==1)DrawPorts(match);else DrawContainers(match);
        if(devRows.Children.Count==0)devRows.Children.Add(Caption(filter==""?"Nenhum item para mostrar.":"Nenhum resultado.",13,true));
    }
    async void RefreshDev(){
        if(testing||changingDocker||devBusy||devRows==null||devTab==0||config==null||!config.IsVisible||config.WindowState==WindowState.Minimized||DateTime.UtcNow<devDue)return;
        devBusy=true;var view=devRows;int tab=devTab;
        try{
            if(tab==1){
                var list=await Task.Run(()=>Listeners());
                if(view!=devRows)return;
                ports=list;devNote.Text=list.Count+" serviços   ·   "+DateTime.Now.ToString("HH:mm:ss")+"   ·   Abrir usa HTTP local. Nem toda porta é um site.";
            }else{
                var list=await Task.Run(()=>Containers());
                if(view!=devRows)return;
                containers=list;devNote.Text=list.Count(x=>x.state=="running")+" em execução de "+list.Count+"   ·   "+DateTime.Now.ToString("HH:mm:ss")+(list.Any(x=>x.state=="running"&&x.stats=="")?"   ·   Algumas métricas indisponíveis":"");
            }
        }catch(Exception err){
            if(view!=devRows)return;
            if(tab==1){ports.Clear();var win=err as System.ComponentModel.Win32Exception;devNote.Text=win!=null&&win.NativeErrorCode==5?"O Windows negou acesso à tabela TCP nesta sessão.":"Não foi possível consultar a tabela TCP.";}
            else{containers.Clear();devNote.Text=DockerExe()==null?"Docker CLI não encontrado.":"Docker local indisponível. Abra o Docker Desktop e aguarde a conexão.";}
        }finally{
            devBusy=false;
            if(view==devRows){devDue=DateTime.UtcNow.AddSeconds(tab==1?5:10);DrawDev();}
        }
    }
}



