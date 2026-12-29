using System;
using System.Windows;
using System.Windows.Input;
using PickerKey=System.Windows.Input.Key;
using System.Windows.Media;

// HSV coordinates are retained while dragging through white and black.
sealed class RgbPicker : FrameworkElement {
    double hue=210,saturation,value;
    bool rail;
    readonly LinearGradientBrush spectrum=new LinearGradientBrush();
    readonly LinearGradientBrush white=new LinearGradientBrush(Colors.White,Color.FromArgb(0,255,255,255),0);
    readonly LinearGradientBrush black=new LinearGradientBrush(Color.FromArgb(0,0,0,0),Colors.Black,90);
    public Action<Color> Preview;
    public Action Commit;
    public RgbPicker(){
        Height=172;Margin=new Thickness(0,7,0,5);Focusable=true;Cursor=Cursors.Cross;
        spectrum.StartPoint=new Point(0,0);spectrum.EndPoint=new Point(1,0);
        for(int i=0;i<=6;i++)spectrum.GradientStops.Add(new GradientStop(Hsv(i*60,1,1),i/6.0));
        ToolTip="Arraste no quadro para ajustar saturação e brilho. Use a faixa para mudar o matiz.";
        System.Windows.Automation.AutomationProperties.SetName(this,"Seletor de cor. Setas ajustam saturação e brilho. Shift e setas mudam o matiz.");
    }
    static double Unit(double n){return Math.Max(0,Math.Min(1,n));}
    internal static Color Hsv(double h,double s,double v){
        double sector=h/60;
        double a=v*s,b=a*(1-Math.Abs(sector%2-1)),m=v-a;
        double r=0,g=0,blue=0;
        switch((int)sector%6){
            case 0:r=a;g=b;break;
            case 1:r=b;g=a;break;
            case 2:g=a;blue=b;break;
            case 3:g=b;blue=a;break;
            case 4:r=b;blue=a;break;
            case 5:r=a;blue=b;break;
        }
        return Color.FromRgb((byte)Math.Round((r+m)*255),(byte)Math.Round((g+m)*255),(byte)Math.Round((blue+m)*255));
    }
    public Color Selected {get{return Hsv(hue,saturation,value);}}
    public void SetColor(Color c){
        var rgb=System.Drawing.Color.FromArgb(c.R,c.G,c.B);
        int high=Math.Max(c.R,Math.Max(c.G,c.B)),low=Math.Min(c.R,Math.Min(c.G,c.B));
        if(high!=low)hue=rgb.GetHue();
        value=high/255.0;
        if(high!=0)saturation=1-low/(double)high;
        InvalidateVisual();
    }
    Rect Area {get{return new Rect(1,1,Math.Max(1,ActualWidth-2),ActualHeight-35);}}
    Rect Rail {get{return new Rect(1,ActualHeight-21,Math.Max(1,ActualWidth-2),14);}}
    static void Mark(DrawingContext dc,Point point,Color color){
        dc.DrawEllipse(new SolidColorBrush(color),new Pen(Brushes.Black,4),point,7,7);
        dc.DrawEllipse(null,new Pen(Brushes.White,2),point,7,7);
    }
    protected override void OnRender(DrawingContext dc){
        if(ActualHeight<40)return;
        var a=Area;var t=Rail;
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        dc.DrawRoundedRectangle(new SolidColorBrush(Hsv(hue,1,1)),null,a,7,7);
        dc.DrawRoundedRectangle(white,null,a,7,7);
        dc.DrawRoundedRectangle(black,new Pen(new SolidColorBrush(Color.FromArgb(45,255,255,255)),1),a,7,7);
        dc.DrawRoundedRectangle(spectrum,null,t,7,7);
        Mark(dc,new Point(a.Left+7+saturation*(a.Width-14),a.Top+7+(1-value)*(a.Height-14)),Selected);
        Mark(dc,new Point(t.Left+7+hue/360*(t.Width-14),t.Top+7),Hsv(hue,1,1));
    }
    void Pick(Point p){
        var a=rail?Rail:Area;
        double x=Unit((p.X-a.Left-7)/Math.Max(1,a.Width-14));
        if(rail){hue=x*360;if(saturation==0||value==0){saturation=1;value=1;}}
        else{saturation=x;value=1-Unit((p.Y-a.Top-7)/(a.Height-14));}
        InvalidateVisual();if(Preview!=null)Preview(Selected);
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
        var p=e.GetPosition(this);rail=p.Y>Area.Bottom+6;
        Focus();CaptureMouse();Pick(p);e.Handled=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed)Pick(e.GetPosition(this));
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){
        if(IsMouseCaptured){Pick(e.GetPosition(this));ReleaseMouseCapture();e.Handled=true;}
    }
    protected override void OnLostMouseCapture(MouseEventArgs e){
        base.OnLostMouseCapture(e);if(Commit!=null)Commit();
    }
    protected override void OnKeyDown(KeyEventArgs e){
        if(e.Key!=PickerKey.Left&&e.Key!=PickerKey.Right&&e.Key!=PickerKey.Up&&e.Key!=PickerKey.Down)return;
        int sign=e.Key==PickerKey.Left||e.Key==PickerKey.Down?-1:1;
        if((Keyboard.Modifiers&ModifierKeys.Shift)!=0){
            hue=(hue+sign*3+360)%360;
            if(saturation==0||value==0){saturation=1;value=1;}
        }
        else if(e.Key==PickerKey.Left||e.Key==PickerKey.Right)saturation=Unit(saturation+sign*.01);
        else value=Unit(value+sign*.01);
        InvalidateVisual();if(Preview!=null)Preview(Selected);if(Commit!=null)Commit();e.Handled=true;
    }
}
