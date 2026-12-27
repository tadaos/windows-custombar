using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

partial class Bar {
    static double Magnification(int distance,int strength){
        return 1+strength*.01*(distance==0?1:distance==1?.47:distance==2?.15:0);
    }
    static void EaseDock(ScaleTransform scale,double next,bool animate){
        double start=scale.ScaleX;
        if(Math.Abs(next-start)<.001&&next==(double)scale.GetAnimationBaseValue(ScaleTransform.ScaleXProperty))return;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
        scale.ScaleX=scale.ScaleY=next;
        if(!animate)return;
        var transition=new DoubleAnimation(start,next,TimeSpan.FromMilliseconds(145)){
            EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
        };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty,transition);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty,transition);
    }
    void FocusDock(Button current){
        if(icons==null||shelf==null)return;
        int index=current==null?-1:icons.Children.IndexOf(current);
        bool motion=Motion;
        for(int i=0;i<icons.Children.Count;i++){
            var button=icons.Children[i] as Button;
            if(button==null)continue;
            var scale=button.Tag as ScaleTransform;
            if(scale==null)continue;
            double target=index<0||!cfg.zoom||!motion?1:Magnification(Math.Abs(i-index),cfg.zoomAmount);
            EaseDock(scale,target,motion);
        }
    }
}

