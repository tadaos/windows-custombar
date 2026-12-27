using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Web.Script.Serialization;
using FilePath=System.IO.Path;
using Map=System.Collections.Generic.Dictionary<string,object>;

static class AgentUsage {
    public class WindowLimit {
        public double left;
        public DateTimeOffset reset;
    }
    public class Entry {
        public string name;
        public DateTimeOffset stamp;
        public WindowLimit shortTerm,week;
        public bool HasData {get{return shortTerm!=null||week!=null;}}
    }
    static readonly string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static readonly string codex=Environment.GetEnvironmentVariable("CODEX_HOME")??FilePath.Combine(home,".codex");
    static readonly string programs=FilePath.Combine(home,@"AppData\Local\Programs");
    static bool Found(string binary,params string[] relatives){
        if(relatives.Any(f=>File.Exists(FilePath.Combine(programs,f))||File.Exists(FilePath.Combine(home,f))))return true;
        foreach(string folder in (Environment.GetEnvironmentVariable("PATH")??"").Split(';').Concat(new[]{FilePath.Combine(home,@"AppData\Roaming\npm"),FilePath.Combine(home,@".local\bin")})){
            string dir=folder.Trim().Trim('"');
            if(dir.Length<3 || dir[1]!=':')continue;
            foreach(string ext in new[]{".exe",".cmd",".ps1"})if(File.Exists(FilePath.Combine(dir,binary+ext)))return true;
        }
        return false;
    }
    static bool Plugin(string prefix){
        foreach(string root in new[]{".vscode",".cursor",".antigravity"}){
            string dir=FilePath.Combine(home,root,"extensions");
            try{if(Directory.Exists(dir)&&Directory.EnumerateDirectories(dir,prefix+"-*").Any())return true;}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return false;
    }
    static IEnumerable<string> Detect(){
        if(Found("codex")||Directory.Exists(FilePath.Combine(codex,"sessions"))||Plugin("openai.chatgpt"))yield return "Codex";
        if(Found("claude",@"Claude\Claude.exe")||Plugin("anthropic.claude-code"))yield return "Claude";
        if(Found("cursor",@"cursor\Cursor.exe"))yield return "Cursor";
        if(Found("opencode",@"OpenCode\OpenCode.exe"))yield return "OpenCode";
        if(Found("antigravity",@"Antigravity\Antigravity.exe",@"Antigravity IDE\Antigravity IDE.exe"))yield return "Antigravity";
        if(Found("copilot")||Plugin("github.copilot")||Plugin("github.copilot-chat"))yield return "GitHub Copilot";
        if(Found("gemini")||Plugin("google.geminicodeassist"))yield return "Gemini";
        if(Found("windsurf",@"Windsurf\Windsurf.exe"))yield return "Windsurf";
        if(Found("kiro",@"Kiro\Kiro.exe"))yield return "Kiro";
    }
    static object Get(Map obj,string key){
        object value;return obj!=null&&obj.TryGetValue(key,out value)?value:null;
    }
    static WindowLimit Parse(Map limits,int minutes,DateTimeOffset now){
        foreach(string part in new[]{"primary","secondary"}){
            Map win=Get(limits,part) as Map;
            object used=Get(win,"used_percent"),reset=Get(win,"resets_at");
            if(win==null||used==null||reset==null||Convert.ToInt32(Get(win,"window_minutes"))!=minutes)continue;
            var at=DateTimeOffset.FromUnixTimeSeconds(Convert.ToInt64(reset));
            if(at<=now)continue;
            double n=Convert.ToDouble(used,CultureInfo.InvariantCulture);
            if(double.IsNaN(n)||n<0||n>100)continue;
            return new WindowLimit{left=100-n,reset=at.ToLocalTime()};
        }
        return null;
    }
    public static Entry Decode(string name,Map limits,DateTimeOffset stamp){
        var now=DateTimeOffset.UtcNow;
        return new Entry{name=name,stamp=stamp.ToLocalTime(),shortTerm=Parse(limits,300,now),week=Parse(limits,10080,now)};
    }
    // Scan bounded tails, only deserializing usage events. Never persist session contents.
    static Entry Codex(){
        Entry best=null;
        string root=FilePath.Combine(codex,"sessions");
        for(int day=0;day<=8;day++){
            DateTime date=DateTime.Today.AddDays(1-day);
            string dir=FilePath.Combine(root,date.ToString("yyyy/MM/dd",CultureInfo.InvariantCulture));
            if(!Directory.Exists(dir))continue;
            foreach(var file in new DirectoryInfo(dir).EnumerateFiles("rollout-*.jsonl").OrderByDescending(f=>f.LastWriteTimeUtc).Take(10)){
                if(best!=null&&file.LastWriteTimeUtc<best.stamp.UtcDateTime.AddSeconds(-5))continue;
                try{
                    using(var f=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                        f.Position=Math.Max(0,f.Length-524288);
                        using(var r=new StreamReader(f)){
                            if(f.Position>0)r.ReadLine();
                            string line;
                            while((line=r.ReadLine())!=null){
                                if(line.Length>16384||!line.StartsWith("{\"timestamp\":",StringComparison.Ordinal)||!line.Contains("\"type\":\"token_count\"")||!line.Contains("\"rate_limits\":{"))continue;
                                try{
                                    var obj=new JavaScriptSerializer().Deserialize<Map>(line);
                                    var payload=Get(obj,"payload") as Map;
                                    var limits=Get(payload,"rate_limits") as Map;
                                    if((string)Get(obj,"type")!="event_msg"||(string)Get(payload,"type")!="token_count"||(string)Get(limits,"limit_id")!="codex")continue;
                                    var stamp=DateTimeOffset.Parse((string)Get(obj,"timestamp"),CultureInfo.InvariantCulture);
                                    if(best==null||stamp>best.stamp)best=Decode("Codex",limits,stamp);
                                }catch(Exception){}
                            }
                        }
                    }
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            if(best!=null)break;
        }
        return best;
    }
    public static List<Entry> Load(){
        var entries=new List<Entry>();
        foreach(string name in Detect()){
            Entry entry=null;
            try{
                if(name=="Codex")entry=Codex();
                else{
                    // Optional local exports for agents that do not expose a native usage event.
                    string path=FilePath.Combine(AppDomain.CurrentDomain.BaseDirectory,"Cotas",name+".json");
                    if(File.Exists(path)&&new FileInfo(path).Length<8192){
                        var obj=new JavaScriptSerializer().Deserialize<Map>(File.ReadAllText(path));
                        var stamp=DateTimeOffset.Parse((string)Get(obj,"timestamp"),CultureInfo.InvariantCulture);
                        if(stamp<=DateTimeOffset.UtcNow.AddMinutes(1))entry=Decode(name,obj,stamp);
                    }
                }
            }catch(Exception){}
            entries.Add(entry??new Entry{name=name});
        }
        return entries;
    }
}

partial class Bar {
    StackPanel agentBox;
    DateTime nextUsage;
    List<AgentUsage.Entry> usage;
    bool loadingUsage;
    void AgentWidget(){
        agentBox=Card("\uF092","AI AGENTS");
        nextUsage=DateTime.MinValue;
        RenderUsage();
        paint.Add(RefreshUsage);
    }
    async void RefreshUsage(){
        if(testing || loadingUsage || DateTime.UtcNow<nextUsage)return;
        loadingUsage=true;
        try{
            var data=await Task.Run(()=>AgentUsage.Load());
            usage=data;
            DrawAgents();
            if(!exiting&&agentBox!=null&&agentBox.IsLoaded)RenderUsage();
        }catch(Exception ex){Log("AI agents: "+ex.GetType().Name);}
        finally{loadingUsage=false;nextUsage=DateTime.UtcNow.AddSeconds(30);}
    }
    TextBlock Small(string label){
        var t=Text(label,12);t.Foreground=ColorOf("#C6C2BF");return t;
    }
    FrameworkElement Ring(string caption,AgentUsage.WindowLimit limit){
        var stack=new StackPanel{Width=124};
        var center=new Grid{Width=90,Height=90,Margin=new Thickness(0,5,0,5)};
        var rim=new Ellipse{Width=84,Height=84,StrokeThickness=7};
        rim.SetResourceReference(Ellipse.StrokeProperty,"Edge");center.Children.Add(rim);
        if(limit!=null&&limit.left>0){
            var arc=new Ellipse{Width=84,Height=84,StrokeThickness=7,RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(-90)};
            if(limit.left<=10)arc.Stroke=ColorOf("#FFAB82");
            else arc.SetResourceReference(Ellipse.StrokeProperty,"Accent");
            if(limit.left<100)arc.StrokeDashArray=new DoubleCollection{Math.PI*77/7*limit.left/100,50};
            center.Children.Add(arc);
        }
        string percent=limit==null?"—":limit.left>0&&limit.left<1?"<1%":limit.left>99&&limit.left<100?">99%":Math.Round(limit.left)+"%";
        var value=Text(percent,19);value.FontFamily=Label("Clock").FontFamily;value.HorizontalAlignment=HorizontalAlignment.Center;
        center.Children.Add(value);
        var label=Text(caption,13);label.HorizontalAlignment=HorizontalAlignment.Center;
        stack.Children.Add(label);stack.Children.Add(center);
        if(limit!=null){var reset=Small("Renova");reset.HorizontalAlignment=HorizontalAlignment.Center;stack.Children.Add(reset);}
        string when=limit==null?"Sem leitura":limit.reset.ToString(limit.reset.Date==DateTime.Today?"'Hoje' HH:mm":"dd/MM · HH:mm");
        var sub=Small(when);sub.HorizontalAlignment=HorizontalAlignment.Center;stack.Children.Add(sub);
        return stack;
    }
    void RenderUsage(){
        var box=agentBox;
        if(box.Children.Count>1)box.Children.RemoveRange(1,box.Children.Count-1);
        if(usage==null){box.Children.Add(Small("Consultando cotas…"));return;}
        if(usage.Count==0){box.Children.Add(Small("Nenhum agente detectado"));return;}
        foreach(var a in usage.Where(x=>x.HasData)){
            var header=new DockPanel{Margin=new Thickness(0,2,0,9)};
            var title=Text(a.name,17);header.Children.Add(title);
            var available=Small("Disponível");available.HorizontalAlignment=HorizontalAlignment.Right;
            available.SetResourceReference(TextBlock.ForegroundProperty,"Accent");header.Children.Add(available);box.Children.Add(header);
            var row=new StackPanel{Orientation=Orientation.Horizontal};
            row.Children.Add(Ring("5 horas",a.shortTerm));row.Children.Add(Ring("Semanal",a.week));box.Children.Add(row);
            var stamp=Small("");
            stamp.Text="Última leitura   ·   "+a.stamp.ToString(a.stamp.Date==DateTime.Today?"HH:mm":"dd/MM HH:mm");
            stamp.Margin=new Thickness(0,10,0,0);box.Children.Add(stamp);
        }
        var missing=usage.Where(x=>!x.HasData).Select(x=>x.name).ToArray();
        if(missing.Length>0){
            var rule=new Border{Height=1,Margin=new Thickness(0,11,0,9)};rule.SetResourceReference(Border.BackgroundProperty,"Edge");box.Children.Add(rule);
            var names=Small("Sem leitura · "+String.Join(", ",missing));
            names.TextWrapping=TextWrapping.Wrap;box.Children.Add(names);
        }
    }
}





