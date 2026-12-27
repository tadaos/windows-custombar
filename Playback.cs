using System;
using System.IO;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

sealed partial class Player {
    public string Song="",Artist="",Source="",Feedback="";
    public BitmapImage Cover;
    public bool CanSeek;
    public double Length,Position;
    double start;
    string key;
    int version;
    void ClearDetails(){
        Song=Artist=Source=Feedback="";Cover=null;key=null;version++;
        Length=Position=0;CanSeek=false;
    }
    void ReadDetails(Session s,GlobalSystemMediaTransportControlsSessionMediaProperties p){
        string id=s.SourceAppUserModelId;
        string k=id+"\n"+p.Title+"\n"+p.Artist+"\n"+p.AlbumTitle;
        if(key==k)return;
        ClearDetails();key=k;
        Song=p.Title??"";Artist=p.Artist??"";
        Source=Path.GetFileNameWithoutExtension(id);
        if(p.Thumbnail!=null)LoadCover(p.Thumbnail,version);
    }
    async void LoadCover(IRandomAccessStreamReference thumb,int token){
        try{
            using(var stream=await thumb.OpenReadAsync()){
                if(token!=version||stream.Size==0||stream.Size>8000000)return;
                using(var reader=new DataReader(stream.GetInputStreamAt(0))){
                    uint size=(uint)stream.Size;
                    if(await reader.LoadAsync(size)!=size||token!=version)return;
                    var bytes=new byte[size];reader.ReadBytes(bytes);
                    using(var buffer=new MemoryStream(bytes)){
                        var image=new BitmapImage();
                        image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
                        image.DecodePixelWidth=220;image.StreamSource=buffer;image.EndInit();
                        image.Freeze();Cover=image;
                    }
                }
            }
        }catch(Exception){if(token==version)Cover=null;}
    }
    public void Timeline(){
        Length=Position=0;CanSeek=false;
        if(current==null)return;
        try{
            var t=current.GetTimelineProperties();
            var info=current.GetPlaybackInfo();
            start=t.StartTime.TotalSeconds;
            double seconds=t.EndTime.TotalSeconds-start;
            if(seconds<=0 || seconds>604800)return;
            Length=seconds;
            double elapsed=0;
            if(info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing &&
                t.LastUpdatedTime.Year>2000)
                elapsed=Math.Max(0,(DateTimeOffset.UtcNow-t.LastUpdatedTime).TotalSeconds)*(info.PlaybackRate??1);
            Position=Math.Max(0,Math.Min(Length,t.Position.TotalSeconds-start+elapsed));
            CanSeek=info.Controls.IsPlaybackPositionEnabled;
        }catch(Exception){CanSeek=false;}
    }
    public async void Seek(double seconds,string song){
        var session=current;
        if(session==null||!CanSeek||song!=Song)return;
        try{
            bool ok=await session.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(start+Math.Max(0,Math.Min(Length,seconds))).Ticks);
            if(session==current)Feedback=ok?"":"O navegador recusou a mudança de posição.";
        }catch(Exception){Feedback="Posição indisponível nesta sessão.";}
    }
}


