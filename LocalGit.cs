using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Forms=System.Windows.Forms;

partial class Bar {
    readonly string gitPin=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"git-local.txt");
    string repo="",gitInfo="Escolha a pasta raiz de um repositório local de confiança.";
    TextBlock gitView;
    Button gitChip;
    bool checkingGit;
    DateTime nextGit;
    void InitTools(){
        gitChip=(Button)w.FindName("GitChip");
        gitChip.Click+=delegate{OpenConfig(9);};
        w.Loaded+=delegate{
            if(testing)return;
            try{if(File.Exists(gitPin))repo=File.ReadAllText(gitPin).Trim();}catch(Exception){}
            RefreshGit();
        };
    }
    void ClearToolViews(){drawHardware=null;monitorBands=null;monitorStatus=null;devRows=null;devQuery=null;devNote=null;gitView=null;clipList=null;clipSearch=null;liveStatus=null;}
    void ToolsTick(){
        if(testing||exiting)return;
        if(!clipListener)PollClipboard();
        if(liveStatus!=null)ShowSource();
        if(insideVideo||lowPower)return;
        RefreshDev();RefreshGit();LiveTick();RgbTick();
    }
    class BranchInfo {
        public string branch="HEAD",tracking="Sem upstream",oid="";
        public int changes,untracked,conflicts;
        public string Summary(){
            return branch+"    ·    "+tracking+"\n"+(changes==0?"Árvore limpa":changes+" arquivo(s) com mudanças    ·    "+untracked+" novo(s)    ·    "+conflicts+" conflito(s)");
        }
    }
    static BranchInfo ParseBranch(string data){
        var b=new BranchInfo();bool skip=false;
        foreach(string line in data.Split('\0')){
            if(skip){skip=false;continue;}
            if(line.StartsWith("# branch.head "))b.branch=line.Substring(14);
            else if(line.StartsWith("# branch.oid "))b.oid=line.Substring(13);
            else if(line.StartsWith("# branch.upstream "))b.tracking=line.Substring(18);
            else if(line.StartsWith("# branch.ab "))b.tracking+="   "+line.Substring(12).Replace("+","↑ ").Replace("-","↓ ");
            else if(line.Length>1&&"12u?".IndexOf(line[0])>=0){
                b.changes++;skip=line[0]=='2';
                if(line[0]=='?')b.untracked++;
                if(line[0]=='u')b.conflicts++;
            }
        }
        if(b.branch=="(detached)"&&b.oid.Length>=8)b.branch="HEAD "+b.oid.Substring(0,8);
        return b;
    }
    static bool RepoRoot(string path){
        if(string.IsNullOrEmpty(path)||path.Length<3||path[1]!=':'||path[2]!='\\')return false;
        var dot=Path.Combine(path,".git");
        return Directory.Exists(dot)||File.Exists(dot);
    }
    static BranchInfo ReadBranch(string root){
        if(!RepoRoot(root))throw new IOException();
        var git=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Git\cmd\git.exe");
        var info=new ProcessStartInfo(git,"--no-optional-locks -c core.fsmonitor=false status --porcelain=v2 --branch -z --ignore-submodules=all"){
            WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=System.Text.Encoding.UTF8
        };
        info.EnvironmentVariables["GIT_TERMINAL_PROMPT"]="0";
        info.EnvironmentVariables["GIT_NO_LAZY_FETCH"]="1";
        using(var p=Process.Start(info)){
            var output=p.StandardOutput.ReadToEndAsync();
            var errors=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(7000)){p.Kill();throw new TimeoutException();}
            if(p.ExitCode!=0||!Task.WaitAll(new Task[]{output,errors},1200))throw new IOException();
            return ParseBranch(output.Result);
        }
    }
    async void RefreshGit(){
        if(checkingGit||repo==""||DateTime.UtcNow<nextGit)return;
        string root=repo;checkingGit=true;
        BranchInfo b=null;
        try{b=await Task.Run(()=>ReadBranch(root));}catch(Exception){}
        checkingGit=false;
        if(repo!=root||exiting)return;
        nextGit=DateTime.UtcNow.AddSeconds(30);
        gitInfo=b==null?"Git indisponível. Confira a pasta e a instalação do Git.":b.Summary();
        Label("Branch").Text=b==null?"Git  ·  ?":"Git  "+b.branch+(b.changes>0?"  ·  "+b.changes:"");
        gitChip.ToolTip=root+"\n"+gitInfo;
        gitChip.Visibility=w.Width>=1280?Visibility.Visible:Visibility.Collapsed;
        if(gitView!=null)gitView.Text=gitInfo;
    }
    void PinRepo(string root){
        if(root!=""&&!RepoRoot(root)){gitView.Text="Selecione a pasta que contém .git.";return;}
        File.WriteAllText(gitPin,root);repo=root;
        gitChip.Visibility=Visibility.Collapsed;
        gitInfo=root==""?"Escolha a pasta raiz de um repositório local de confiança.":"Consultando Git…";
        nextGit=DateTime.MinValue;Navigate(9);RefreshGit();
    }
    void GitPage(){
        var box=Group("Repositório acompanhado");
        if(repo!="")box.Children.Add(Caption(repo,13,true));
        gitView=Caption(gitInfo,15);gitView.Margin=new Thickness(0,9,0,12);
        gitView.SetResourceReference(TextBlock.ForegroundProperty,"Accent");box.Children.Add(gitView);
        var row=new WrapPanel();box.Children.Add(row);
        row.Children.Add(Flat(repo==""?"Escolher repositório":"Trocar pasta",()=>{
            using(var d=new Forms.FolderBrowserDialog{Description="Selecione um projeto Git de confiança",ShowNewFolderButton=false,SelectedPath=repo}){
                if(d.ShowDialog()==Forms.DialogResult.OK)PinRepo(d.SelectedPath);
            }
        },true));
        if(repo!=""){
            row.Children.Add(Flat("Atualizar",()=>{nextGit=DateTime.MinValue;RefreshGit();}));
            row.Children.Add(Flat("Abrir pasta",()=>{if(Directory.Exists(repo))Launch(repo);}));
            row.Children.Add(Flat("Desafixar",()=>PinRepo("")));
        }
        var help=Group("Estado local");
        help.Children.Add(Caption("A barra mostra a branch e o total de mudanças. A consulta roda a cada 30 segundos e ignora submódulos. As setas indicam commits à frente e atrás da referência local do remoto, sem executar fetch.",13,true));
    }
}

