using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading.Tasks;
using System.Globalization;

partial class Bar {
    List<AgentRun> runs=new List<AgentRun>();
    StackPanel aiRows;
    bool aiBusy,initialScan=true;
    DateTime aiNext;
    long cutoff;
    Dictionary<string,long> completed=new Dictionary<string,long>();
    void InitAI(){
        InitLiveIsland();
        Btn("Ai").Click+=delegate{OpenConfig(7);};
        Btn("Ai").Visibility=hidden.Contains("Ai")?Visibility.Collapsed:Visibility.Visible;
        cutoff=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        w.ContentRendered+=delegate{if(!testing)UpdateAI();};
    }
    void AiOption(Panel parent,string text,string id,Action<bool> changed){
        Switch(parent,text,!hidden.Contains(id),v=>{
            if(v)hidden.Remove(id);else hidden.Add(id);
            if(!testing)File.WriteAllLines(path,hidden);
            changed(v);
        });
    }
    void AgentPage(){
        var prefs=Group("Monitoramento local");
        AiOption(prefs,"Acompanhar sessões do Codex e OpenCode","AiWatch",v=>{
            cutoff=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();initialScan=true;
            aiNext=DateTime.MinValue;
            if(!v){runs.Clear();PaintActivity();}else UpdateAI();
        });
        AiOption(prefs,"Mostrar indicador na barra","Ai",v=>Btn("Ai").Visibility=v?Visibility.Visible:Visibility.Collapsed);
        AiOption(prefs,"Avisar na Dynamic Island ao finalizar","AiAlerts",v=>{});
        prefs.Children.Add(Strip(Flat("Atualizar",()=>{aiNext=nextUsage=DateTime.MinValue;UpdateAI();},true),Flat("Widget de cotas",()=>Navigate(4)),Flat("Pasta de cotas",()=>Launch(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Cotas")))));
        aiRows=new StackPanel();pane.Children.Add(aiRows);
        DrawAgents();
    }
    static string ProjectName(AgentRun a){
        if(String.IsNullOrWhiteSpace(a.folder))return a.name;
        try{return Path.GetFileName(a.folder.TrimEnd('\\','/'));}catch(Exception){return a.name;}
    }
    static string Amount(AgentUsage.WindowLimit limit){
        if(limit==null||limit.reset<=DateTimeOffset.Now)return "—";
        return limit.left.ToString("0.#")+"%";
    }
    static bool CanOpenFolder(string dir){
        return !String.IsNullOrWhiteSpace(dir)&&dir.Length>=3&&char.IsLetter(dir[0])&&dir[1]==':'&&(dir[2]=='\\'||dir[2]=='/')&&dir.IndexOf('"')<0;
    }
    void DrawAgents(){
        if(aiRows==null||config==null||page!=7)return;
        aiRows.Children.Clear();
        var list=new StackPanel();
        var outer=Frame(list);outer.Padding=new Thickness(18,13,18,13);aiRows.Children.Add(outer);
        var title=Caption("Agentes detectados",16);title.Margin=new Thickness(0,0,0,8);list.Children.Add(title);
        if(usage==null)list.Children.Add(Caption("Consultando instalações…",13,true));
        else foreach(var entry in usage){
            var row=new DockPanel{Margin=new Thickness(0,7,0,7)};
            var name=Caption(entry.name,14);name.Width=138;row.Children.Add(name);
            var active=runs.Where(x=>x.name==entry.name&&x.Busy).ToList();
            var last=runs.FirstOrDefault(x=>x.name==entry.name);
            var quota=Caption(entry.HasData?"5 h  "+Amount(entry.shortTerm)+"    Semana  "+Amount(entry.week):"Cotas indisponíveis",12,true);
            DockPanel.SetDock(quota,Dock.Right);row.Children.Add(quota);
            string state=hidden.Contains("AiWatch")?"Monitor pausado":last==null?"Sem registro":active.Count>0?active.Count+" em execução":last.State+" · "+last.When;
            var info=Caption(state,13,true);
            if(active.Count>0)info.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
            row.Children.Add(info);list.Children.Add(row);
        }
        var hint=Caption("Cotas disponíveis na última leitura. Cursor, Antigravity e VS Code mostram apenas a data do registro."+(runs.Any(x=>x.archive)?" OpenCode em modo histórico, sem alertas ao vivo.":""),12,true);
        hint.Margin=new Thickness(0,9,0,0);list.Children.Add(hint);
        if(hidden.Contains("AiWatch"))return;
        var recent=new StackPanel();var box=Frame(recent);box.Padding=new Thickness(18,14,18,14);box.Margin=new Thickness(0,12,0,0);aiRows.Children.Add(box);
        recent.Children.Add(Caption("Sessões e projetos recentes",16));
        recent.Children.Add(Caption("Tokens acumulados por sessão. O custo aparece quando informado pelo provedor.",12,true));
        var ordered=runs.Where(x=>x.name=="Codex"||x.name=="OpenCode").OrderByDescending(x=>x.Busy).ThenByDescending(x=>x.last).Take(12).ToList();
        if(ordered.Count==0)recent.Children.Add(Caption("Nenhuma sessão disponível.",13,true));
        foreach(var a in ordered){
            var row=new DockPanel{Margin=new Thickness(0,12,0,2)};
            if(CanOpenFolder(a.folder)){
                var open=Flat("Abrir pasta",()=>{
                    if(Directory.Exists(a.folder))Launch("explorer.exe","\""+a.folder+"\"");
                    else MessageBox.Show("Esta pasta não está mais disponível.","Projetos");
                });
                open.ToolTip=a.folder;DockPanel.SetDock(open,Dock.Right);row.Children.Add(open);
            }
            var lines=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
            var heading=Text(a.name+"   /   "+ProjectName(a),14);
            if(a.Busy)heading.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
            lines.Children.Add(heading);
            string details=a.State+"  ·  "+a.When;
            if(a.tokens>0)details+="  ·  "+a.tokens.ToString("N0",brazil)+" tokens";
            if(a.cost>0)details+="  ·  US$ "+a.cost.ToString("0.####",brazil);
            lines.Children.Add(Caption(details,12,true));row.Children.Add(lines);recent.Children.Add(row);
        }
    }
    void PaintActivity(){
        int count=runs.Count(a=>a.Busy);
        Label("AiCount").Text=count>0?count.ToString():"IA";
        var b=Btn("Ai");
        if(count>0)b.SetResourceReference(Button.BackgroundProperty,"Selected");else b.Background=Brushes.Transparent;
        b.ToolTip=count>0?"Em execução · "+String.Join(", ",runs.Where(a=>a.Busy).Select(a=>a.name).Distinct()):"Agentes de IA";
        RefreshLiveIsland();
        DrawAgents();
    }
    List<AgentRun> NewEnds(List<AgentRun> data){
        var alerts=new List<AgentRun>();
        foreach(var a in data){
            if(a.archive||a.ended<=0||a.id==null)continue;
            long previous;completed.TryGetValue(a.id,out previous);
            if(!initialScan&&a.ended>cutoff&&a.ended>previous&&a.outcome!=""&&a.ended>=a.started)alerts.Add(a);
            completed[a.id]=Math.Max(previous,a.ended);
        }
        initialScan=false;return alerts;
    }
    async void UpdateAI(){
        if(exiting||testing||aiBusy||DateTime.UtcNow<aiNext)return;
        aiBusy=true;
        try{
            if(!hidden.Contains("AiWatch")){
                var data=await Task.Run(()=>Activity.Read());
                if(exiting)return;
                if(!hidden.Contains("AiWatch")){
                    runs=data;
                    var alerts=NewEnds(data);
                    if(!OnCompletion(alerts)&&ready&&!hidden.Contains("AiAlerts")&&alerts.Count>0){
                        var a=alerts[0];
                        Notice("\uF092",alerts.Count==1?a.name+" · "+a.State:alerts.Count+" tarefas finalizadas",ProjectName(a),task:alerts.Count==1?a:null);
                    }
                }
            }
            RefreshUsage();
            if(!hidden.Contains("AiWatch")||aiRows!=null)PaintActivity();
        }catch(Exception e){Log("Atividade de IA: "+e.GetType().Name);}
        finally{aiNext=DateTime.UtcNow.AddSeconds(4);aiBusy=false;}
    }
}


