using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Windows.Media.Control;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

sealed partial class Player {
    GlobalSystemMediaTransportControlsSessionManager manager;
    Session selected,current;
    TextBlock title;
    Button prev,play,next,choose;
    bool busy,command;
    DateTime retry;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
    static void MediaKey(int direction){
        byte key=(byte)(direction<0?0xB1:direction>0?0xB0:0xB3);
        keybd_event(key,0,1,UIntPtr.Zero);
        keybd_event(key,0,3,UIntPtr.Zero);
    }
    public string Status="iniciando";
    List<Tuple<Session,string>> entries=new List<Tuple<Session,string>>();
    public Player(Window w){
        title=(TextBlock)w.FindName("Track");
        choose=(Button)w.FindName("Choose");
        prev=(Button)w.FindName("Prev"); play=(Button)w.FindName("Play"); next=(Button)w.FindName("Next");
        choose.MouseRightButtonUp+=(sender,e)=>{e.Handled=true;Menu();};
        prev.Click+=delegate{Send(-1);};next.Click+=delegate{Send(1);};play.Click+=delegate{Send(0);};
        Reset();
    }
    void Reset(){
        ClearDetails();current=null; title.Text="YouTube Music";
        choose.ToolTip="Abrir player · botão direito para escolher sessão";
        play.Content="\uF00A"; play.ToolTip="Reproduzir / pausar · mídia do Windows";
        prev.IsEnabled=play.IsEnabled=next.IsEnabled=true;
    }
    public void Menu(){
        var menu=new ContextMenu{Style=(Style)choose.FindResource(typeof(ContextMenu)),PlacementTarget=choose,Placement=PlacementMode.Bottom};
        var auto=new MenuItem{Header="Automático · preferir navegador",IsChecked=selected==null};
        auto.Click+=delegate{selected=null; Poll();}; menu.Items.Add(auto);
        foreach(var entry in entries){
            var option=new MenuItem{Header=new TextBlock{Text=entry.Item2,MaxWidth=420,TextTrimming=TextTrimming.CharacterEllipsis},IsChecked=selected==entry.Item1};
            option.Click+=delegate{selected=entry.Item1;Poll();}; menu.Items.Add(option);
        }
        menu.Items.Add(new Separator());
        var open=new MenuItem{Header="Abrir YouTube Music"};
        open.Click+=delegate{try{System.Diagnostics.Process.Start("https://music.youtube.com/");}catch(System.ComponentModel.Win32Exception){MessageBox.Show("Não foi possível abrir o navegador. Acesse music.youtube.com.","YouTube Music");}};
        menu.Items.Add(open);menu.IsOpen=true;
    }
    async void Send(int direction){
        var target=current;
        if(command)return;
        if(target==null){MediaKey(direction);return;}
        command=true;
        try{
            bool ok;
            if(direction<0)ok=await target.TrySkipPreviousAsync();
            else if(direction>0)ok=await target.TrySkipNextAsync();
            else if(target.GetPlaybackInfo().Controls.IsPlayPauseToggleEnabled)ok=await target.TryTogglePlayPauseAsync();
            else if(target.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)ok=await target.TryPauseAsync();
            else ok=await target.TryPlayAsync();
            if(!ok)title.Text="Comando indisponível";
        }catch(Exception){Reset();}
        finally{command=false;}
    }
    public void Poll(){
        // The constructor can run before WPF installs its synchronization context.
        // Start the async work inside the dispatcher so await resumes on the UI thread.
        var ui=title.Dispatcher;
        if(!ui.HasShutdownStarted)ui.BeginInvoke(new Action(PollOnUi));
    }
    async void PollOnUi(){
        if(busy || DateTime.UtcNow<retry)return;
        busy=true;
        try{
            if(manager==null)manager=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var list=new List<Tuple<Session,string>>();
            var active=manager.GetCurrentSession();
            GlobalSystemMediaTransportControlsSessionMediaProperties details=null; Session best=null; int high=-1;
            foreach(var s in manager.GetSessions()){
                try{
                    var p=await s.TryGetMediaPropertiesAsync();
                    string id=s.SourceAppUserModelId;
                    string label=string.IsNullOrWhiteSpace(p.Title)?id:p.Title.Replace("\r"," ").Replace("\n"," ");
                    if(!string.IsNullOrWhiteSpace(p.Artist))label+="  ·  "+p.Artist;
                    list.Add(Tuple.Create(s,label));
                    string key=id.ToLowerInvariant();
                    int score=(s==selected?1000:0)+(key.Contains("youtube")?100:0)
                      +(new[]{"chrome","msedge","firefox","brave","opera","vivaldi","browser"}.Any(key.Contains)?40:0)
                      +(s.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing?20:0)+(s==active?1:0);
                    if(score>high){best=s;details=p;high=score;}
                }catch(Exception){}
            }
            entries=list;
            if(high<1000)selected=null;
            Status="sessões="+list.Count;
            if(best==null){Reset();return;}
            current=best;ReadDetails(best,details);
            title.Text=list.First(x=>x.Item1==best).Item2;
            choose.ToolTip=title.Text+"\nAbrir player · botão direito para escolher sessão";
            var info=best.GetPlaybackInfo();
            bool playing=info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            play.Content=playing?"\uEFD7":"\uF00A";play.ToolTip=playing?"Pausar":"Reproduzir";
            prev.IsEnabled=info.Controls.IsPreviousEnabled;
            next.IsEnabled=info.Controls.IsNextEnabled;
            play.IsEnabled=info.Controls.IsPlayPauseToggleEnabled || (playing?info.Controls.IsPauseEnabled:info.Controls.IsPlayEnabled);
        }catch(Exception ex){retry=DateTime.UtcNow.AddSeconds(15);Status=ex.Message;manager=null;entries.Clear();Reset();choose.ToolTip="Sem acesso aos títulos · comandos enviados à mídia ativa do Windows";}
        finally{busy=false;}
    }
}





