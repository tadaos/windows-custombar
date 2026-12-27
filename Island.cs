using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

partial class Bar {
    Popup island=new Popup{Placement=PlacementMode.Bottom,AllowsTransparency=true,Focusable=false,IsHitTestVisible=false,StaysOpen=true,VerticalOffset=3};
    DispatcherTimer hideIsland=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2.8)};
    FileSystemWatcher downloadsWatcher;
    string lastSong,lastOutput;
    int oldVolume=-1,observations;
    bool? muted,oldMic;
    bool ready;
    void IslandSettings(){
        var box=new CheckBox{Style=(Style)w.FindResource(typeof(CheckBox)),Content="Dynamic Island",Foreground=Brushes.White,IsChecked=!hidden.Contains("Island"),Margin=new Thickness(0,6,0,6)};
        box.Click+=delegate{
            StopIsland();
            if(box.IsChecked==true){hidden.Remove("Island");StartIsland();}
            else hidden.Add("Island");
            try{File.WriteAllLines(path,hidden);}catch(Exception){Line("Não foi possível salvar a preferência.",12,"#FFBD90");}
        };
        body.Children.Add(box);
        NotificationOption();
        var preview=ActionButton("\uEC9D","Testar ilha",()=>{panel.IsOpen=false;hideIsland.Tick-=Dismiss;hideIsland.Tick+=Dismiss;Notice("\uEF83","Dynamic Island","Prévia de uma notificação");});
        body.Children.Add(preview);
    }
    void StartIsland(){
        if(ready||hidden.Contains("Island"))return;
        seen=DateTimeOffset.UtcNow;ready=true;RefreshLiveIsland();muted=null;oldMic=null;lastOutput=null;lastSong=null;oldVolume=-1;observations=0;
        hideIsland.Tick-=Dismiss;hideIsland.Tick+=Dismiss;
        try{
            if(!Directory.Exists(downloads))return;
            downloadsWatcher=new FileSystemWatcher(downloads);
            downloadsWatcher.Renamed+=(sender,e)=>{
                string old=Path.GetExtension(e.OldFullPath).ToLowerInvariant();
                if(old!=".crdownload" && old!=".part" && old!=".tmp")return;
                if(!File.Exists(e.FullPath)||Temporary(e.FullPath))return;
                w.Dispatcher.BeginInvoke(new Action(()=>{if(ready)Notice("\uEC5A","Download concluído",e.Name);}));
            };
            downloadsWatcher.EnableRaisingEvents=true;
        }catch(Exception ex){Log("Downloads: "+ex.Message);}
    }
    static bool Temporary(string file){
        string ext=Path.GetExtension(file).ToLowerInvariant();
        return ext==".tmp"||ext==".part"||ext==".crdownload";
    }
    void Dismiss(object sender,EventArgs args){
        if(island.IsOpen&&island.IsHitTestVisible&&island.Child!=null&&island.Child.IsMouseOver)return;
        hideIsland.Stop();island.IsOpen=false;
    }
    void StopIsland(){
        ready=false;RefreshLiveIsland();hideIsland.Stop();island.IsOpen=false;
        if(downloadsWatcher!=null){downloadsWatcher.Dispose();downloadsWatcher=null;}
    }
    void Notice(string glyph,string main,string sub,int level=-1,ImageSource art=null,AgentRun task=null){
        if(task!=null&&panel.IsOpen&&panel.PlacementTarget==Btn("LiveIsland"))panel.IsOpen=false;
        if(quiet||insideVideo||panel.IsOpen||menu.IsOpen||(finder!=null&&finder.IsVisible))return;
        if(island.IsOpen&&island.IsHitTestVisible&&task==null)return;
        var root=new DockPanel{Margin=new Thickness(14,10,14,10),Width=338};
        var mark=new Grid{Width=40,Height=40,Margin=new Thickness(0,0,13,0)};
        mark.SetResourceReference(Grid.BackgroundProperty,"Selected");
        if(art==null){
            var icon=Text(glyph,22,true);icon.HorizontalAlignment=HorizontalAlignment.Center;
            icon.SetResourceReference(TextBlock.ForegroundProperty,"Accent");mark.Children.Add(icon);
        }else mark.Children.Add(new Image{Source=art,Stretch=Stretch.UniformToFill,ClipToBounds=true});
        root.Children.Add(mark);
        var lines=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var name=Text(main,15);lines.Children.Add(name);
        if(level>=0){
            var meter=new Grid{Height=4,Margin=new Thickness(0,7,0,0)};
            meter.SetResourceReference(Grid.BackgroundProperty,"Edge");
            var fill=new Border{RenderTransform=new ScaleTransform(Math.Max(0,Math.Min(100,level))/100.0,1)};
            fill.SetResourceReference(Border.BackgroundProperty,"Accent");
            meter.Children.Add(fill);lines.Children.Add(meter);
        }else{
            var note=Text(sub,12);note.Foreground=Brushes.Silver;note.Margin=new Thickness(0,3,0,0);lines.Children.Add(note);
        }
        root.Children.Add(lines);
        var card=new StackPanel();
        card.Children.Add(root);
        if(task!=null){
            var actions=TaskActions(task);
            actions.Margin=new Thickness(14,0,0,10);
            card.Children.Add(actions);
        }
        island.IsHitTestVisible=task!=null;
        hideIsland.Interval=TimeSpan.FromSeconds(task==null?2.8:7);
        var container=Frame(card);
        bool opening=!island.IsOpen;
        island.HorizontalOffset=Math.Max(0,(w.ActualWidth-368)/2);
        island.PlacementTarget=w;island.Child=container;island.IsOpen=true;
        if(!opening&&UseGlass)Material(container,"GlassIsland");
        if(opening&&Motion){
            var stretch=new ScaleTransform(1,1);
            container.RenderTransformOrigin=new Point(.5,0);container.RenderTransform=stretch;
            var ease=new QuadraticEase{EasingMode=EasingMode.EaseOut};
            stretch.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(.76,1,TimeSpan.FromMilliseconds(190)){EasingFunction=ease});
            stretch.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(.35,1,TimeSpan.FromMilliseconds(190)){EasingFunction=ease});
            container.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.1,1,TimeSpan.FromMilliseconds(165)));
        }
        hideIsland.Stop();hideIsland.Start();
    }
    void Observe(){
        if(!ready)return;
        try{
            observations++;
            string song=player.Song+"\n"+player.Artist;
            if(!string.IsNullOrWhiteSpace(player.Song)&&lastSong!=song&&observations>1)
                Notice("\uEF83",player.Song,String.IsNullOrWhiteSpace(player.Artist)?player.Source:player.Artist,-1,player.Cover);
            lastSong=song;
            if(volume.IsEnabled){
                bool silent=Convert.ToString(mute.Content)=="\uF29E";
                int v=(int)volume.Value;
                if(muted.HasValue && (muted.Value!=silent || oldVolume!=v))
                    Notice(silent?"\uF29E":"\uF2A2",silent?"Som desligado":"Volume   "+v+"%","",silent?0:v);
                muted=silent;oldVolume=v;
            }
            bool mic=false;
            if(Audio.Access(e=>e.GetMute(out mic),1)){
                if(oldMic.HasValue&&oldMic.Value!=mic)Notice(mic?"\uEF52":"\uEF50",mic?"Microfone silenciado":"Microfone ativado","Entrada padrão do Windows");
                oldMic=mic;
            }
            if(observations%4==1){
                Notifications();
                var devices=Outputs.List().Concat(Outputs.List(1)).ToList();
                string state=String.Join("|",devices.Select(d=>d.Item1).OrderBy(id=>id));
                if(lastOutput!=null && state!=lastOutput){
                    var before=lastOutput.Split('|');
                    var added=devices.FirstOrDefault(d=>!before.Contains(d.Item1));
                    Notice("\uF019",added!=null?"Áudio conectado":"Áudio desconectado",added!=null?added.Item2:"Dispositivos de áudio atualizados");
                }
                lastOutput=state;
            }
        }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
    }
}





