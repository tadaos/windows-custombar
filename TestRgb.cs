using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Bar {
    string CheckRgb(){
        if(!testing)throw new InvalidOperationException();
        cfg.rgbMode=0;cfg.rgbHex="#8000FF";
        var selector=new RgbPicker();
        foreach(var c in new[]{Colors.Red,Colors.Green,Colors.Blue,Colors.Cyan,Colors.White,Colors.Black,Colors.Magenta,Color.FromRgb(243,24,200)}){
            selector.SetColor(c);
            if(selector.Selected!=c)throw new Exception("RGB picker "+c);
        }
        if(RgbPicker.Hsv(360,1,1)!=Colors.Red)throw new Exception("RGB hue");
        RenderRgbTest("TadaoBar-RGB.png");
        cfg.rgbMode=2;cfg.rgbLevel=100;rgbSample=Color.FromRgb(160,200,240);
        RgbBoost=0;
        if(RgbChoice()!=rgbSample)throw new Exception("Original color");
        RgbBoost=100;
        if(RgbCode(RgbChoice().Value)!="#0078F0")throw new Exception("Full saturation");
        RgbBoost=60;
        if(RgbCode(RgbChoice().Value)!="#4098F0")throw new Exception("Saturation");
        cfg.rgbMode=1;RgbBoost=25;
        if(RgbChoice()!=BoostRgb(RgbSource().Value,25))throw new Exception("Theme boost");
        cfg.rgbMode=2;
        if(RgbBoost!=60||BoostRgb(Colors.White,100)!=Colors.White||BoostRgb(Colors.Black,100)!=Colors.Black)throw new Exception("Neutral colors");
        var size=RenderRgbTest("TadaoBar-RGB-Sync.png");
        cfg.rgbMode=0;cfg.rgbHex="#FF4080";cfg.rgbLevel=50;
        if(RgbCode(RgbChoice().Value)!="#802040")throw new Exception("RGB scaling");
        cfg.rgbMode=1;if(!RgbChoice().HasValue)throw new Exception("RGB theme");
        cfg.rgbMode=2;rgbSample=Colors.Blue;cfg.rgbLevel=100;
        if(RgbChoice()!=Colors.Blue)throw new Exception("RGB wallpaper");
        return " RGB "+size+" OK";
    }
    Size RenderRgbTest(string file){
        ShowRgb();
        var root=(Border)panel.Child;
        root.Measure(new Size(380,900));root.Arrange(new Rect(root.DesiredSize));root.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth),(int)Math.Ceiling(root.ActualHeight),96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var f=System.IO.File.Create(System.IO.Path.Combine(System.IO.Path.GetTempPath(),file)))png.Save(f);
        var size=root.DesiredSize;
        panel.IsOpen=false;return size;
    }
}
