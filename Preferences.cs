using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using System.Web.Script.Serialization;
using K=System.Windows.Input.Key;

partial class Bar {
    Window config;
    StackPanel pane,nav;
    ScrollViewer scroll;
    TextBlock feedback;
    int page;
    string[] pages={"Janelas","Aparência","Barra superior","Dock","Widgets","Atalhos","Perfis","Agentes de IA","Automações","Git","Clipboard","Desenvolvimento","Produtividade","Monitoramento"};
    string[] pageIcons={"\uEC14","\uEE4B","\uEC9D","\uEA42","\uEB27","\uF1F8","\uEAE5","\uF092","\uEC9D","\uED6A","\uEB91","\uEC14","\uEEB9","\uEBF0"};
    string[] orderable={"CpuBox","GpuBox","RamBox","NetBox","AudioBox","RgbBox","Center","Clock"};
    void ApplyOrder(){
        var group=(StackPanel)w.FindName("RightGroup");
        if(!cfg.order.Contains("RgbBox")&&cfg.order.Contains("Center"))cfg.order.Insert(cfg.order.IndexOf("Center"),"RgbBox");
        cfg.order=cfg.order.Where(s=>orderable.Contains(s)).Concat(orderable).Distinct().ToList();
        foreach(var key in cfg.order){
            var element=(UIElement)w.FindName(key);group.Children.Remove(element);group.Children.Add(element);
        }
    }
    Rect WidgetArea(){
        var r=Display(cfg.widgetMonitor).WorkingArea;
        double scale=SystemParameters.PrimaryScreenWidth/GetSystemMetrics(0);
        return new Rect(r.Left*scale,r.Top*scale,r.Width*scale,r.Height*scale);
    }
    TextBlock Caption(string text,int size=13,bool muted=false){
        var t=Text(text,size);if(muted)t.Foreground=ColorOf("#BDB7B4");
        t.TextWrapping=TextWrapping.Wrap;return t;
    }
    Button Flat(string text,Action click,bool primary=false){
        var b=new Button{Style=(Style)w.FindResource(typeof(Button)),Content=text,Padding=new Thickness(13,9,13,9),Margin=new Thickness(0,2,7,2),FontFamily=w.FontFamily,FontSize=13,HorizontalContentAlignment=HorizontalAlignment.Center};
        b.SetResourceReference(Button.BackgroundProperty,primary?"Action":"Hover");
        b.Click+=delegate{try{click();}catch(Exception e){Log(e.ToString());MessageBox.Show(e.Message,"Configurações");}};
        return b;
    }
    StackPanel Strip(params UIElement[] items){
        var p=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,3,0,3)};
        foreach(var item in items)p.Children.Add(item);
        return p;
    }
    StackPanel Group(string name){
        var inner=new StackPanel();
        var title=Caption(name,15);title.FontWeight=FontWeights.SemiBold;title.Margin=new Thickness(0,0,0,9);
        inner.Children.Add(title);
        var card=Frame(inner);card.Padding=new Thickness(18,14,18,14);card.Margin=new Thickness(0,0,0,12);
        pane.Children.Add(card);return inner;
    }
    CheckBox Switch(Panel p,string text,bool initial,Action<bool> on){
        var b=new CheckBox{Content=text,IsChecked=initial,Style=(Style)w.FindResource(typeof(CheckBox)),FontFamily=w.FontFamily,FontSize=14,Foreground=Brushes.White,Margin=new Thickness(0,7,0,7)};
        b.Click+=delegate{
            try{on(b.IsChecked==true);}
            catch(Exception ex){b.IsChecked=b.IsChecked!=true;Log(ex.ToString());MessageBox.Show(ex.Message,"Configurações");}
        };
        p.Children.Add(b);return b;
    }
    void Range(Panel p,string name,int min,int max,int value,string suffix,Action<int> changed){
        var row=new DockPanel{Margin=new Thickness(0,7,0,7)};
        var label=Caption(name,14);label.Width=176;row.Children.Add(label);
        var output=Caption(value+suffix);output.TextAlignment=TextAlignment.Right;output.Width=72;output.FontFamily=Label("Clock").FontFamily;
        DockPanel.SetDock(output,Dock.Right);row.Children.Add(output);
        var slider=new Slider{Style=volume.Style,Minimum=min,Maximum=max,Value=value,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
        slider.ValueChanged+=delegate{output.Text=(int)slider.Value+suffix;changed((int)slider.Value);};
        slider.LostMouseCapture+=delegate{SaveConfig();};slider.KeyUp+=delegate{SaveConfig();};
        row.Children.Add(slider);p.Children.Add(row);
    }
    void OpenConfig(int index){
        menu.IsOpen=false;panel.IsOpen=false;island.IsOpen=false;
        if(config==null){
            var area=SystemParameters.WorkArea;
            config=new Window{Title="Central de configurações",FontFamily=w.FontFamily,FontSize=14,Foreground=Brushes.White,Width=Math.Min(972,area.Width-20),Height=Math.Min(756,area.Height-20),MinWidth=760,MinHeight=470,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.CanResizeWithGrip,WindowStartupLocation=WindowStartupLocation.CenterScreen,ShowActivated=!testing};
            if(testing)config.Opacity=0;
            config.Resources[typeof(ScrollBar)]=w.FindResource(typeof(ScrollBar));
            config.SetResourceReference(Window.BackgroundProperty,"Surface");
            var layout=new DockPanel();layout.SetResourceReference(Panel.BackgroundProperty,"Surface");
            var titlebar=new DockPanel{Height=48,Background=Brushes.Transparent,LastChildFill=true};
            var close=Flat("✕",()=>config.Close());var minimize=Flat("—",()=>config.WindowState=WindowState.Minimized);
            foreach(var b in new[]{close,minimize}){DockPanel.SetDock(b,Dock.Right);b.Background=Brushes.Transparent;titlebar.Children.Add(b);}
            var title=Caption("Central de configurações",14);title.Margin=new Thickness(20,0,0,0);titlebar.Children.Add(title);
            titlebar.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)config.DragMove();};
            DockPanel.SetDock(titlebar,Dock.Top);layout.Children.Add(titlebar);
            var line=new Border{Height=1};line.SetResourceReference(Border.BackgroundProperty,"Edge");DockPanel.SetDock(line,Dock.Top);layout.Children.Add(line);
            nav=new StackPanel{Width=182,Margin=new Thickness(12,22,12,0)};
            var rail=new Border{Child=new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},BorderThickness=new Thickness(0,0,1,0)};rail.SetResourceReference(Border.BorderBrushProperty,"Edge");layout.Children.Add(rail);
            pane=new StackPanel{Margin=new Thickness(28,20,28,20)};
            scroll=new ScrollViewer{Content=pane,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};layout.Children.Add(scroll);
            config.Content=layout;config.PreviewKeyDown+=(s,e)=>{if(e.Key==K.Escape)config.Close();};
            config.Closing+=(sender,args)=>{if(!LeaveNotes())args.Cancel=true;};
            config.Closed+=delegate{ClearToolViews();pane.Children.Clear();config=null;feedback=null;SaveConfig();};
        }
        Navigate(index);
        if(config.WindowState==WindowState.Minimized)config.WindowState=WindowState.Normal;
        if(!config.IsVisible)config.Show();
        if(!testing)config.Activate();RefreshDev();
    }
    void Navigate(int index){
        if(!LeaveNotes())return;
        config.Topmost=false;
        ClearToolViews();aiRows=null;flowStatus=null;page=index;nav.Children.Clear();pane.Children.Clear();feedback=null;scroll.ScrollToTop();
        for(int i=0;i<pages.Length;i++){
            int n=i;
            var b=ActionButton(pageIcons[i],pages[i],()=>Navigate(n));
            b.Padding=new Thickness(12,11,12,11);b.Margin=new Thickness(0,0,0,5);
            
            if(n==page)b.SetResourceReference(Button.BackgroundProperty,"Selected");else b.Background=Brushes.Transparent;
            nav.Children.Add(b);
        }
        var head=Caption(page==14?"Posições":pages[page],25);head.FontFamily=Label("Clock").FontFamily;head.Margin=new Thickness(0,0,0,17);pane.Children.Add(head);
        switch(page){
            case 0:WindowsPage();break;
            case 1:ColorsPage();break;
            case 2:ToolbarPage();break;
            case 3:DockPage();break;
            case 4:CardsPage();break;
            case 5:KeysPage();break;
            case 6:ProfilesPage();break;
            case 7:AgentPage();break;
            case 8:AutomationPage();break;
            case 9:GitPage();break; case 10:ClipPage();break; case productivityPage:ProductivityPage();break; case monitorPage:MonitorPage();break; case 14:PositionsPage();break; case devPage:DevPage();break;
        }
    }
    void SelectMonitor(Panel parent,int index,Action<int> changed){
        var row=new WrapPanel();
        var all=Displays();
        for(int i=0;i<all.Length;i++){
            int n=i;var bounds=all[i].Bounds;
            row.Children.Add(Flat("Monitor "+(i+1)+"   ·   "+bounds.Width+" × "+bounds.Height,()=>{changed(n);SaveConfig();Navigate(page);},i==index));
        }
        parent.Children.Add(row);
    }
    void WindowsPage(){
        var items=Eligible();var screen=Display(cfg.monitor);
        var group=Group("Distribuição   ·   "+items.Count+" janelas compatíveis");
        SelectMonitor(group,cfg.monitor,n=>{automatic=false;cfg.monitor=n;previousSet="";});
        var choices=new UniformGrid{Columns=4,Margin=new Thickness(0,9,0,8)};
        var previews=new List<Canvas>();
        for(int i=0;i<4;i++){
            int n=i;var canvas=new Canvas{Width=106,Height=62};previews.Add(canvas);
            var title=Caption(layouts[i]);title.HorizontalAlignment=HorizontalAlignment.Center;title.Margin=new Thickness(0,5,0,0);
            var contents=new StackPanel();contents.Children.Add(canvas);contents.Children.Add(title);
            var button=Flat("",()=>{cfg.mode=n;SaveConfig();Navigate(0);},i==cfg.mode);
            button.Content=contents;button.Padding=new Thickness(3,8,3,8);choices.Children.Add(button);
        }
        group.Children.Add(choices);
        Action draw=()=>{
            for(int i=0;i<4;i++){
                var canvas=previews[i];canvas.Children.Clear();
                var rect=screen.WorkingArea;
                int count=items.Count<2?3:items.Count;
                foreach(var region in Zones(rect,count,i,cfg.gap,cfg.ratio)){
                    var zone=new Border{Width=Math.Max(1,106.0*region.Width/rect.Width-1.5),Height=Math.Max(1,62.0*region.Height/rect.Height-1.5),Opacity=i==cfg.mode?.96:.65};
                    zone.SetResourceReference(Border.BackgroundProperty,i==cfg.mode?"Accent":"Edge");
                    if(i!=cfg.mode)zone.Background=ColorOf("#A6A19D");
                    Canvas.SetLeft(zone,106.0*(region.X-rect.X)/rect.Width);Canvas.SetTop(zone,62.0*(region.Y-rect.Y)/rect.Height);
                    canvas.Children.Add(zone);
                }
            }
        };draw();
        Range(group,"Espaçamento",0,48,cfg.gap," px",n=>{cfg.gap=n;draw();});
        if(cfg.mode==0)Range(group,"Área principal",30,70,cfg.ratio,"%",n=>{cfg.ratio=n;draw();});
        var actions=Strip(Flat("Organizar agora",()=>Tile(true),true),Flat("Restaurar posições",()=>{Undo();Navigate(0);}),Flat("Atualizar prévia",()=>Navigate(0)));
        group.Children.Add(actions);
        feedback=Caption(tileMessage,12,true);feedback.Margin=new Thickness(0,6,0,0);group.Children.Add(feedback);
        var behavior=Group("Comportamento");
        Switch(behavior,"Mosaico automático nesta sessão",automatic,on=>{automatic=on;if(on)Tile(true);else Report("Modo flutuante. As posições atuais foram mantidas.");});
        Switch(behavior,"Realçar a borda da janela ativa",cfg.border,on=>{cfg.border=on;Borders();SaveConfig();});
        behavior.Children.Add(Caption("O modo automático reorganiza ao abrir, minimizar ou fechar janelas. Restaurar desliga o modo automático.",13,true));
        var rules=Group("Aplicativos em modo flutuante");
        rules.Children.Add(Caption("Separe os executáveis por vírgula, como Discord.exe, chrome.exe.",13,true));
        var field=new TextBox{Text=cfg.skip,Padding=new Thickness(8),Background=(Brush)Theme["Surface"],Foreground=Brushes.White,CaretBrush=Brushes.White,Margin=new Thickness(0,9,0,6),BorderBrush=(Brush)Theme["Edge"]};
        rules.Children.Add(field);
        rules.Children.Add(Strip(Flat("Salvar exceções",()=>{
            cfg.skip=field.Text;SaveConfig();
            var keep=Eligible().Select(x=>x.h).ToList();
            foreach(var item in items)if(!keep.Contains(item.h)&&originals.ContainsKey(item.h))UndoOne(item.h);
            Navigate(0);
        })));
        var names=Group("Janelas compatíveis · "+items.Count);
        foreach(var item in items){
            var row=new DockPanel();var label=Caption(item.title);label.TextWrapping=TextWrapping.NoWrap;label.MaxWidth=390;label.HorizontalAlignment=HorizontalAlignment.Left;
            var lead=Flat("Principal",()=>{sequence.Remove(item.h);sequence.Insert(0,item.h);cfg.mode=0;SaveConfig();Tile(true);Navigate(0);});
            DockPanel.SetDock(lead,Dock.Right);row.Children.Add(lead);
            string exe=AppName(item);
            if(exe!=""){
                var exclude=Flat("Ignorar",()=>{cfg.skip=(cfg.skip+", "+exe).Trim(' ',',');SaveConfig();foreach(var match in items.Where(x=>AppName(x)==exe))if(originals.ContainsKey(match.h))UndoOne(match.h);Navigate(0);});
                DockPanel.SetDock(exclude,Dock.Right);row.Children.Add(exclude);
            }
            row.Children.Add(label);names.Children.Add(row);
        }
    }
}








