using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

partial class Bar {
    AgentRun liveTask;
    Grid lane,musicArea;

    void InitLiveIsland(){
        lane=(Grid)w.FindName("IslandLane");
        musicArea=(Grid)w.FindName("Music");
        lane.SizeChanged+=delegate{RefreshLiveIsland();};
        Btn("LiveIsland").Click+=delegate{
            if(liveTask==null)return;
            BeginPanel(Btn("LiveIsland"),"Em execução");
            foreach(var task in runs.Where(x=>x.Busy).OrderByDescending(x=>x.started).Take(3)){
                var heading=Text(task.name+"   ·   "+ProjectName(task),14);
                heading.Margin=new Thickness(0,10,0,3);
                heading.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
                body.Children.Add(heading);
                body.Children.Add(TaskActions(task));
            }
            panel.IsOpen=true;
        };
    }

    StackPanel TaskActions(AgentRun task){
        var row=Strip(Flat("Ver agentes",()=>OpenConfig(7),true));
        string dir=ProjectDir(task.folder);
        if(dir!=null){
            var terminal=Flat("Terminal",()=>{
                island.IsOpen=false;panel.IsOpen=false;
                if(Directory.Exists(dir))Launch("wt.exe","-d \""+dir+"\"");
                else MessageBox.Show("Esta pasta não está mais disponível.","Projetos");
            });
            terminal.ToolTip="Abrir Windows Terminal em "+dir;
            row.Children.Add(terminal);
        }
        return row;
    }

    static string ElapsedLabel(long start,long now){
        long seconds=Math.Max(0,now-start)/1000;
        return seconds>=3600 ? seconds/3600+"h "+seconds/60%60+"min"
            : (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
    }

    void RefreshLiveIsland(){
        if(lane==null)return;
        var chip=Btn("LiveIsland");
        double space=lane.ActualWidth;
        bool music=musicArea.Visibility==Visibility.Visible;
        bool enabled=ready&&!quiet&&!insideVideo&&!hidden.Contains("AiWatch")&&!hidden.Contains("Ai")
            &&space>=(music?530:240);
        liveTask=enabled?runs.Where(x=>x.Busy).OrderByDescending(x=>x.started).FirstOrDefault():null;
        if(liveTask==null){
            if(chip.Visibility==Visibility.Visible){
                if(panel.PlacementTarget==chip)panel.IsOpen=false;
                chip.Visibility=Visibility.Collapsed;
                musicArea.HorizontalAlignment=HorizontalAlignment.Stretch;
                musicArea.MaxWidth=360;
            }
            return;
        }
        // Center on the window when possible, leaving room for transport controls.
        double minLeft=music?280:4;
        double width=Math.Min(320,space-minLeft-4);
        var surface=(FrameworkElement)w.Content;
        double center=surface.ActualWidth/2-lane.TranslatePoint(new Point(),surface).X;
        double left=Math.Max(minLeft,Math.Min(space-width-4,center-width/2));
        musicArea.HorizontalAlignment=HorizontalAlignment.Left;
        musicArea.MaxWidth=Math.Max(0,Math.Min(360,left-16));
        chip.Width=width;
        chip.Margin=new Thickness(left,0,0,0);
        int others=runs.Count(x=>x.Busy)-1;
        string project=ProjectName(liveTask);
        Label("LiveAgent").Text=liveTask.name+(others>0?" +"+others:"");
        Label("LiveProject").Text=project;
        Label("LiveTime").Text=ElapsedLabel(liveTask.started,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        chip.ToolTip=liveTask.name+" · "+project+" · Em execução";
        if(chip.Visibility!=Visibility.Visible){
            chip.Visibility=Visibility.Visible;
            if(Motion)chip.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(200)));
        }
    }
}
