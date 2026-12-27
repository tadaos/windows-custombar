using System;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Runtime.InteropServices;
using System.Net;
using System.Collections.Generic;
using System.Web.Script.Serialization;

[ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface PeakMeter { void GetPeakValue(out float value); }
partial class Bar {
    Border[] levels;
    PeakMeter peak;
    DateTime nextMeter,nextWeather;
    string forecast="";
    bool weatherBusy;
    CultureInfo brazil=new CultureInfo("pt-BR");
    StackPanel Card(string glyph,string caption){
        Window win=Surface(false);
        var stack=new StackPanel{Width=252,Margin=new Thickness(18,14,18,14)};
        if(caption!=""){
            var line=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,10)};
            var symbol=Text(glyph,16,true);symbol.Margin=new Thickness(0,0,9,0);
            symbol.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
            line.Children.Add(symbol);
            var head=Text(caption,12);head.FontFamily=Label("Clock").FontFamily;
            line.Children.Add(head);stack.Children.Add(line);
        }
        var frame=Frame(stack);
        win.Tag=caption==""?(glyph==""?"Relógio":"Calendário"):caption;win.Content=frame;win.Opacity=testing?0:.95;
        win.Show();cards.Add(win);return stack;
    }
    void BuildCards(){
        if(ShowCard("clock",opt.Clock)){
            var box=Card("","");
            var time=Text("",46);time.FontFamily=Label("Clock").FontFamily;
            var date=Text("",15);date.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
            box.Children.Add(time);box.Children.Add(date);
            paint.Add(delegate{
                time.Text=DateTime.Now.ToString("HH:mm");
                date.Text=DateTime.Today.ToString("dddd, dd 'de' MMMM",brazil);
            });
        }
        if(ShowCard("weather",!String.IsNullOrWhiteSpace(opt.City))){
            var box=Card("\uEB9D","CLIMA");
            var weather=Text("",15);weather.TextWrapping=TextWrapping.Wrap;
            box.Children.Add(weather);
            var credit=Text("Open-Meteo",11);credit.Foreground=Brushes.Silver;credit.Margin=new Thickness(0,4,0,0);box.Children.Add(credit);
            paint.Add(delegate{Weather();weather.Text=forecast==""?"Consultando…":forecast;});
        }
        if(ShowCard("agents",opt.Agents))AgentWidget();
        if(ShowCard("calendar",opt.Calendar)){
            var box=Card("\uEB27","");
            int day=-1;
            paint.Add(delegate{
                var now=DateTime.Today;
                if(day==now.DayOfYear)return;
                day=now.DayOfYear;
                box.Children.Clear();
                var head=Text(now.ToString("MMMM  yyyy",brazil).ToUpper(brazil),13);head.FontFamily=Label("Clock").FontFamily;
                head.Margin=new Thickness(0,0,0,9);box.Children.Add(head);
                var grid=new UniformGrid{Columns=7};
                foreach(var h in new[]{"D","S","T","Q","Q","S","S"}){
                    var label=Text(h,11);label.Foreground=Brushes.Silver;label.HorizontalAlignment=HorizontalAlignment.Center;grid.Children.Add(label);
                }
                var first=new DateTime(now.Year,now.Month,1);
                for(int n=0;n<(int)first.DayOfWeek;n++)grid.Children.Add(new Border());
                for(int d=1;d<=DateTime.DaysInMonth(now.Year,now.Month);d++){
                    var label=Text(d.ToString(),13);label.HorizontalAlignment=HorizontalAlignment.Center;
                    var rect=new Border{Height=23,Child=label,Margin=new Thickness(2,1,2,1)};
                    if(d==now.Day){
                        rect.SetResourceReference(Border.BackgroundProperty,"Action");
                        rect.SetResourceReference(Border.CornerRadiusProperty,"Radius4");
                    }
                    grid.Children.Add(rect);
                }
                box.Children.Add(grid);
            });
        }
        if(ShowCard("music",opt.Music)){
            var box=Card("\uEF83","AGORA");
            var track=Text("",16);var artist=Text("",13);artist.Foreground=Brushes.Silver;
            box.Children.Add(track);box.Children.Add(artist);
            var bars=new UniformGrid{Rows=1,Height=24,Margin=new Thickness(0,9,0,0)};
            levels=new Border[36];
            for(int i=0;i<levels.Length;i++){
                levels[i]=new Border{Height=2,Margin=new Thickness(1,0,1,0),VerticalAlignment=VerticalAlignment.Bottom};
                levels[i].SetResourceReference(Border.BackgroundProperty,"Accent");bars.Children.Add(levels[i]);
            }
            box.Children.Add(bars);
            paint.Add(delegate{
                if(hidden.Contains("Music")&&step%20==1)player.Poll();
                track.Text=String.IsNullOrWhiteSpace(player.Song)?"Sem faixa identificada":player.Song;
                artist.Text=player.Artist;artist.Visibility=artist.Text==""?Visibility.Collapsed:Visibility.Visible;
            });
        }
        if(ShowCard("stats",opt.Stats)){
            var box=Card("\uEBF0","SISTEMA");
            var row=new UniformGrid{Columns=3};
            foreach(string key in new[]{"Cpu","Gpu","Ram"}){
                var col=new StackPanel();var name=Text(key.ToUpperInvariant(),11);name.Foreground=Brushes.Silver;
                var number=Text("",19);number.FontFamily=Label("Clock").FontFamily;
                col.Children.Add(name);col.Children.Add(number);row.Children.Add(col);
                paint.Add(delegate{number.Text=Label(key).Text.Split(' ')[0];});
            }
            box.Children.Add(row);
            var net=Text("",12);net.Margin=new Thickness(0,7,0,0);net.SetResourceReference(TextBlock.ForegroundProperty,"Accent");box.Children.Add(net);
            paint.Add(delegate{net.Text=Label("Net").Text;});
        }
        if(ShowCard("disk",opt.Disk)){
            var box=Card("\uEDF9","ARMAZENAMENTO");
            foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed).Take(4)){
                var line=new DockPanel{Margin=new Thickness(0,3,0,3)};
                var name=Text(drive.Name.Substring(0,2),13);name.Width=28;
                var free=Text("",12);free.Width=105;free.TextAlignment=TextAlignment.Right;
                line.Children.Add(name);DockPanel.SetDock(free,Dock.Right);line.Children.Add(free);
                var fill=new Border{RenderTransformOrigin=new Point(0,.5)};
                fill.SetResourceReference(Border.BackgroundProperty,"Accent");
                var rail=new Border{Child=fill,Height=4,VerticalAlignment=VerticalAlignment.Center};
                rail.SetResourceReference(Border.BackgroundProperty,"Edge");line.Children.Add(rail);box.Children.Add(line);
                var check=DateTime.MinValue;
                paint.Add(delegate{
                    if(DateTime.UtcNow<check)return;
                    check=DateTime.UtcNow.AddSeconds(30);
                    try{
                        double bytes=drive.AvailableFreeSpace;
                        free.Text=(bytes/1073741824).ToString("0")+" GiB livres";
                        fill.RenderTransform=new ScaleTransform(1-bytes/Math.Max(1,drive.TotalSize),1);
                    }catch(Exception){free.Text="—";}
                });
            }
        }
        if(ShowCard("tasks",opt.Tasks)){
            var box=Card("\uEEB9","TAREFAS");
            var lines=opt.Notes.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            if(lines.Length==0)box.Children.Add(Text("Adicione tarefas em Dock e widgets.",13));
            foreach(string line in lines.Take(8)){
                bool done=line.StartsWith("[x]",StringComparison.OrdinalIgnoreCase);
                var text=Text((done?"✓  ":"·  ")+(done?line.Substring(3).Trim():line),14);
                if(done){text.Foreground=Brushes.Silver;text.TextDecorations=TextDecorations.Strikethrough;}
                box.Children.Add(text);
            }
            if(lines.Length>8)box.Children.Add(Text("+"+(lines.Length-8)+" tarefas",12));
        }
    }
    void Meter(){
        if(levels==null||cfg.spectrum)return;
        float v=0;
        try{
            if(DateTime.UtcNow>=nextMeter){
                nextMeter=DateTime.UtcNow.AddSeconds(8);
                peak=null;
                var list=(Devices)new DeviceEnumerator();
                Device device;list.GetDefaultAudioEndpoint(0,1,out device);
                var id=typeof(PeakMeter).GUID;
                object obj;((MeterDevice)device).Activate(ref id,23,IntPtr.Zero,out obj);
                peak=(PeakMeter)obj;
            }
            if(peak!=null)peak.GetPeakValue(out v);
        }catch(Exception){peak=null;}
        for(int i=0;i<levels.Length-1;i++)levels[i].Height=levels[i+1].Height;
        levels[levels.Length-1].Height=2+Math.Sqrt(Math.Min(1,Math.Max(0,v)))*22;
    }
    async void Weather(){
        if(testing||weatherBusy||DateTime.UtcNow<nextWeather)return;
        weatherBusy=true;
        string city=opt.City;
        nextWeather=DateTime.UtcNow.AddMinutes(30);
        try{
            using(var client=new WebClient{Encoding=System.Text.Encoding.UTF8}){
                var json=new JavaScriptSerializer();
                var geo=json.Deserialize<Dictionary<string,object>>(await client.DownloadStringTaskAsync("https://geocoding-api.open-meteo.com/v1/search?count=1&language=pt&name="+Uri.EscapeDataString(city)));
                var place=(Dictionary<string,object>)((object[])geo["results"])[0];
                string url=String.Format(CultureInfo.InvariantCulture,"https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m,relative_humidity_2m&daily=temperature_2m_max,temperature_2m_min&forecast_days=1&timezone=auto",place["latitude"],place["longitude"]);
                var data=json.Deserialize<Dictionary<string,object>>(await client.DownloadStringTaskAsync(url));
                var now=(Dictionary<string,object>)data["current"];var today=(Dictionary<string,object>)data["daily"];
                if(city==opt.City)forecast=String.Format("{0} · {1} °C\n↓ {2}°   ↑ {3}°   ·   {4}% umidade",place["name"],now["temperature_2m"],((object[])today["temperature_2m_min"])[0],((object[])today["temperature_2m_max"])[0],now["relative_humidity_2m"]);
            }
        }catch(Exception){if(city==opt.City)forecast="Clima indisponível · "+city;}
        finally{weatherBusy=false;}
    }
}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface MeterDevice {
    void Activate(ref Guid id,int context,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object result);
}



