using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Runtime.InteropServices;


partial class Bar {
    [StructLayout(LayoutKind.Sequential)]
    struct GlassMargins { public int left,right,top,bottom; }
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd,ref GlassMargins margins);
    [StructLayout(LayoutKind.Sequential)]
    struct AccentPolicy { public int state,flags,color,animation; }
    [StructLayout(LayoutKind.Sequential)]
    struct CompositionData { public int attribute;public IntPtr data;public UIntPtr length; }
    [DllImport("user32.dll")] static extern bool SetWindowCompositionAttribute(IntPtr h,ref CompositionData data);
    bool glassBar;
    bool UseGlass {get{return cfg.glass&&!lowPower&&!SystemParameters.HighContrast;}}
    bool Motion {get{return cfg.motion&&!lowPower&&SystemParameters.ClientAreaAnimation;}}
    static readonly string[] materials={"GlassTop","GlassDock","GlassWidget","GlassPanel","GlassFinder","GlassIsland"};
    static readonly int[] adjustment={0,12,8,-5,0,-10};
    void GlassBrushes(){
        for(int i=0;i<materials.Length;i++){
            var source=(SolidColorBrush)Theme[i==0?"Surface":"Flyout"];
            var tint=source.Clone();
            tint.Opacity=1-Clamp(cfg.transparency+adjustment[i],5,56)/100.0;
            Theme[materials[i]]=tint;
        }
        Theme["GlassEdge"]=new SolidColorBrush(Color.FromArgb(54,235,250,255));
    }
    // Regular WPF appbar uses a DWM backdrop over the entire client area.
    void TopMaterial(){
        var src=PresentationSource.FromVisual(w) as HwndSource;
        if(src==null||src.IsDisposed||(!UseGlass&&!glassBar))return;
        bool applied=false;
        try{
            var margins=new GlassMargins{left=-1,right=-1,top=-1,bottom=-1};
            int dark=1,acrylic=3;
            if(UseGlass){
                DwmSetWindowAttribute(src.Handle,20,ref dark,4);
                applied=DwmExtendFrameIntoClientArea(src.Handle,ref margins)==0&&DwmSetWindowAttribute(src.Handle,38,ref acrylic,4)==0;
            }
            if(!applied){
                int none=1;margins=new GlassMargins();
                DwmSetWindowAttribute(src.Handle,38,ref none,4);
                DwmExtendFrameIntoClientArea(src.Handle,ref margins);
            }
            src.CompositionTarget.BackgroundColor=applied?Colors.Transparent:Colors.Black;
        }catch(Exception){applied=false;}
        glassBar=applied;
        if(applied)w.Background=Brushes.Transparent;
        else w.SetResourceReference(Window.BackgroundProperty,"Surface");
        PaintFrame((Border)w.Content,applied,"GlassTop");
    }
    static void PaintFrame(Border frame,bool active,string material){
        frame.SetResourceReference(Border.BackgroundProperty,active?material:material=="GlassTop"?"Surface":"Flyout");
        frame.SetResourceReference(Border.BorderBrushProperty,active?"GlassEdge":"Edge");
    }
    // Transparent WPF popups and tool windows have separate, layered HWNDs.
    static bool AccentBlur(IntPtr handle,bool enabled){
        int size=Marshal.SizeOf(typeof(AccentPolicy));
        var data=new CompositionData{attribute=19,data=Marshal.AllocHGlobal(size),length=(UIntPtr)size};
        try{
            var policy=new AccentPolicy{state=enabled?4:0,color=enabled?0x18191614:0};
            Marshal.StructureToPtr(policy,data.data,false);
            return SetWindowCompositionAttribute(handle,ref data)&&enabled;
        }catch(Exception){return false;}
        finally{Marshal.FreeHGlobal(data.data);}
    }
    void Material(Border frame,string key){
        if(frame==null)return;
        var source=PresentationSource.FromVisual(frame) as HwndSource;
        if(source==null||source.IsDisposed)return;
        bool active=false;
        bool requested=UseGlass&&(key!="GlassDock"||!folded);
        if(requested||frame.ReadLocalValue(BlurFlag)!=DependencyProperty.UnsetValue){
            active=AccentBlur(source.Handle,requested);
            if(active)frame.SetValue(BlurFlag,true);else frame.ClearValue(BlurFlag);
        }
        PaintFrame(frame,active,key);
    }
    static readonly DependencyProperty BlurFlag=DependencyProperty.RegisterAttached("HasGlass",typeof(bool),typeof(Bar),new PropertyMetadata(false));
    void ApplyGlass(){
        TopMaterial();
        if(shelf!=null)Material(shelf.Content as Border,"GlassDock");
        foreach(var win in cards)Material(win.Content as Border,"GlassWidget");
        if(finder!=null)Material(finder.Content as Border,"GlassFinder");
        if(panel.IsOpen)Material(panel.Child as Border,"GlassPanel");
        if(island.IsOpen)Material(island.Child as Border,"GlassIsland");
    }
    void EnterSurface(UIElement target){
        if(!Motion||target==null)return;
        var ease=new QuadraticEase{EasingMode=EasingMode.EaseOut};
        var offset=new TranslateTransform();target.RenderTransform=offset;
        offset.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-5,0,TimeSpan.FromMilliseconds(155)){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
        target.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.25,1,TimeSpan.FromMilliseconds(140)){FillBehavior=FillBehavior.Stop});
    }
    void MenuEffect(ContextMenu popup){
        popup.Opened+=delegate{
            popup.ApplyTemplate();
            if(VisualTreeHelper.GetChildrenCount(popup)==0)return;
            var frame=VisualTreeHelper.GetChild(popup,0) as Border;
            Material(frame,"GlassPanel");EnterSurface(frame);
        };
    }
    void InitEffects(){
        w.Loaded+=delegate{TopMaterial();};
        MenuEffect(menu);
        panel.Opened+=delegate{Material(panel.Child as Border,"GlassPanel");EnterSurface(panel.Child);};
        island.Opened+=delegate{Material(island.Child as Border,"GlassIsland");};
    }
    void EffectsPage(){
        var box=Group("Vidro e movimento");
        Switch(box,"Vidro fosco (Glassmorphism)",cfg.glass,v=>{cfg.glass=v;ApplyGlass();SaveConfig();Navigate(1);});
        if(cfg.glass){
            Range(box,"Transparência",10,45,cfg.transparency,"%",v=>{cfg.transparency=v;GlassBrushes();});
            box.Children.Add(Caption(lowPower?"Vidro pausado neste perfil.":SystemParameters.HighContrast?"Vidro pausado pelo alto contraste.":glassBar?"O dock e os widgets ficam mais transparentes que os menus.":"O Windows não disponibilizou o efeito na barra. O fundo sólido foi mantido.",13,true));
        }
        Switch(box,"Animações da interface",cfg.motion,v=>{cfg.motion=v;FocusDock(null);SaveConfig();});
        box.Children.Add(Caption("O vidro e as animações pausam nos perfis Gaming e Cinema.",13,true));
    }
}


