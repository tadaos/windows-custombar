using System;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using K=System.Windows.Input.Key;

partial class Bar {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    const int hotId=1529;
    Window finder;
    TextBox query;
    StackPanel results;
    TextBlock hint;
    string shortcut="Lupa";
    bool testing;
    readonly string custom=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Atalhos");
    readonly string downloads=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
    class Hit {
        public string title,tag,glyph,match;
        public Action run;
        public Hit(string name,string kind,string icon,Action fn){
            title=name;tag=kind;glyph=icon;run=fn;match=Simplify(name+" "+kind);
        }
    }
    List<Hit> apps=new List<Hit>(),visible=new List<Hit>();
    int selectedIndex;
    void InitExtras(){
        Btn("Search").Click+=delegate{Search();};
        w.SourceInitialized+=delegate{
            if(testing)return;
            var h=new WindowInteropHelper(w).Handle;
            var host=HwndSource.FromHwnd(h);
            host.AddHook(ShortcutMessage);
            if(RegisterHotKey(h,hotId,0x4001,32))shortcut="Alt + Espaço";
            else if(RegisterHotKey(h,hotId,0x4003,32))shortcut="Ctrl + Alt + Espaço";
            Btn("Search").ToolTip="Pesquisar · "+shortcut;
            Log("Launcher: "+shortcut);
            w.Closing+=delegate{
                if(rememberText)ToggleHistory(false);
                if(shortcut!="Lupa")UnregisterHotKey(h,hotId);
                if(finder!=null)finder.Close();
                StopIsland();
            };
        };
        w.Loaded+=delegate{if(!testing){IndexApps();StartIsland();}};
    }
    IntPtr ShortcutMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(msg==0x31D && rememberText)w.Dispatcher.BeginInvoke(new Action(PollClipboard));
        if(msg==0x312 && wp.ToInt32()==hotId){handled=true;w.Dispatcher.BeginInvoke(new Action(Search));}
        return IntPtr.Zero;
    }
    static string Simplify(string s){
        return new string(s.ToLowerInvariant().Normalize(NormalizationForm.FormD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark).ToArray());
    }
    static IEnumerable<string> FilesIn(string dir,bool recurse){
        string[] files,dirs;
        try{
            files=Directory.GetFiles(dir);
            dirs=recurse?Directory.GetDirectories(dir):new string[0];
        }catch(Exception){yield break;}
        foreach(var f in files)yield return f;
        foreach(var sub in dirs){
            bool skip=true;
            try{skip=(File.GetAttributes(sub)&FileAttributes.ReparsePoint)!=0;}catch(Exception){}
            if(!skip)foreach(var f in FilesIn(sub,true))yield return f;
        }
    }
    bool indexing;
    async void IndexApps(){
        if(indexing)return;
        indexing=true;
        try{
            apps=await Task.Run(()=>{
                var list=new List<Hit>();
                foreach(var dir in new[]{custom,Environment.GetFolderPath(Environment.SpecialFolder.Programs),Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),downloads,Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Environment.GetFolderPath(Environment.SpecialFolder.Recent)}){
                    if(String.IsNullOrWhiteSpace(dir))continue;
                    bool programs=dir==custom||dir.EndsWith("Programs",StringComparison.OrdinalIgnoreCase)||dir==Environment.GetFolderPath(Environment.SpecialFolder.Programs)||dir==Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
                    if(!programs && Directory.Exists(dir)){
                        try{foreach(var folder in Directory.GetDirectories(dir).Take(400)){
                            string leaf=Path.GetFileName(folder);
                            if(!leaf.StartsWith("."))list.Add(new Hit(leaf,"Pasta","\uED6A",()=>Launch(folder)));
                        }}catch(Exception){}
                    }
                    foreach(var f in FilesIn(dir,programs).Take(2000)){
                        string ext=Path.GetExtension(f).ToLowerInvariant();
                        bool link=ext==".lnk"||ext==".url";
                        if(programs&&!link || ext==".ini" || ext==".tmp" || ext==".crdownload" || ext==".part")continue;
                        string name=link?Path.GetFileNameWithoutExtension(f):Path.GetFileName(f);
                        list.Add(new Hit(name,dir==custom?"Atalho":programs?"Aplicativo":"Arquivo",programs?"\uEA42":"\uECEB",()=>Launch(f)));
                    }
                }
                string engine=Path.GetDirectoryName(Wallpaper.Config);
                string exe=Path.Combine(engine,"wallpaper32.exe");
                string library=Path.GetFullPath(Path.Combine(engine,@"..\..\workshop\content\431960"));
                if(File.Exists(exe)&&Directory.Exists(library)){
                    foreach(string dir in Directory.GetDirectories(library)){
                        try{
                            string project=Path.Combine(dir,"project.json");
                            if(!File.Exists(project))continue;
                            var meta=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(project));
                            string name=Convert.ToString(meta["title"]);
                            if(!string.IsNullOrWhiteSpace(name))list.Add(new Hit(name,"Wallpaper · Monitor 1","\uEE4B",()=>Launch(exe,"-control openWallpaper -file \""+project+"\" -monitor 0")));
                        }catch(Exception){}
                    }
                }
                return list;
            });
            if(finder!=null && finder.IsVisible && selectedIndex==0 && query.Text.Length==0)Filter();
        }catch(Exception ex){Log("Índice: "+ex.Message);}
        finally{indexing=false;}
    }
    TextBlock Text(string label,double size,bool icon=false){
        return new TextBlock{Text=label,FontFamily=icon?mute.FontFamily:w.FontFamily,FontSize=size,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    Border Frame(UIElement content){
        var edge=new Border{Child=content,BorderThickness=new Thickness(1)};
        edge.SetResourceReference(Border.BorderBrushProperty,"Edge");
        edge.SetResourceReference(Border.BackgroundProperty,"Flyout");
        edge.SetResourceReference(Border.CornerRadiusProperty,"Radius8");
        return edge;
    }
    void BuildFinder(){
        finder=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,Topmost=true,SizeToContent=SizeToContent.Height,Width=Math.Min(640,w.Width-40),FontFamily=w.FontFamily};
        finder.Left=(w.Width-finder.Width)/2;finder.Top=Math.Max(50,(SystemParameters.WorkArea.Height-470)*.38);
        var stack=new StackPanel();
        var line=new DockPanel{Margin=new Thickness(18,14,18,14)};
        var lens=Text("\uF0D1",22,true);lens.SetResourceReference(TextBlock.ForegroundProperty,"Accent");line.Children.Add(lens);
        var esc=Text("ESC",11);esc.Foreground=Brushes.Silver;DockPanel.SetDock(esc,Dock.Right);line.Children.Add(esc);
        query=new TextBox{Background=Brushes.Transparent,Foreground=Brushes.White,CaretBrush=Brushes.White,BorderThickness=new Thickness(0),FontSize=18,MaxLength=300,Margin=new Thickness(12,0,12,0),VerticalContentAlignment=VerticalAlignment.Center};
        var holder=new Grid();var placeholder=Text("Busque apps, arquivos ou faça um cálculo",17);
        placeholder.Margin=query.Margin;placeholder.Foreground=Brushes.Gray;placeholder.IsHitTestVisible=false;
        holder.Children.Add(placeholder);holder.Children.Add(query);line.Children.Add(holder);
        stack.Children.Add(line);stack.Children.Add(new Border{Height=1,Background=(Brush)Theme["Edge"]});
        results=new StackPanel{Margin=new Thickness(7)};stack.Children.Add(results);
        hint=Text("",12);hint.Margin=new Thickness(18,5,18,12);hint.Foreground=Brushes.Silver;stack.Children.Add(hint);
        finder.Content=Frame(stack);
        query.TextChanged+=delegate{placeholder.Visibility=query.Text.Length==0?Visibility.Visible:Visibility.Collapsed;Filter();};
        finder.Deactivated+=delegate{if(finder.IsVisible)finder.Hide();};
        finder.PreviewKeyDown+=(s,e)=>{
            if(e.Key==K.Escape)finder.Hide();
            else if(e.Key==K.Down||e.Key==K.Up)Pick(selectedIndex+(e.Key==K.Down?1:-1));
            else if(e.Key==K.Enter){if(!e.IsRepeat)Execute(selectedIndex);}
            else return;
            e.Handled=true;
        };
    }
    void Search(){
        if(finder==null)BuildFinder();
        if(finder.IsVisible){finder.Hide();return;}
        panel.IsOpen=false;island.IsOpen=false;menu.IsOpen=false;
        query.Clear();Filter();finder.Show();Material(finder.Content as Border,"GlassFinder");EnterSurface((UIElement)finder.Content);finder.Activate();query.Focus();Keyboard.Focus(query);IndexApps();
    }
    void Execute(int n){
        if(n<0||n>=visible.Count)return;
        var chosen=visible[n];
        finder.Hide();
        try{chosen.run();}catch(Exception ex){MessageBox.Show(ex.Message,"Pesquisa");}
    }
    void Pick(int n){
        if(visible.Count==0)return;
        selectedIndex=(n+visible.Count)%visible.Count;
        for(int i=0;i<visible.Count;i++)((Border)results.Children[i]).Background=i==selectedIndex?(Brush)Theme["Selected"]:Brushes.Transparent;
    }
    static string Calculate(string q){
        try{
            q=q.TrimStart('=').Replace(',','.');
            if(q.Length>100)return null;
            var match=Regex.Match(q,@"^(\d+(?:\.\d+)?)\s*(mm|cm|m|km|in|kg|g|lb|mb|gb|c|f)\s+(?:em|para|to)\s+([a-z]+)$");
            if(match.Success){
                string a=match.Groups[2].Value,b=match.Groups[3].Value;
                double x=double.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
                if(a=="c"&&b=="f")return (x*1.8+32).ToString("0.####")+" °F";
                if(a=="f"&&b=="c")return ((x-32)/1.8).ToString("0.####")+" °C";
                foreach(var set in new[]{new Dictionary<string,double>{{"km",1000},{"m",1},{"cm",.01},{"mm",.001},{"in",.0254}},new Dictionary<string,double>{{"kg",1},{"g",.001},{"lb",.45359237}},new Dictionary<string,double>{{"gb",1000},{"mb",1}}})
                    if(set.ContainsKey(a)&&set.ContainsKey(b))return (x*set[a]/set[b]).ToString("0.######")+" "+b;
            }
            if(!Regex.IsMatch(q,@"^[\d.+*/() -]+$")||!Regex.IsMatch(q,@"[+*/-]"))return null;
            var v=Convert.ToDouble(new System.Data.DataTable().Compute(q,""));
            return double.IsNaN(v)||double.IsInfinity(v)?null:v.ToString("G12");
        }catch(Exception){return null;}
    }
    void Filter(){
        string raw=query.Text.Trim(),q=Simplify(raw);
        var hits=new List<Hit>{
            new Hit("Explorador de Arquivos","Aplicativo","\uED6A",()=>Launch("explorer.exe")),
            new Hit("YouTube Music","Música","\uEF83",()=>Launch("https://music.youtube.com/")),
            new Hit("Central de controle","Barra","\uEC9D",Center),
            new Hit("Downloads","Pasta","\uEC5A",()=>Launch(downloads)),
            new Hit("Wallpaper Engine","Personalizar","\uEE4B",()=>Launch("steam://run/431960")),
            new Hit("Agentes de IA","Sessões e projetos","\uF092",()=>OpenConfig(7)),
            new Hit("Central de configurações","Janelas","\uF0E6",()=>OpenConfig(0)),
            new Hit("Organizar janelas","Mosaico","\uEC14",()=>Tile(true)),
            new Hit("Restaurar janelas","Mosaico","\uEC14",Undo),
            new Hit("Configurar barra","Aparência","\uF0E6",Settings),
            new Hit("Meus atalhos","Personalizar","\uF1F8",()=>{Directory.CreateDirectory(custom);Launch(custom);}),
            new Hit("ChatGPT","IA","\uF092",()=>Launch("https://chatgpt.com/")),
            new Hit("Documentos","Pasta","\uED6A",()=>Launch(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))),
            new Hit("Bloco de Notas","Aplicativo","\uECEB",()=>Launch("notepad.exe")),
            new Hit("Área de transferência","Histórico do Windows","\uEB91",ClipboardHistory)
        };
        hits.Add(new Hit("Hardware Dashboard","Monitoramento · CPU GPU RAM Rede","\uEBF0",()=>OpenMonitor(false)));
        hits.Add(new Hit("Audio Visualizer","Espectro de áudio","\uEF83",()=>OpenMonitor(true)));
        hits.Add(new Hit("Quick Notes","Notas rápidas · Markdown","\uEEB9",()=>OpenProductivity(2)));
        hits.Add(new Hit("File Shelf","Prateleira de arquivos","\uED6A",()=>OpenProductivity(1)));
        hits.Add(new Hit("Workspaces","Salvar e organizar janelas","\uEC14",()=>OpenProductivity(0)));
        hits.Add(new Hit("Project Hub","Projetos · Desenvolvimento","\uED6A",()=>OpenDev(0)));
        hits.Add(new Hit("Portas locais","TCP · localhost","\uEC14",()=>OpenDev(1)));
        hits.Add(new Hit("Docker","Containers · CPU e RAM","\uEA42",()=>OpenDev(2)));
        hits.Add(new Hit("Git","Repositório e branch","\uED6A",()=>OpenConfig(9)));
        hits.Add(new Hit("Clipboard","Histórico de textos","\uEB91",()=>OpenConfig(10)));
        hits.Add(new Hit("Automações","Regras","\uEC9D",()=>OpenConfig(8)));
        hits.Add(new Hit("Perfis de ambiente","Configurações","\uEAE5",()=>OpenConfig(6)));
        hits.Add(new Hit("Modo automático","Perfis","\uEC9D",()=>SetManual(-1)));
        for(int i=0;i<environments.Length;i++){
            int n=i;hits.Add(new Hit("Perfil "+environments[i],"Ambiente","\uEAE5",()=>SetManual(n)));
        }
        visible=hits.Concat(apps).Where(h=>h.match.Contains(q)).OrderBy(h=>h.match.StartsWith(q)?0:1).GroupBy(h=>h.match).Select(g=>g.First()).Take(8).ToList();
        if(q!=""){
            var answer=Calculate(q);
            if(answer!=null)visible.Insert(0,new Hit(answer,"Copiar resultado","\uEB1F",()=>Clipboard.SetText(answer)));
            string escaped=Uri.EscapeDataString(raw);
            if(raw.Length>2 && char.IsLetter(raw[0]) && (raw[2]=='\\' || raw[2]=='/')&&raw[1]==':'&&!raw.Contains('"'))visible.Insert(0,new Hit(raw,"Abrir caminho","\uED6A",()=>Launch(raw)));
            var web=new[]{
                new Hit("Arquivos · "+raw,"Windows","\uED6A",()=>Launch("search-ms:query="+escaped)),
                new Hit("Google · "+raw,"Web","\uEDD5",()=>Launch("https://www.google.com/search?q="+escaped)),
                new Hit("YouTube · "+raw,"Web","\uF2D5",()=>Launch("https://www.youtube.com/results?search_query="+escaped))
            };
            visible=visible.Take(5).Concat(web).ToList();
        }
        results.Children.Clear();
        for(int i=0;i<visible.Count;i++){
            int n=i;var hit=visible[i];
            var row=new DockPanel();var glyph=Text(hit.glyph,18,true);glyph.Width=33;
            glyph.SetResourceReference(TextBlock.ForegroundProperty,"Accent");row.Children.Add(glyph);
            var tag=Text(hit.tag,12);tag.Margin=new Thickness(12,0,0,0);tag.Foreground=Brushes.Silver;
            DockPanel.SetDock(tag,Dock.Right);row.Children.Add(tag);row.Children.Add(Text(hit.title,15));
            var tile=new Border{Child=row,Height=42,Padding=new Thickness(12,0,12,0),Cursor=Cursors.Hand};
            tile.SetResourceReference(Border.CornerRadiusProperty,"Radius4");
            tile.MouseMove+=delegate{if(selectedIndex!=n)Pick(n);};tile.MouseLeftButtonUp+=delegate{Execute(n);};
            results.Children.Add(tile);
        }
        hint.Text="↑ ↓   Navegar       Enter   Abrir       Esc   Fechar                "+shortcut;
        Pick(0);
    }
    [DllImport("user32.dll")]static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
    static void ClipboardHistory(){
        keybd_event(0x5b,0,0,UIntPtr.Zero);keybd_event(0x56,0,0,UIntPtr.Zero);
        keybd_event(0x56,0,2,UIntPtr.Zero);keybd_event(0x5b,0,2,UIntPtr.Zero);
    }
}







