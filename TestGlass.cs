using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Bar {
    string CheckGlass(){
        var old=cfg.glass;int mode=environment;bool native=false,tool=false;
        try{
            environment=0;cfg.glass=true;ApplyGlass();
            native=glassBar;
            if(native&&((Border)w.Content).Background!=Theme["GlassTop"])throw new Exception("GlassTop");
            if(shelf!=null){
                tool=((Border)shelf.Content).Background==Theme["GlassDock"];
                if(icons.Children.Count>1){
                    FocusDock((Button)icons.Children[1]);
                    FocusDock(null);
                }
            }
            if(Magnification(0,32)<=Magnification(1,32)||Magnification(2,32)<=1||Magnification(3,32)!=1)throw new Exception("Dock");
            Navigate(1);config.UpdateLayout();
            foreach(int id in new[]{2,3}){
                environment=id;ApplyGlass();
                if(UseGlass||Motion||glassBar||((Border)w.Content).Background!=Theme["Surface"])throw new Exception("Power mode");
            }
            environment=0;ApplyGlass();cfg.glass=false;ApplyGlass();
            if(w.Background!=Theme["Surface"]||((Border)w.Content).Background!=Theme["Surface"])throw new Exception("Solid");
            if(shelf!=null&&((Border)shelf.Content).Background!=Theme["Flyout"])throw new Exception("Dock solid");
        }finally{cfg.glass=old;environment=mode;ApplyGlass();}
        return "effects OK native="+native+" dock="+tool;
    }
}
