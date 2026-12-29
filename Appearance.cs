using System;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Threading.Tasks;
using Dict=System.Collections.Generic.Dictionary<string,object>;

static class Wallpaper {
    public static readonly string Config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Steam\steamapps\common\wallpaper_engine\config.json");
    static Dict Read(string file){
        using(var s=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        using(var r=new StreamReader(s)){
            if(s.Length>16000000)throw new IOException();
            return new JavaScriptSerializer{MaxJsonLength=16000000}.Deserialize<Dict>(r.ReadToEnd());
        }
    }
    public static string Preview(){
        foreach(var root in Read(Config).Values){
            object item=root;
            foreach(var name in new[]{"general","wallpaperconfig","selectedwallpapers","Monitor0","file"}){
                var map=item as Dict;
                if(map==null || !map.TryGetValue(name,out item)){item=null;break;}
            }
            string file=item as string;
            if(String.IsNullOrEmpty(file)||file.Length<3||file[1]!=':')continue;
            string dir=Path.GetDirectoryName(file);
            var project=Read(Path.Combine(dir,"project.json"));
            var preview=(string)project["preview"];
            if(!String.IsNullOrEmpty(preview) && Path.GetFileName(preview)==preview)return Path.Combine(dir,preview);
        }
        throw new IOException("Prévia indisponível");
    }
    public static Color Sample(string path){
        var image=new BitmapImage();
        using(var stream=File.OpenRead(path)){
            image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;
            image.DecodePixelWidth=72;image.DecodePixelHeight=48;image.EndInit();
        }
        var frame=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        byte[] px=new byte[72*48*4];frame.CopyPixels(px,288,0);
        return SamplePixels(px);
    }
    public static Color SamplePixels(byte[] px){
        // Weight saturated midtones; combine neighboring hue bins.
        double[] votes=new double[24];
        for(int i=0;i<px.Length;i+=4){
            var c=System.Drawing.Color.FromArgb(px[i+2],px[i+1],px[i]);
            double l=c.GetBrightness(),sat=c.GetSaturation();
            if(px[i+3]<100||l<0.08||l>0.94||sat<0.12)continue;
            int h=(int)Math.Round(c.GetHue()/15.0)%24;
            double weight=sat*(1-Math.Abs(2*l-1));
            votes[h]+=weight;votes[(h+1)%24]+=weight*.45;votes[(h+23)%24]+=weight*.45;
        }
        int peak=0;
        for(int i=1;i<24;i++)if(votes[i]>votes[peak])peak=i;
        if(votes[peak]<14)return Color.FromRgb(211,211,216);
        double angle=peak/4.0;
        Func<int,byte> channel=offset=>(byte)(110+127*Math.Max(0,Math.Min(1,Math.Abs((angle+offset)%6-3)-1)));
        return Color.FromRgb(channel(0),channel(4),channel(2));
    }
}

partial class Bar {
    static readonly string[] paletteKeys={"Surface","Flyout","Edge","Hover","Accent","Fill","Action","Selected"};
    static readonly string[] defaults={"#161413","#F61D1A19","#403A37","#383330","#34D399","#00BC7D","#006C4B","#124533"};
    static readonly int[] corners={2,4,5,8,9};
    bool adaptive=true,square=true,reading;
    DateTime stamp,nextCheck;
    string lastPreview;
    Color? lastAccent;
    TextBlock status;
    string note="Buscando prévia…";
    string prefs=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"aparencia.ini");
    static ResourceDictionary Theme {get{return Application.Current.Resources;}}
    static void InitTheme(){
        for(int i=0;i<paletteKeys.Length;i++)Theme[paletteKeys[i]]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(defaults[i]));
        foreach(var c in corners)Theme["Radius"+c]=new CornerRadius(0);
    }
    void Corners(){
        foreach(var c in corners)Theme["Radius"+c]=new CornerRadius(square?0:c);
    }
    void SaveLook(){
        try{File.WriteAllLines(prefs,new[]{adaptive?"adaptive":"fixed",square?"square":"rounded",lastAccent.HasValue?lastAccent.Value.ToString():""});}
        catch(Exception){Note("Não foi possível salvar as opções");}
    }
    void LoadLook(){
        try{
            string[] lines=File.ReadAllLines(prefs);
            adaptive=lines[0]!="fixed";square=lines[1]!="rounded";
            if(lines.Length>2 && lines[2].Length==9)lastAccent=(Color)ColorConverter.ConvertFromString(lines[2]);
        }catch(Exception){}
        Corners();Tint(false);
    }
    static Color Mix(Color a,int baseValue,double amount,byte alpha=255){
        return Color.FromArgb(alpha,(byte)(baseValue+a.R*amount),(byte)(baseValue+a.G*amount),(byte)(baseValue+a.B*amount));
    }
    void Tint(bool animate){
        var active=adaptive && cfg.liveTheme ? liveColor??lastAccent : lastAccent;
        Color a=active.GetValueOrDefault();
        bool customColor=!adaptive && !String.IsNullOrEmpty(cfg.accent);
        if(customColor)a=(Color)ColorConverter.ConvertFromString(cfg.accent);
        Color[] shades={Mix(a,7,.085),Mix(a,10,.115,246),Mix(a,21,.22),Mix(a,20,.185),a,Mix(a,0,.83),Mix(a,0,.44),Mix(a,1,.29)};
        for(int i=0;i<paletteKeys.Length;i++){
            var brush=(SolidColorBrush)Theme[paletteKeys[i]];
            Color to=customColor||(adaptive&&active.HasValue)?shades[i]:(Color)ColorConverter.ConvertFromString(defaults[i]);
            Color from=brush.Color;
            brush=new SolidColorBrush(to);
            if(animate&&Motion)brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(from,to,TimeSpan.FromMilliseconds(850)){FillBehavior=FillBehavior.Stop});
            Theme[paletteKeys[i]]=brush;
        }
        GlassBrushes();
    }
    void Note(string text){note=text;if(status!=null)status.Text=adaptive?note:"Fixo · "+(cfg.accent==""?"Emerald":cfg.accent);}
    async void CheckWallpaper(){
        if(!adaptive||reading||DateTime.UtcNow<nextCheck)return;
        nextCheck=DateTime.UtcNow.AddSeconds(3);
        reading=true;
        try{
            var modified=File.GetLastWriteTimeUtc(Wallpaper.Config);
            if(modified==stamp)return;
            string preview=await Task.Run(()=>Wallpaper.Preview());
            if(preview!=lastPreview){
                var color=await Task.Run(()=>Wallpaper.Sample(preview));
                liveColor=null;rgbSample=null;lastAccent=color;lastPreview=preview;
                Tint(true);SaveLook();
            }
            Note("Monitor 1   ·   "+lastAccent.Value.ToString().Remove(1,2));
            stamp=modified;
        }catch(Exception ex){
            Note(lastAccent.HasValue?"Prévia indisponível · última paleta":"Prévia indisponível · Emerald");
            nextCheck=DateTime.UtcNow.AddSeconds(12);
            if(!lastAccent.HasValue)System.Diagnostics.Debug.WriteLine(ex.Message);
        }finally{reading=false;}
    }
    void ToggleLook(string text,bool initial,Action<bool> apply){
        var box=new CheckBox{Style=(Style)w.FindResource(typeof(CheckBox)),Content=text,Foreground=Brushes.White,IsChecked=initial,Margin=new Thickness(0,6,0,6)};
        box.Click+=delegate{apply(box.IsChecked==true);SaveLook();};
        body.Children.Add(box);
    }
    void Appearance(){
        Line("Aparência",12,"#BDB4AF");
        ToggleLook("Adaptar ao Wallpaper Engine",adaptive,enabled=>{
            adaptive=enabled;Tint(true);Note(note);nextCheck=DateTime.MinValue;CheckWallpaper();
        });
        status=Line(adaptive?note:"Fixo · "+(cfg.accent==""?"Emerald":cfg.accent),12,"#BDB4AF");
        status.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
        ToggleLook("Cantos retos",square,enabled=>{square=enabled;Corners();});
        body.Children.Add(new Border{Height=1,Background=(Brush)Theme["Edge"],Margin=new Thickness(0,8,0,8)});
    }
}



