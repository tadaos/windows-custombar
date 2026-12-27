using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Web.Script.Serialization;
using Microsoft.Win32;

partial class Bar {
    void ColorsPage(){
        var box=Group("Tema");
        Switch(box,"Usar a paleta do Wallpaper Engine",adaptive,v=>{adaptive=v;Tint(true);SaveLook();nextCheck=DateTime.MinValue;CheckWallpaper();Navigate(1);});
        DynamicOptions(box);Switch(box,"Cantos retos",square,v=>{square=v;Corners();SaveLook();});
        EffectsPage();
        var samples=Group("Cor de destaque");
        var swatches=new WrapPanel();
        foreach(string hex in new[]{"#34D399","#67E8F9","#93C5FD","#C4B5FD","#F9A8D4","#FDBA74","#FDE68A","#E7E5E4"}){
            string choice=hex;
            var swatch=Flat("",()=>{adaptive=false;cfg.accent=choice=="#34D399"?"":choice;SaveConfig();SaveLook();Tint(true);Navigate(1);});
            swatch.Content=new Border{Width=36,Height=27,Background=ColorOf(hex)};swatch.ToolTip=choice;swatch.Padding=new Thickness(5);swatches.Children.Add(swatch);
        }
        samples.Children.Add(swatches);samples.Children.Add(Caption("Escolher uma cor fixa desativa a adaptação ao wallpaper.",13,true));
        var view=Group("Prévia ao vivo");
        var demo=Strip(Text("\uEF83",23,true),Caption("    YouTube Music      "),Flat("▶",()=>{},true),Caption("       CPU   14%       RAM   52%       18:24"));
        ((TextBlock)demo.Children[0]).SetResourceReference(TextBlock.ForegroundProperty,"Accent");
        var strip=Frame(demo);strip.Padding=new Thickness(14);strip.SetResourceReference(Border.BackgroundProperty,"Surface");view.Children.Add(strip);
    }
    void SetVisible(string id,bool enabled){
        if(enabled)hidden.Remove(id);else hidden.Add(id);
        Layout();tick=0;
        if(!testing)File.WriteAllLines(path,hidden);
    }
    void ToolbarPage(){
        var group=Group("Visibilidade");
        Switch(group,"Player de música",!hidden.Contains("Music"),v=>SetVisible("Music",v));
        Switch(group,"Dynamic Island",!hidden.Contains("Island"),v=>{SetVisible("Island",v);StopIsland();if(v)StartIsland();});
        var order=Group("Ordem da esquerda para a direita");
        foreach(string id in cfg.order.ToArray()){
            int index=cfg.order.IndexOf(id);
            var row=new DockPanel();
            Action<int> move=n=>{
                cfg.order.Remove(id);cfg.order.Insert(index+n,id);ApplyOrder();SaveConfig();Navigate(2);
            };
            var right=Flat("→",()=>move(1));right.IsEnabled=index<cfg.order.Count-1;
            var left=Flat("←",()=>move(-1));left.IsEnabled=index>0;
            foreach(var b in new[]{right,left}){DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);}
            if(id=="Center")row.Children.Add(Caption("Central de controle"));
            else Switch(row,captions[Array.IndexOf(widgets,id)],!hidden.Contains(id),v=>SetVisible(id,v)).Margin=new Thickness(0,7,14,7);
            order.Children.Add(row);
        }
        order.Children.Add(Strip(Flat("Restaurar ordem",()=>{cfg.order.Clear();ApplyOrder();SaveConfig();Navigate(2);}),Flat("Mais opções da ilha",()=>{config.Hide();Settings();})));
    }
    void DesktopOption(Panel p,string name,bool initial,Action<bool> set){
        Switch(p,name,initial,v=>{set(v);SaveDesktop();BuildDesktop();});
    }
    void DockPage(){
        var group=Group("Dock inferior");
        DesktopOption(group,"Mostrar dock",opt.Dock,v=>opt.Dock=v);
        DesktopOption(group,"Recolher quando uma janela ocupar o espaço",opt.Auto,v=>opt.Auto=v);
        DesktopOption(group,"Exibir aplicativos abertos",opt.Windows,v=>opt.Windows=v);
        Switch(group,"Ampliar ícones próximos ao cursor",cfg.zoom,on=>{cfg.zoom=on;SaveConfig();Navigate(3);});
        if(cfg.zoom){
            Range(group,"Ampliação",10,40,cfg.zoomAmount,"%",v=>cfg.zoomAmount=v);
            if(!Motion)group.Children.Add(Caption("Ative as animações da interface e do Windows para ver a ampliação.",13,true));
        }
        var favorites=Group("Favoritos");
        favorites.Children.Add(Caption("Arraste aplicativos e atalhos para o dock ou use o botão direito em um ícone aberto.",13,true));
        foreach(string pin in opt.Pins.ToArray()){
            int i=opt.Pins.IndexOf(pin);
            var remove=Flat("Desafixar",()=>{Favorite(pin,false);Navigate(3);});
            var up=Flat("←",()=>{opt.Pins.RemoveAt(i);opt.Pins.Insert(i-1,pin);SaveDesktop();signature=null;Navigate(3);});
            up.IsEnabled=i>0;
            var name=Caption(Path.GetFileNameWithoutExtension(pin));name.Width=280;
            favorites.Children.Add(Strip(name,up,remove));
        }
    }
    void CardsPage(){
        var group=Group("Área de trabalho");
        DesktopOption(group,"Exibir widgets",opt.Widgets,v=>opt.Widgets=v);
        SelectMonitor(group,cfg.widgetMonitor,n=>{cfg.widgetMonitor=n;PlaceCards();});
        DesktopOption(group,"Alinhar à direita",opt.Right,v=>{opt.Right=v;cfg.positions.Clear();SaveConfig();});
        group.Children.Add(Strip(Flat("Ajustar posições",()=>Navigate(14),true),Flat("Restaurar alinhamento",()=>{cfg.positions.Clear();SaveConfig();PlaceCards();})));
        var list=Group("Widgets");
        DesktopOption(list,"Relógio",opt.Clock,v=>opt.Clock=v);
        DesktopOption(list,"AI agents",opt.Agents,v=>opt.Agents=v);
        DesktopOption(list,"Calendário",opt.Calendar,v=>opt.Calendar=v);
        DesktopOption(list,"Música e áudio",opt.Music,v=>opt.Music=v);
        DesktopOption(list,"Desempenho",opt.Stats,v=>opt.Stats=v);
        DesktopOption(list,"Armazenamento",opt.Disk,v=>opt.Disk=v);
        DesktopOption(list,"Tarefas",opt.Tasks,v=>opt.Tasks=v);
        list.Children.Add(Strip(Flat("Editar tarefas",()=>EditDesktop(false)),Flat("Cidade e clima",()=>EditDesktop(true))));
    }
    void FreezeCards(){
        var area=WidgetArea();
        foreach(var card in cards)if(!cfg.positions.ContainsKey((string)card.Tag))
            cfg.positions[(string)card.Tag]=new[]{(int)(card.Left-area.Left),(int)(card.Top-area.Top)};
    }
    void PositionsPage(){
        pane.Children.Add(Strip(Flat("← Widgets",()=>Navigate(4)),Flat("Restaurar alinhamento",()=>{cfg.positions.Clear();SaveConfig();PlaceCards();Navigate(14);})));
        var area=WidgetArea();
        if(cards.Count==0)pane.Children.Add(Caption("Ative os widgets para posicioná-los."));
        foreach(var win in cards){
            string id=win.Tag.ToString();
            var group=Group(id);
            int[] xy={(int)(win.Left-area.Left),(int)(win.Top-area.Top)};
            Range(group,"Horizontal",0,Math.Max(1,(int)(area.Width-win.ActualWidth)),xy[0]," px",n=>{FreezeCards();xy[0]=n;cfg.positions[id]=xy;PlaceCards();});
            Range(group,"Vertical",0,Math.Max(1,(int)(area.Height-win.ActualHeight)),xy[1]," px",n=>{FreezeCards();xy[1]=n;cfg.positions[id]=xy;PlaceCards();});
        }
    }
    void KeysPage(){
        var group=Group("Atalhos globais");
        var row=new WrapPanel();
        string[] combos={"Ctrl + Alt + Shift","Win + Alt + Shift","Desativados"};
        for(int i=0;i<combos.Length;i++){
            int n=i;row.Children.Add(Flat(combos[i],()=>{cfg.keys=n;BindKeys();SaveConfig();Navigate(5);},i==cfg.keys));
        }
        group.Children.Add(row);
        string[] labels={"Configurações","Organizar agora","Restaurar posições","Trocar com anterior","Trocar com próxima","Ampliar principal","Reduzir principal"};
        for(int i=0;i<labels.Length;i++){
            var text=Caption(labels[i],14);text.Width=250;
            group.Children.Add(Strip(text,Caption(assigned.Contains(1680+i)?combos[cfg.keys]+" + "+keyNames[i]:cfg.keys==2?"Desativado":"Indisponível",13,true)));
        }
        group.Children.Add(Strip(Caption("Launcher     "+shortcut,14)));
        var guide=Group("Como usar");
        guide.Children.Add(Caption("Com uma janela em foco, use as setas laterais para trocar sua posição. As setas verticais ajustam o painel principal em passos de 5%.",14,true));
    }
    class Profile {
        public int version=1;
        public Prefs config;
        public bool adaptive,square;
        public string[] disabled;
        public bool[] flags;
    }
    void ExportProfile(){
        var file=new SaveFileDialog{Filter="Configurações JSON|*.json",FileName="meu-desktop.json"};
        if(file.ShowDialog(config)!=true)return;
        var p=new Profile{config=cfg,adaptive=adaptive,square=square,disabled=hidden.Where(x=>widgets.Contains(x)||x=="Island").ToArray(),
            flags=new[]{opt.Dock,opt.Auto,opt.Windows,opt.Widgets,opt.Right,opt.Clock,opt.Calendar,opt.Agents,opt.Music,opt.Stats,opt.Disk,opt.Tasks}};
        File.WriteAllText(file.FileName,new JavaScriptSerializer().Serialize(p));
    }
    void ImportProfile(){
        var file=new OpenFileDialog{Filter="Configurações JSON|*.json"};
        if(file.ShowDialog(config)!=true)return;
        if(new FileInfo(file.FileName).Length>131072)throw new InvalidDataException("Arquivo grande demais.");
        var p=new JavaScriptSerializer().Deserialize<Profile>(File.ReadAllText(file.FileName));
        if(p==null||p.version!=1||p.config==null||p.disabled==null||p.flags==null||p.flags.Length!=12)throw new InvalidDataException("Perfil inválido.");
        Validate(p.config);automatic=false;
        cfg=p.config;adaptive=p.adaptive;square=p.square;
        var f=p.flags;opt.Dock=f[0];opt.Auto=f[1];opt.Windows=f[2];opt.Widgets=f[3];opt.Right=f[4];opt.Clock=f[5];opt.Calendar=f[6];opt.Agents=f[7];opt.Music=f[8];opt.Stats=f[9];opt.Disk=f[10];opt.Tasks=f[11];
        foreach(var key in widgets.Concat(new[]{"Island"})){if(p.disabled.Contains(key))hidden.Add(key);else hidden.Remove(key);}
        ApplyOrder();Corners();Tint(true);Layout();BindKeys();BuildDesktop();ApplyGlass();StopIsland();StartIsland();Borders();
        SaveConfig();SaveLook();SaveDesktop();File.WriteAllLines(path,hidden);Navigate(6);
    }
    void ProfilesPage(){
        EnvironmentPanel();
        var card=Group("Perfis locais");
        card.Children.Add(Caption("Salve ou carregue a aparência, os layouts, os atalhos e a visibilidade dos componentes. O modo automático permanece desligado ao importar.",14,true));
        card.Children.Add(Strip(Flat("Exportar perfil",ExportProfile,true),Flat("Importar perfil",ImportProfile)));
        var start=Group("Inicialização");
        string folder=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        string link=Path.Combine(folder,"WindowsCustom-Bar.lnk");
        Switch(start,"Iniciar com o Windows",File.Exists(link),v=>{
            if(testing)return;
            if(v){
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic item=shell.CreateShortcut(link);
                item.TargetPath=System.Reflection.Assembly.GetExecutingAssembly().Location;item.WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory;item.Save();
            }else if(File.Exists(link))File.Delete(link);
        });
        start.Children.Add(Caption("A inicialização é específica deste computador e fica fora dos perfis.",13,true));
    }
}






