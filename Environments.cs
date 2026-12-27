using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Forms=System.Windows.Forms;

partial class Bar {
    class Flow {
        public string label="",app="",start="09:00",end="18:00";
        public int trigger=0,mode=1;
        public bool enabled=false,alert=false,chime=false,highlight=false,tile=false;
    }
    class Flows {
        public bool paused=false;
        public List<Flow> rules=new List<Flow>();
    }
    readonly string flowPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"automacoes.json");
    Flows flows=new Flows();
    static readonly string[] environments={"Padrão","Desenvolvimento","Gaming","Cinema","Trabalho","Minimalista","Foco"};
    static readonly string[] descriptions={
        "Usa suas preferências salvas.",
        "Métricas, rede e agentes de IA em destaque.",
        "Sem dock, widgets ou avisos. Atualizações reduzidas.",
        "Oculta barra, dock, widgets e avisos.",
        "Calendário, tarefas, relógio e agentes. Sem player.",
        "Somente menu, pesquisa, controles e relógio.",
        "Relógio e tarefas, sem dock nem avisos."
    };
    readonly string[] triggers={"Aplicativo em foco","Aplicativo aberto","Tela cheia","Horário diário","Agente trabalhando","Agente concluiu uma tarefa"};
    int environment,manualMode=-1;
    Flow activeFlow;
    bool lowPower{get{return environment==2||environment==3;}}
    bool quiet{get{return lowPower||environment==5||environment==6;}}
    bool cinema{get{return environment==3;}}
    bool modeTiled;
    AppBar dock;
    Forms.NotifyIcon modeTray;
    string foregroundApp="";
    DateTime lastFocus;
    TextBlock flowStatus;
    string lastAction="Nenhuma regra executada nesta sessão.";
    string ModeStatus(){
        return environments[environment]+"   ·   "+(manualMode>=0?"Manual":flows.paused?"Regras pausadas":activeFlow==null?"Automático":activeFlow.label);
    }
    void SaveFlows(){
        if(testing)return;
        try{
            var temp=flowPath+".new";
            File.WriteAllText(temp,new JavaScriptSerializer().Serialize(flows));
            if(File.Exists(flowPath))File.Replace(temp,flowPath,null);else File.Move(temp,flowPath);
        }catch(Exception ex){Log("Automações: "+ex.Message);MessageBox.Show("Não foi possível salvar as regras. As alterações valem apenas nesta sessão.","Automações");}
    }
    void InitFlows(){
        try{
            if(File.Exists(flowPath)){
                var f=new JavaScriptSerializer().Deserialize<Flows>(File.ReadAllText(flowPath));
                if(f!=null&&f.rules!=null){f.rules.RemoveAll(r=>r==null||r.trigger<0||r.trigger>=triggers.Length||r.mode<0||r.mode>=environments.Length||String.IsNullOrWhiteSpace(r.label));flows=f;}
            }else{
                flows.rules.Add(new Flow{label="Programar no VS Code",app="Code.exe",mode=1});
                flows.rules.Add(new Flow{label="Jogos em tela cheia",trigger=2,mode=2});
                flows.rules.Add(new Flow{label="Expediente",trigger=3,mode=4});
                flows.rules.Add(new Flow{label="Acompanhar agentes",trigger=4,mode=1});
                flows.rules.Add(new Flow{label="Fim da tarefa",trigger=5,alert=true,chime=true,highlight=true});
            }
        }catch(Exception ex){Log("Automações: "+ex.Message);}
        w.Closing+=delegate{if(modeTray!=null)modeTray.Dispose();};
    }
    bool ShowPart(string id){
        if(environment==0)return !hidden.Contains(id);
        if(environment==1)return id!="Music"||!hidden.Contains(id);
        if(environment==2)return id=="Clock"||id=="GpuBox"||id=="CpuBox"||id=="AudioBox";
        if(environment==4)return id!="Music"&&!hidden.Contains(id);
        return id=="Clock";
    }
    bool ShowCard(string id,bool normal){
        if(environment==1)return normal||id=="agents"||id=="stats";
        if(environment==4)return id=="clock"||id=="calendar"||id=="agents"||id=="tasks";
        if(environment==6)return id=="clock"||id=="tasks";
        return normal;
    }
    void SetManual(int mode){
        manualMode=mode;activeFlow=null;
        if(mode>=0)ApplyMode(mode,null);
        else {ApplyMode(0,null);EvaluateRules();}
        if(config!=null&&config.IsVisible&&(page==6||page==8))Navigate(page);
    }
    void Recovery(){
        if(testing)return;
        if(modeTray==null){
            modeTray=new Forms.NotifyIcon{Icon=System.Drawing.SystemIcons.Application,Text="Cinema · clique para voltar ao padrão"};
            modeTray.MouseClick+=delegate{w.Dispatcher.BeginInvoke(new Action(()=>SetManual(0)));};
        }
        modeTray.Visible=cinema;
    }
    void ApplyMode(int id,Flow source){
        if(modeTiled){modeTiled=false;Undo();}
        bool wasCinema=cinema;
        bool changed=environment!=id;
        environment=id;activeFlow=source;
        if(changed){
            island.IsOpen=false;panel.IsOpen=false;menu.IsOpen=false;
            Layout();
            if(cinema!=wasCinema){
                Recovery();
                if(cinema){w.Hide();dock.Suspend(true);}
                else{dock.Suspend(false);if(!insideVideo){w.ShowActivated=false;w.Show();}}
            }
            if(!quiet){muted=null;oldMic=null;lastSong=player.Song+"\n"+player.Artist;lastOutput=null;}
            desktopTimer.Interval=TimeSpan.FromMilliseconds(lowPower?1200:120);
            BuildDesktop();ApplyGlass();
            if(insideVideo&&shelf!=null)shelf.Hide();
        }
        if(source!=null){
            lastAction=DateTime.Now.ToString("HH:mm:ss")+"  ·  "+source.label;
            if(source.tile&&!automatic&&originals.Count==0&&!insideVideo&&!cinema&&!testing){
                Tile(true);modeTiled=originals.Count>0;
            }
            Signal(source,environments[id],source.label);
        }
        if(flowStatus!=null)flowStatus.Text=ModeStatus();
    }
    static bool TimeRange(string start,string end,TimeSpan now){
        TimeSpan a,b;
        if(!TimeSpan.TryParseExact(start,@"hh\:mm",CultureInfo.InvariantCulture,out a)||!TimeSpan.TryParseExact(end,@"hh\:mm",CultureInfo.InvariantCulture,out b)||a==b)return false;
        return a<b?now>=a&&now<b:now>=a||now<b;
    }
    static string Canonical(string input){
        string value=(input??"").Trim();
        if(value.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))value=value.Substring(0,value.Length-4);
        return value.ToLowerInvariant();
    }
    static bool Matches(Flow f,string foreground,HashSet<string> running,bool full,TimeSpan now,List<AgentRun> ai){
        string target=Canonical(f.app);
        switch(f.trigger){
            case 0:return target!=""&&foreground==target;
            case 1:return target!=""&&running.Contains(target);
            case 2:return full&&(target==""||target==foreground);
            case 3:return TimeRange(f.start,f.end,now);
            case 4:return ai.Any(a=>a.Busy&&(target==""||target==Canonical(a.name)));
            default:return false;
        }
    }
    static Flow FirstMatching(IEnumerable<Flow> enabled,string app,HashSet<string> open,bool full,TimeSpan now,List<AgentRun> jobs){
        return enabled.FirstOrDefault(f=>f.enabled&&Matches(f,app,open,full,now,jobs));
    }
    void EvaluateRules(){
        if(testing||exiting||manualMode>=0)return;
        var enabled=flows.rules.Where(f=>f.enabled&&f.trigger!=5&&!flows.paused).ToList();
        if(enabled.Count==0){if(activeFlow!=null)ApplyMode(0,null);return;}
        int pid;var handle=GetForegroundWindow();GetWindowThreadProcessId(handle,out pid);
        if(pid!=thisPid&&pid>0){
            try{using(var proc=Process.GetProcessById(pid)){
                string name=Canonical(proc.ProcessName);
                if(name!=foregroundApp){foregroundApp=name;lastFocus=DateTime.UtcNow;}
            }}catch(Exception){foregroundApp="";}
        }
        var open=new HashSet<string>();
        foreach(string target in enabled.Where(x=>x.trigger==1).Select(x=>Canonical(x.app)).Distinct()){
            if(target=="")continue;
            foreach(var process in Process.GetProcessesByName(target)){open.Add(target);process.Dispose();}
        }
        var match=FirstMatching(enabled,foregroundApp,open,insideVideo,DateTime.Now.TimeOfDay,runs);
        if(match==activeFlow)return;
        if((match!=null&&match.trigger==0||activeFlow!=null&&activeFlow.trigger==0)&&DateTime.UtcNow-lastFocus<TimeSpan.FromMilliseconds(550))return;
        ApplyMode(match==null?0:match.mode,match);
    }
    int flowTicks;
    void FlowTick(){
        if(!visualTimer.IsEnabled&&cfg.spectrum)SyncSpectrum();
        try{EvaluateRules();}catch(Exception ex){flows.paused=true;Log("Falha na regra: "+ex.Message);}
        if(lowPower && (++flowTicks%5)!=0)return;
        Update();RefreshLiveIsland();CheckWallpaper();if(!quiet)Observe();UpdateAI();
        if(panel.IsOpen&&refreshPanel!=null)refreshPanel();
    }
    [StructLayout(LayoutKind.Sequential)]
    struct FlashInfo { public uint size; public IntPtr handle;public uint flags,count,timeout; }
    [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FlashInfo f);
    void Signal(Flow rule,string main,string detail,AgentRun task=null){
        if(testing||quiet||insideVideo)return;
        if(rule.alert&&ready)Notice("\uF092",main,detail,task:task);
        if(rule.chime)System.Media.SystemSounds.Asterisk.Play();
        if(rule.highlight){
            try{
                var item=RunningWindows().FirstOrDefault(x=>Canonical(AppName(x))==Canonical(main));
                if(item!=null&&item.h!=GetForegroundWindow()){
                    var flash=new FlashInfo{size=(uint)Marshal.SizeOf(typeof(FlashInfo)),handle=item.h,flags=2,count=3};
                    FlashWindowEx(ref flash);
                }
            }catch(Exception){}
        }
    }
    bool OnCompletion(List<AgentRun> alerts){
        if(flows.paused||alerts.Count==0)return false;
        foreach(var a in alerts){
            if(a.outcome!="succeeded")continue;
            var rule=flows.rules.FirstOrDefault(r=>r.enabled&&r.trigger==5&&(Canonical(r.app)==""||Canonical(r.app)==Canonical(a.name)));
            if(rule==null)continue;
            lastAction=DateTime.Now.ToString("HH:mm:ss")+"  ·  "+rule.label;
            Signal(rule,a.name,"Tarefa concluída · "+ProjectName(a),a);return true;
        }
        return false;
    }
}

