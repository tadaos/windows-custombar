using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Bar {
    bool rgbBusy,rgbFollow;
    Color? rgbSample,rgbSent;
    string rgbMessage="Escolha as peças e clique em Aplicar.";
    bool RgbWallpaper {get{return rgbFollow&&cfg.rgbMode==2;}}
    static string RgbCode(Color c){return String.Format("#{0:X2}{1:X2}{2:X2}",c.R,c.G,c.B);}
    int RgbBoost {
        get{return cfg.rgbMode==2?cfg.rgbWallpaperBoost:cfg.rgbMode==1?cfg.rgbThemeBoost:0;}
        set{if(cfg.rgbMode==2)cfg.rgbWallpaperBoost=value;else if(cfg.rgbMode==1)cfg.rgbThemeBoost=value;}
    }
    // Interpolate HSV saturation toward 100%, preserving hue and peak channel.
    // Avoid amplifying tiny hue fluctuations in nearly neutral frames.
    static Color BoostRgb(Color c,int amount){
        int high=Math.Max(c.R,Math.Max(c.G,c.B)),low=Math.Min(c.R,Math.Min(c.G,c.B));
        if(amount==0||high-low<5||low==0)return c;
        double sat=1.0-(low/(double)high)*(1-amount/100.0);
        return RgbPicker.Hsv(System.Drawing.Color.FromArgb(c.R,c.G,c.B).GetHue(),sat,high/255.0);
    }
    Color? RgbSource(){
        return cfg.rgbMode==2?rgbSample??liveColor??lastAccent:
            cfg.rgbMode==1?((SolidColorBrush)Theme["Accent"]).Color:(Color)ColorConverter.ConvertFromString(cfg.rgbHex);
    }
    Color? RgbChoice(){
        var c=RgbSource();
        if(!c.HasValue)return null;
        var a=BoostRgb(c.Value,RgbBoost);double k=cfg.rgbLevel/100.0;
        return Color.FromRgb((byte)Math.Round(a.R*k),(byte)Math.Round(a.G*k),(byte)Math.Round(a.B*k));
    }
    void RgbRefresh(){
        if(panel.IsOpen&&panel.PlacementTarget==Btn("RgbBox")&&refreshPanel!=null)refreshPanel();
    }
    void RgbTick(){
        RgbRefresh();
        if(!rgbFollow||rgbBusy)return;
        var c=RgbChoice();
        if(c.HasValue&&c!=rgbSent)RgbSend(c.Value,false);
    }
    static string PushRgb(int mask,Color color,bool rainbow,bool force){
        var errors=new List<string>();
        if((mask&1)!=0)try{CabinetRgb.Apply(color,rainbow,true);}
        catch(Exception e){errors.Add("Fans e AK620 · "+e.Message);}
        if((mask&6)!=0){
            foreach(int bit in new[]{2,4}){
                if((mask&bit)==0)continue;
                try{
                    using(var sdk=new LocalRgb()){
                        sdk.Connect();sdk.Apply(bit==2,color,rainbow,true,force);
                    }
                }catch(System.Net.Sockets.SocketException){errors.Add("OpenRGB indisponível. Inicie o serviço e tente novamente.");break;}
                catch(Exception e){errors.Add((bit==2?"RAM":"GPU")+" · "+e.Message);}
            }
        }
        return String.Join("  ",errors);
    }
    async void RgbSend(Color c,bool rainbow){
        if(testing||rgbBusy||exiting)return;
        int mask=cfg.rgbMask;bool force=!rgbFollow||!rgbSent.HasValue;
        if(mask==0)return;
        rgbBusy=true;rgbMessage="Aplicando…";RgbRefresh();
        try{
            string error=await Task.Run(()=>PushRgb(mask,c,rainbow,force));
            if(error!=""){rgbFollow=false;rgbMessage=error;Log("RGB "+error);return;}
            rgbSent=rainbow?(Color?)null:c;
            var dot=(System.Windows.Shapes.Ellipse)w.FindName("RgbDot");
            if(rainbow)dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"Accent");
            else dot.Fill=new SolidColorBrush(c);
            rgbMessage=rainbow?"Arco-íris solicitado.":(rgbFollow?"Sincronizando · ":"Aplicado · ")+RgbCode(c);
        }catch(Exception e){rgbFollow=false;rgbMessage=e.Message;Log("RGB "+e);}
        finally{rgbBusy=false;RgbRefresh();}
    }
    async void StartRgbService(){
        if(testing||rgbBusy)return;
        rgbBusy=true;rgbMessage="Iniciando OpenRGB…";RgbRefresh();
        try{
            int code=await Task.Run(delegate{
                var info=new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory,"sc.exe"),"start OpenRGB"){
                    UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden};
                using(var p=Process.Start(info)){p.WaitForExit();return p.ExitCode;}
            });
            await Task.Delay(1800);
            rgbMessage=code==0||code==1056?"Serviço iniciado. Clique em Aplicar.":"Falha ao iniciar OpenRGB · "+code;
        }catch(Exception e){rgbMessage=e.Message;}
        finally{rgbBusy=false;RgbRefresh();}
    }
    void ShowRgb(){
        BeginPanel(Btn("RgbBox"),"Iluminação RGB");body.Width=326;
        var box=body;
        var tabs=Row(3);
        var preview=new Border{Height=40,CornerRadius=new CornerRadius(8),Margin=new Thickness(0,7,0,6)};
        var hex=new TextBox{Text=cfg.rgbHex,MaxLength=7,Padding=new Thickness(8,5,8,5),Width=100,
            FontFamily=Label("Clock").FontFamily,Foreground=Brushes.White,CaretBrush=Brushes.White,
            Background=(Brush)Theme["Surface"],BorderBrush=(Brush)Theme["Edge"]};
        var hints=new TextBlock{Foreground=ColorOf("#CDC8C6"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};
        var swatches=new System.Windows.Controls.Primitives.UniformGrid{Columns=9,Margin=new Thickness(-2,5,-2,3)};
        var buttons=new Button[3];
        Action changed=delegate{
            rgbFollow=false;rgbMessage="Prévia · clique em Aplicar.";SaveConfig();RgbRefresh();
        };
        string[] labels={"Fixa","Tema","Wallpaper"};
        for(int i=0;i<3;i++){
            int j=i;
            var b=Flat(labels[i],()=>{cfg.rgbMode=j;hex.Text=cfg.rgbHex;changed();});
            b.Margin=new Thickness(2);b.Padding=new Thickness(3,8,3,8);
            tabs.Children.Add(b);buttons[i]=b;
        }
        var picker=new RgbPicker();
        picker.SetColor((Color)ColorConverter.ConvertFromString(cfg.rgbHex));
        box.Children.Add(picker);
        var field=new DockPanel{Margin=new Thickness(0,3,0,3)};
        preview.Width=56;preview.Height=30;preview.Margin=new Thickness(0,0,8,0);
        field.Children.Add(preview);field.Children.Add(hex);field.Children.Add(hints);
        box.Children.Add(field);box.Children.Add(swatches);
        bool picking=false;
        picker.Preview=color=>{
            picking=true;
            try{cfg.rgbHex=RgbCode(color);hex.Text=cfg.rgbHex;}
            finally{picking=false;}
            rgbFollow=false;rgbMessage="Prévia · clique em Aplicar.";RgbRefresh();
        };
        picker.Commit=SaveConfig;
        Func<bool> valid=()=>System.Text.RegularExpressions.Regex.IsMatch(hex.Text,"^#[0-9a-fA-F]{6}$");
        hex.TextChanged+=delegate{
            if(picking)return;
            if(valid()){
                cfg.rgbHex=hex.Text.ToUpperInvariant();
                picker.SetColor((Color)ColorConverter.ConvertFromString(cfg.rgbHex));changed();
            }
            else RgbRefresh();
        };
        foreach(string s in new[]{"#FF0018","#FF4500","#FFD000","#00FF24","#00EEFF","#003CFF","#8000FF","#FF008C","#FFFFFF"}){
            string color=s;
            var b=Flat("",()=>{cfg.rgbMode=0;hex.Text=color;changed();});
            b.Margin=new Thickness(2);b.Padding=new Thickness(2);b.ToolTip=color;
            b.Content=new Border{Width=27,Height=22,Background=ColorOf(s),CornerRadius=new CornerRadius(5)};
            swatches.Children.Add(b);
        }
        var boostBox=new StackPanel{Margin=new Thickness(0,5,0,7)};
        box.Children.Add(boostBox);
        var boostLabel=Caption("",13);
        boostBox.Children.Add(boostLabel);
        var boost=new Slider{Minimum=0,Maximum=100,Value=RgbBoost,Style=volume.Style,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
        System.Windows.Automation.AutomationProperties.SetName(boost,"Reforço de saturação");
        bool updatingBoost=false;
        boost.ValueChanged+=delegate{
            if(updatingBoost||cfg.rgbMode==0)return;
            RgbBoost=(int)boost.Value;rgbFollow=false;rgbMessage="Prévia · clique em Aplicar.";RgbRefresh();
        };
        boost.LostMouseCapture+=delegate{SaveConfig();};
        boost.PreviewKeyUp+=delegate{SaveConfig();};
        boostBox.Children.Add(boost);
        var scale=new DockPanel();
        var right=Caption("Máxima",12,true);
        DockPanel.SetDock(right,Dock.Right);scale.Children.Add(right);
        scale.Children.Add(Caption("Original",12,true));boostBox.Children.Add(scale);
        var level=Line("",13,"#E7E4E2");
        var slider=new Slider{Minimum=0,Maximum=100,Value=cfg.rgbLevel,Style=volume.Style,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
        slider.ValueChanged+=delegate{cfg.rgbLevel=(int)slider.Value;rgbFollow=false;rgbMessage="Prévia · clique em Aplicar.";RgbRefresh();};
        slider.LostMouseCapture+=delegate{SaveConfig();};
        box.Children.Add(slider);
        Section("Aplicar em");
        int flag=1;
        foreach(string name in new[]{"Fans + AK620 Digital  ·  JRAINBOW1","Kingston DDR4  ·  4 módulos","RTX 4070 Gaming X Trio"}){
            int bit=flag;flag*=2;
            Switch(box,name,(cfg.rgbMask&bit)!=0,on=>{cfg.rgbMask=on?cfg.rgbMask|bit:cfg.rgbMask&~bit;changed();});
        }
        var actions=Row(3);
        var apply=Flat("Aplicar",delegate{
            SaveConfig();rgbFollow=cfg.rgbMode!=0;rgbSent=null;
            if(RgbWallpaper){rgbSample=null;nextSample=DateTime.MinValue;LiveTick();}
            var c=RgbChoice();
            if(c.HasValue)RgbSend(c.Value,false);
            else{rgbMessage="Aguardando o Wallpaper Engine…";RgbRefresh();}
        },true);
        var off=Flat("Apagar",delegate{rgbFollow=false;RgbSend(Colors.Black,false);});
        var reset=Flat("Arco-íris",delegate{rgbFollow=false;RgbSend(Colors.Black,true);});
        foreach(var b in new[]{apply,off,reset}){b.Margin=new Thickness(2);actions.Children.Add(b);}
        var info=Line("",13,"#D7D0CC");
        var stop=Flat("Pausar sincronização",delegate{rgbFollow=false;rgbMessage="Pausado na última cor.";RgbRefresh();});
        var start=Flat("Iniciar serviço OpenRGB",StartRgbService);
        box.Children.Add(stop);box.Children.Add(start);
        refreshPanel=delegate{
            if(body!=box)return;
            var c=RgbChoice();
            preview.Background=c.HasValue?new SolidColorBrush(c.Value):(Brush)Theme["Hover"];
            for(int i=0;i<3;i++)buttons[i].SetResourceReference(Button.BackgroundProperty,i==cfg.rgbMode?"Action":"Hover");
            boostBox.Visibility=cfg.rgbMode==0?Visibility.Collapsed:Visibility.Visible;
            updatingBoost=true;
            boost.Value=RgbBoost;
            updatingBoost=false;
            boostLabel.Text="Reforço de saturação   "+RgbBoost+"%";
            swatches.Visibility=picker.Visibility=hex.Visibility=cfg.rgbMode==0?Visibility.Visible:Visibility.Collapsed;
            hints.Text=cfg.rgbMode==0?(valid()?"Cor fixa · HEX":"Use #RRGGBB"):
                cfg.rgbMode==1?"Cor de destaque da barra":"Wallpaper Engine · amostra a cada 5 s";
            level.Text="Intensidade   "+cfg.rgbLevel+"%      "+(c.HasValue?RgbCode(c.Value):"Aguardando amostra");
            info.Text=cfg.rgbMask==0?"Selecione pelo menos um grupo.":rgbMessage;
            stop.Visibility=rgbFollow?Visibility.Visible:Visibility.Collapsed;
            start.Visibility=rgbMessage.Contains("OpenRGB indisponível")?Visibility.Visible:Visibility.Collapsed;
            box.IsEnabled=!rgbBusy;
            reset.IsEnabled=off.IsEnabled=cfg.rgbMask!=0;
            apply.IsEnabled=cfg.rgbMask!=0&&(cfg.rgbMode!=0||valid());
        };
        refreshPanel();panel.IsOpen=true;
    }
}
