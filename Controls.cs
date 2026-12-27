using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;

partial class Bar {
    Action refreshPanel;
    void Launch(string target,string args=""){
        panel.IsOpen=false;
        try{Process.Start(new ProcessStartInfo(target,args){UseShellExecute=true});}
        catch(Exception){MessageBox.Show("Não foi possível abrir "+target+".","Central de controle");}
    }
    Button ActionButton(string icon,string text,Action run){
        var b=new Button{Style=(Style)w.FindResource(typeof(Button)),FontFamily=w.FontFamily,Margin=new Thickness(2),Padding=new Thickness(9,8,9,8)};
        var row=new DockPanel();
        if(icon!=""){
            var symbol=new TextBlock{Text=icon,FontFamily=mute.FontFamily,FontSize=17,VerticalAlignment=VerticalAlignment.Center};
            symbol.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
            row.Children.Add(symbol);
        }
        if(text!=""){
            row.Children.Add(new TextBlock{Text=text,Margin=new Thickness(7,0,0,0),TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        }
        b.Content=row;
        b.SetResourceReference(Button.BackgroundProperty,"Hover");
        b.Click+=delegate{run();};
        return b;
    }
    UniformGrid Row(int count){
        var row=new UniformGrid{Columns=count,Margin=new Thickness(-2,3,-2,3)};
        body.Children.Add(row);return row;
    }
    void Section(string name){
        var h=Line(name,12,"#BDB4AF");
        h.Margin=new Thickness(0,11,0,2);
    }
    static string ClockText(double seconds){
        var t=TimeSpan.FromSeconds(Math.Max(0,seconds));
        return t.ToString(seconds>=3600?@"h\:mm\:ss":@"m\:ss");
    }
    void ShowMusic(){
        BeginPanel(Btn("Choose"),"Reprodução");
        body.Width=346;
        var top=new DockPanel{Margin=new Thickness(0,10,0,10)};
        var cover=new Grid{Width=104,Height=104,Margin=new Thickness(0,0,16,0)};
        cover.SetResourceReference(Grid.BackgroundProperty,"Selected");
        var fallback=new TextBlock{FontFamily=mute.FontFamily,Text="\uEF83",FontSize=38,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        fallback.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
        var image=new Image{Stretch=Stretch.UniformToFill,ClipToBounds=true};
        cover.Children.Add(fallback);cover.Children.Add(image);top.Children.Add(cover);
        var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var source=new TextBlock{FontFamily=Label("Clock").FontFamily,FontSize=11,TextTrimming=TextTrimming.CharacterEllipsis};
        source.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
        var song=new TextBlock{Foreground=Brushes.White,FontSize=17,TextWrapping=TextWrapping.Wrap,MaxHeight=46,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,5,0,3)};
        var artist=new TextBlock{FontSize=13,Foreground=ColorOf("#C7C2BF"),TextTrimming=TextTrimming.CharacterEllipsis};
        info.Children.Add(source);info.Children.Add(song);info.Children.Add(artist);top.Children.Add(info);body.Children.Add(top);
        if(cfg.spectrum)playerBands=AddBands(body,40);
        var slider=new Slider{Style=volume.Style,IsMoveToPointEnabled=true,SmallChange=5,LargeChange=10,ToolTip="Posição da faixa"};
        body.Children.Add(slider);
        var time=new DockPanel();
        var at=new TextBlock{Foreground=ColorOf("#C7C2BF"),FontFamily=source.FontFamily,FontSize=11};
        var end=new TextBlock{Foreground=at.Foreground,FontFamily=source.FontFamily,FontSize=11,HorizontalAlignment=HorizontalAlignment.Right};
        time.Children.Add(at);time.Children.Add(end);body.Children.Add(time);
        string dragSong=null;
        slider.PreviewMouseLeftButtonDown+=delegate{dragSong=player.Song;};
        slider.PreviewMouseLeftButtonUp+=delegate{if(dragSong!=null){player.Seek(slider.Value,dragSong);dragSong=null;}};
        slider.LostMouseCapture+=delegate{if(dragSong!=null){player.Seek(slider.Value,dragSong);dragSong=null;}};
        slider.KeyUp+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Left||e.Key==System.Windows.Input.Key.Right||e.Key==System.Windows.Input.Key.Home||e.Key==System.Windows.Input.Key.End)player.Seek(slider.Value,player.Song);};
        slider.ValueChanged+=delegate{at.Text=ClockText(slider.Value);};
        var transport=Row(3);
        transport.Margin=new Thickness(50,9,50,6);
        foreach(var name in new[]{"Prev","Play","Next"}){
            var original=Btn(name);
            var button=new Button{Style=original.Style,FontFamily=mute.FontFamily,FontSize=21,Margin=new Thickness(2),Padding=new Thickness(5,9,5,9)};
            foreach(var prop in new[]{Button.ContentProperty,Button.IsEnabledProperty,Button.ToolTipProperty})
                button.SetBinding(prop,new System.Windows.Data.Binding(prop.Name){Source=original});
            if(name=="Play")button.SetResourceReference(Button.BackgroundProperty,"Action");
            button.Click+=delegate{original.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));player.Poll();};
            transport.Children.Add(button);
        }
        var hint=Line("",12,"#BDB4AF");
        var actions=Row(2);
        actions.Children.Add(ActionButton("\uEA42","Sessões",()=>{panel.IsOpen=false;player.Menu();}));
        actions.Children.Add(ActionButton("\uEF83","YouTube Music",()=>Launch("https://music.youtube.com/")));
        refreshPanel=delegate{
            player.Timeline();
            image.Source=player.Cover;fallback.Visibility=image.Source==null?Visibility.Visible:Visibility.Hidden;
            source.Text=String.IsNullOrWhiteSpace(player.Source)?"MÍDIA DO WINDOWS":player.Source;
            song.Text=String.IsNullOrWhiteSpace(player.Song)?"Sem faixa identificada":player.Song;
            song.ToolTip=song.Text;
            artist.Text=String.IsNullOrWhiteSpace(player.Artist)?"":player.Artist;
            time.Visibility=slider.Visibility=player.Length>0?Visibility.Visible:Visibility.Collapsed;
            if(!slider.IsMouseCaptureWithin){
                slider.IsEnabled=player.CanSeek;slider.Maximum=player.Length;
                slider.Value=player.Position;at.Text=ClockText(player.Position);end.Text=ClockText(player.Length);
            }
            hint.Text=player.Feedback!=""?player.Feedback:player.Source==""?"Inicie uma faixa no navegador ou escolha uma sessão.":player.Length==0?"Duração indisponível nesta sessão.":"";
            hint.Visibility=hint.Text==""?Visibility.Collapsed:Visibility.Visible;
        };
        var sound=Row(2);
        sound.Children.Add(ActionButton("\uEBF0",cfg.spectrum?"Desligar espectro":"Ativar espectro",()=>{SetSpectrum(!cfg.spectrum);ShowMusic();}));
        sound.Children.Add(ActionButton("\uEC9D","Visualizador",()=>OpenMonitor(true)));
        refreshPanel();panel.IsOpen=true;player.Poll();
    }
    void Power(string action,string option){
        panel.IsOpen=false;
        if(MessageBox.Show(action+" o computador agora? Salve seu trabalho antes de confirmar.","Energia",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        if(option=="sleep"){
            if(!System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend,false,false))MessageBox.Show("Suspensão indisponível.");
        }else Launch(System.IO.Path.Combine(Environment.SystemDirectory,"shutdown.exe"),option+" /t 0");
    }
    void Center(){
        BeginPanel(Btn("Center"),"Central de controle");body.Width=350;
        var audio=new DockPanel{Margin=new Thickness(0,9,0,3)};
        var toggle=new Button{Style=mute.Style,FontFamily=mute.FontFamily,FontSize=17,ToolTip="Silenciar / ativar"};
        toggle.SetBinding(Button.ContentProperty,new System.Windows.Data.Binding("Content"){Source=mute});
        toggle.Click+=delegate{mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
        audio.Children.Add(toggle);
        var level=new TextBlock{Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Width=42,TextAlignment=TextAlignment.Right};
        level.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Text"){Source=Label("Level")});
        DockPanel.SetDock(level,Dock.Right);audio.Children.Add(level);
        var vol=new Slider{Style=volume.Style,Maximum=100,IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center};
        vol.SetBinding(Slider.ValueProperty,new System.Windows.Data.Binding("Value"){Source=volume,Mode=System.Windows.Data.BindingMode.TwoWay});
        vol.SetBinding(Slider.IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=volume});
        audio.Children.Add(vol);body.Children.Add(audio);
        for(int n=0;n<2;n++){
            int flow=n;
            string name=flow==0?"Selecionar saída":"Selecionar entrada";
            try{var active=Outputs.List(flow).FirstOrDefault(x=>x.Item3);if(active!=null)name=active.Item2;}catch(Exception){}
            var button=ActionButton(n==0?"\uEE05":"\uEF50",name,()=>ShowOutputs(flow));
            button.ToolTip=(n==0?"Saída · ":"Entrada · ")+name;
            body.Children.Add(button);
        }
        Section("Áudio e ajustes rápidos");
        var links=Row(2);
        links.Children.Add(ActionButton("\uEC9D","Mixer de volume",Mixer));
        links.Children.Add(ActionButton("\uEACC","Bluetooth",()=>Launch("ms-settings:bluetooth")));
        links.Children.Add(ActionButton("\uF1BF","Tela e brilho",()=>Launch("ms-settings:display")));
        links.Children.Add(ActionButton("\uEF9C","Não incomodar",()=>Launch("ms-settings:notifications")));
        Section("Personalização");
        var options=Row(2);
        options.Children.Add(ActionButton("\uEE4B","Wallpaper Engine",()=>Launch("steam://run/431960")));
        options.Children.Add(ActionButton("\uF0E6","Configurações",()=>OpenConfig(0)));
        Section("Energia");
        var power=Row(3);
        power.Children.Add(ActionButton("\uEF75","Suspender",()=>Power("Suspender","sleep")));
        power.Children.Add(ActionButton("\uF080","Reiniciar",()=>Power("Reiniciar","/r")));
        power.Children.Add(ActionButton("\uF126","Desligar",()=>Power("Desligar","/s")));
        panel.IsOpen=true;
    }
}



