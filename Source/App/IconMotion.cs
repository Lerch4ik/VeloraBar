using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

// Only animate the presenter. The surrounding tile, count, hit area and mark stay fixed.
public static class AuraIconMotion {
    // Save the last arranged positions, animate once after a logical list change.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Panel,Dictionary<string,double>> positions=
        new System.Runtime.CompilerServices.ConditionalWeakTable<Panel,Dictionary<string,double>>();
    public static void Reflow(Panel row,bool motion) {
        var slots=positions.GetOrCreateValue(row);
        var before=new Dictionary<string,double>(slots);
        row.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(delegate{
            if(!row.IsLoaded)return;
            slots.Clear();
            foreach(FrameworkElement child in row.Children){
                string id=child.Resources["MotionKey"] as string;
                if(String.IsNullOrEmpty(id))continue;
                double x=child.TranslatePoint(new Point(),row).X,old;
                slots[id]=x;
                if(!motion || !before.TryGetValue(id,out old) || Math.Abs(x-old)<1)continue;
                if(child.RenderTransform!=Transform.Identity && !(child.RenderTransform is TranslateTransform))continue;
                var translate=new TranslateTransform();
                child.RenderTransform=translate;
                var move=new DoubleAnimation(Math.Max(-120,Math.Min(120,old-x)),0,TimeSpan.FromMilliseconds(165)){
                    EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
                translate.BeginAnimation(TranslateTransform.XProperty,move);
            }
        }));
    }
    static bool enabled, dock;
    static int effect, duration, lift, zoom;
    static readonly List<WeakReference> buttons = new List<WeakReference>();

    public static void Configure(bool on, bool isDock, int mode, int ms, int rise, int scale) {
        if(enabled==on && dock==isDock && effect==mode && duration==ms && lift==rise && zoom==scale)return;
        enabled=on; dock=isDock; effect=mode; duration=ms; lift=rise; zoom=scale;
        for(int i=buttons.Count-1;i>=0;i--){
            FrameworkElement b=buttons[i].Target as FrameworkElement;
            if(b==null){buttons.RemoveAt(i);continue;}
            if(b.IsLoaded) Play(b,b.IsMouseOver,false);
        }
    }
    public static void Attach(FrameworkElement b) {
        if(b==null || b.Name=="PlayerCapsule")return;
        foreach(var wr in buttons)if(wr.Target==b)return;
        b.MouseEnter+=Enter;
        b.MouseLeave+=Leave;
        if(b is Button){
            b.PreviewMouseLeftButtonDown+=Down;
            b.LostMouseCapture+=Release;
        }
        b.Unloaded+=Reset;
        if(buttons.Count>=128)buttons.RemoveAll(delegate(WeakReference wr){return !wr.IsAlive;});
        buttons.Add(new WeakReference(b));
    }
    static void Enter(object sender,MouseEventArgs e) {
        FrameworkElement b=(FrameworkElement)sender;
        // The middle strip can be horizontally scrolled to a fraction of a tile.
        if(b.IsLoaded && Mouse.LeftButton==MouseButtonState.Released){
            var window=Window.GetWindow(b);
            var view=window==null?null:window.FindName("AppScroll") as ScrollViewer;
            if(view!=null && view.ScrollableWidth>0 && view.IsAncestorOf(b) && b.ActualWidth<=view.ViewportWidth){
                double x=b.TranslatePoint(new Point(),view).X;
                if(x<-.5 || x+b.ActualWidth>view.ViewportWidth+.5)b.BringIntoView();
            }
        }
        Play(b,true,false);
        Neighbours(b,true);
    }
    static void Leave(object sender,MouseEventArgs e) {
        FrameworkElement b=(FrameworkElement)sender;
        Play(b,false,false);
        Neighbours(b,false);
    }
    static void Down(object sender,MouseButtonEventArgs e) {
        if(enabled && effect!=5) Animate((FrameworkElement)sender,true,false,1,80,0,0,false,true);
    }
    static void Release(object sender,MouseEventArgs e) {
        FrameworkElement b=(FrameworkElement)sender;
        Play(b,b.IsMouseOver,false);
    }
    static void Reset(object sender,RoutedEventArgs e) {
        FrameworkElement b=(FrameworkElement)sender;
        var target=Presenter(b,false);
        if(target!=null)target.RenderTransform=Transform.Identity;
    }
    static void Neighbours(FrameworkElement b,bool hover) {
        Panel row=b.Parent as Panel;
        if(!dock || !enabled || effect==5 || row==null || row.Name!="Apps")return;
        int pos=row.Children.IndexOf(b);
        if(pos<0)return;
        for(int i=pos-1;i<=pos+1;i+=2){
            if(i<0 || i>=row.Children.Count)continue;
            Button other=row.Children[i] as Button;
            if(other!=null && !other.IsMouseOver)Play(other,hover,true);
        }
    }
    static FrameworkElement Presenter(FrameworkElement b,bool apply=true) {
        var grid=b as Grid;
        if(grid!=null && grid.Name=="PowerBox")return grid.Children[0] as FrameworkElement;
        var button=b as Button;
        if(button==null || button.Template==null)return null;
        if(apply)button.ApplyTemplate();
        return button.Template.FindName("MotionContent",button) as FrameworkElement;
    }
    static void Play(FrameworkElement b,bool hover,bool adjacent) {
        Animate(b,hover,false,enabled?effect:5,duration,lift,zoom,adjacent,false);
    }
    static void Tween(Animatable obj,DependencyProperty prop,double end,double ms,bool pulse) {
        double from=(double)obj.GetValue(prop);
        obj.BeginAnimation(prop,null);
        obj.SetValue(prop,pulse?(obj is ScaleTransform?1.0:0.0):end);
        if(!pulse && Math.Abs(from-end)<0.0001)return;
        var anim=new DoubleAnimation(from,end,new Duration(TimeSpan.FromMilliseconds(ms)));
        anim.AutoReverse=pulse;
        anim.FillBehavior=FillBehavior.Stop;
        anim.EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut};
        obj.BeginAnimation(prop,anim,HandoffBehavior.SnapshotAndReplace);
    }
    public static void Animate(FrameworkElement b,bool hover,bool demo,int mode,int ms,int rise,int scale,bool adjacent,bool press) {
        var target=Presenter(b);
        if(target==null)return;
        if(mode==5){target.RenderTransform=Transform.Identity;return;}
        var group=target.RenderTransform as TransformGroup;
        if(group==null || group.IsFrozen || group.Children.Count!=3){
            if(!hover)return;
            group=new TransformGroup();
            group.Children.Add(new ScaleTransform());
            group.Children.Add(new TranslateTransform());
            group.Children.Add(new RotateTransform());
            target.RenderTransformOrigin=new Point(.5,.5);
            target.RenderTransform=group;
        }
        double height=b.ActualHeight>0?b.ActualHeight:b.Height;
        if(double.IsNaN(height))height=36;
        double h=target.ActualHeight>0?target.ActualHeight:Math.Min(28,height);
        double room=Math.Max(0,(height-h)/2-2);
        double y=0, factor=1, angle=0;
        if(hover){
            // Reserve room for zoom on tall content, especially the clock and battery.
            if(mode==0 || mode==4)y=-Math.Min(rise,scale>0?room*.7:room);
            if(mode==3)angle=-9;
            if(adjacent){y=-Math.Min(1,room);scale=9;angle=0;}
            double maxScale=1+2*(room-Math.Abs(y))/Math.Max(1,h);
            factor=Math.Min(maxScale,1+scale/100.0);
            if(mode==3 && !adjacent)factor=Math.Min(factor,1.04);
            if(b.Name=="CalendarButton" || b.Name=="Weather" || b.Name=="Devices"){
                factor=Math.Min(factor,1.08);
                angle=Math.Max(angle,-3);
            }
            if(room<.5 && !adjacent && (scale>0 || rise>0) && mode!=3)factor=.95;
            if(press){factor=.88;y=0;}
            factor=Profile.MotionScale(b.ActualWidth,height,target.ActualWidth,h,y,angle,factor);
        }
        double time=Math.Max(55,hover?ms:ms*.8);
        bool pulse=hover && !adjacent && (demo || mode==2 || mode==3);
        Tween(group.Children[0],ScaleTransform.ScaleXProperty,factor,time,pulse);
        Tween(group.Children[0],ScaleTransform.ScaleYProperty,factor,time,pulse);
        Tween(group.Children[1],TranslateTransform.YProperty,y,time,hover && !adjacent && (mode==0 || demo));
        Tween(group.Children[2],RotateTransform.AngleProperty,angle,time,angle!=0);
    }
}
