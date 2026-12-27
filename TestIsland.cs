using System;
using System.Windows;
partial class Bar {
    string CheckIsland(){
        if(ElapsedLabel(0,65000)!="01:05"||ElapsedLabel(0,3720000)!="1h 2min")throw new Exception("Tempo");
        hidden.Clear();
        long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var task=new AgentRun{name="Codex",folder=@"C:\projetos\teste",started=now-65000,last=now};
        runs.Add(task);
        ready=true;
        environment=0;
        w.Width=2560;
        var surface=(FrameworkElement)w.Content;
        surface.Measure(new Size(2560,40));surface.Arrange(new Rect(0,0,2560,40));
        RefreshLiveIsland();surface.UpdateLayout();
        var chip=Btn("LiveIsland");
        if(chip.Visibility!=Visibility.Visible||Label("LiveProject").Text!="teste"||chip.Margin.Left<musicArea.ActualWidth+16)throw new Exception("Layout "+lane.ActualWidth+" "+chip.Visibility+" "+Label("LiveProject").Text+" "+chip.Margin.Left+" "+musicArea.ActualWidth+" "+w.ActualWidth);
        if(Math.Abs(chip.TranslatePoint(new Point(chip.ActualWidth/2,0),surface).X-1280)>1)throw new Exception("Centro");
        foreach(int width in new[]{1024,1366,1600,1920,2560}){
            surface.Measure(new Size(width,40));surface.Arrange(new Rect(0,0,width,40));
            surface.UpdateLayout();RefreshLiveIsland();surface.UpdateLayout();
            surface.Measure(new Size(width,40));surface.Arrange(new Rect(0,0,width,40));
            if(lane.ActualWidth<530){
                if(chip.Visibility==Visibility.Visible)throw new Exception("Compacta");
            }else if(chip.Visibility!=Visibility.Visible||chip.Margin.Left+chip.ActualWidth>lane.ActualWidth||chip.Margin.Left<musicArea.ActualWidth+16)
                throw new Exception("Sobreposição "+width+" "+lane.ActualWidth+" "+chip.Visibility+" "+chip.Margin.Left+" "+chip.ActualWidth+" "+musicArea.ActualWidth);
        }
        if(TaskActions(task).Children.Count!=2||TaskActions(new AgentRun()).Children.Count!=1)throw new Exception("Ações");
        runs.Add(new AgentRun{name="Codex",started=now-90000,last=now});
        RefreshLiveIsland();
        if(Label("LiveAgent").Text!="Codex +1")throw new Exception("Sessões");
        environment=2;RefreshLiveIsland();
        if(chip.Visibility==Visibility.Visible)throw new Exception("Gaming");
        environment=0;RefreshLiveIsland();
        runs.Clear();RefreshLiveIsland();
        if(chip.Visibility==Visibility.Visible||musicArea.MaxWidth!=360)throw new Exception("Restauração");
        return "island OK";
    }
}
