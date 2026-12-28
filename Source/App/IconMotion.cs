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
    sealed class Layout {
        public Dictionary<string,double> Slots=new Dictionary<string,double>();
        public bool Queued,Motion;
        public Layout(){}
    }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Panel,Layout> positions=
        new System.Runtime.CompilerServices.ConditionalWeakTable<Panel,Layout>();
    public static void Reflow(Panel row,bool motion) {
        var state=positions.GetOrCreateValue(row);
        state.Motion=motion;
        if(state.Queued)return;
        state.Queued=true;
        row.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(delegate{
            state.Queued=false;
            if(!row.IsLoaded){state.Slots.Clear();return;}
            var next=new Dictionary<string,double>();
            // Measure in panel coordinates. Adding a tile at the end also moves
            // the start of a centered row. Do not animate a user's scroll.
            var window=Window.GetWindow(row);
            var view=window==null?null:window.FindName("AppScroll") as ScrollViewer;
            double origin=window==null?0:row.TranslatePoint(new Point(),window).X+(view==null?0:view.HorizontalOffset);
            bool animate=enabled&&state.Motion&&row.IsVisible&&state.Slots.Count!=0;
            foreach(FrameworkElement child in row.Children){
                string id=child.Resources["MotionKey"] as string;
                if(String.IsNullOrEmpty(id))continue;
                var translate=child.RenderTransform as TranslateTransform;
                if(translate==null&&child.RenderTransform!=Transform.Identity)continue;
                double offset=translate==null?0:translate.X;
                double x=origin+child.TranslatePoint(new Point(),row).X-offset,old;
                next[id]=x;
                if(!animate){
                    if(translate!=null)child.RenderTransform=Transform.Identity;
                    if(child.HasAnimatedProperties)child.BeginAnimation(UIElement.OpacityProperty,null);
                    continue;
                }
                if(!state.Slots.TryGetValue(id,out old)){
                    child.BeginAnimation(UIElement.OpacityProperty,Transition(.05,child.Opacity,170));
                    continue;
                }
                if(Math.Abs(x-old)<1)continue;
                // Continue from the visible position, never store the animated offset as layout.
                double delta=Math.Max(-120,Math.Min(120,old+offset-x));
                translate=new TranslateTransform();
                child.RenderTransform=translate;
                translate.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(delta,0,TimeSpan.FromMilliseconds(165)){
                    EasingFunction=ease,FillBehavior=FillBehavior.Stop});
            }
            state.Slots=next;
        }));
    }
    static DoubleAnimation Transition(double from,double to,int ms){
        return new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms)){EasingFunction=ease,FillBehavior=FillBehavior.Stop};
    }
    public static void LeaveTile(Button button,Canvas layer,bool motion){
        var icon=button.Content as Image;
        if(!enabled||!motion||!button.IsVisible||icon==null||icon.Source==null||layer.Children.Count>=10||icon.ActualWidth<=1)return;
        var point=icon.TranslatePoint(new Point(),layer);
        var shrink=new ScaleTransform();
        var copy=new Image{Source=icon.Source,Width=icon.ActualWidth,Height=icon.ActualHeight,
                           RenderTransformOrigin=new Point(.5,.5),RenderTransform=shrink};
        layer.Children.Add(copy);Canvas.SetLeft(copy,point.X);Canvas.SetTop(copy,point.Y);
        var fade=Transition(button.Opacity,0,120);
        fade.Completed+=delegate{layer.Children.Remove(copy);};
        copy.BeginAnimation(UIElement.OpacityProperty,fade);
        shrink.BeginAnimation(ScaleTransform.ScaleXProperty,Transition(1,.62,120));
        shrink.BeginAnimation(ScaleTransform.ScaleYProperty,Transition(1,.62,120));
    }
    public static void Marker(FrameworkElement bar,double left,bool motion){
        double last=Canvas.GetLeft(bar);
        Canvas.SetLeft(bar,left);
        if(!enabled||!motion||Double.IsNaN(last)){bar.RenderTransform=Transform.Identity;return;}
        if(Math.Abs(left-last)<.5)return;
        var old=bar.RenderTransform as TranslateTransform;
        var move=new TranslateTransform();
        double shift=last+(old==null?0:old.X)-left;
        bar.RenderTransform=move;
        move.BeginAnimation(TranslateTransform.XProperty,Transition(Math.Max(-60,Math.Min(60,shift)),0,85));
    }
    static CubicEase MakeEase(){
        var e=new CubicEase{EasingMode=EasingMode.EaseOut};e.Freeze();return e;
    }
    static readonly CubicEase ease=MakeEase();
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
    static readonly DependencyProperty attached=DependencyProperty.RegisterAttached("HasMotion",typeof(bool),typeof(AuraIconMotion),new PropertyMetadata(false));
    public static void Attach(FrameworkElement b) {
        if(b==null || b.Name=="PlayerCapsule")return;
        if((bool)b.GetValue(attached))return;
        b.SetValue(attached,true);
        b.MouseEnter+=Enter;
        b.MouseLeave+=Leave;
        if(b is Button){
            b.PreviewMouseLeftButtonDown+=Down;
            b.LostMouseCapture+=Release;
            b.PreviewMouseLeftButtonUp+=Up;
        }
        b.Unloaded+=Reset;
        if(buttons.Count>=128)buttons.RemoveAll(delegate(WeakReference wr){return !wr.IsAlive;});
        buttons.Add(new WeakReference(b));
    }
    public static void Launch(Button button,int ms) {
        // Fade the accent layer behind the icon. Keep the image, badge and mark legible.
        button.ApplyTemplate();
        var light=button.Template==null?null:button.Template.FindName("ActiveLight",button) as Border;
        if(light!=null)light.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(ms)){FillBehavior=FillBehavior.Stop});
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
    static void Up(object sender,MouseButtonEventArgs e) {
        var b=(FrameworkElement)sender;
        if(!b.IsMouseCaptured)Play(b,b.IsMouseOver,false);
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
        if(!enabled || effect==5 || row==null || row.Name!="Apps")return;
        if(row.Resources.Contains("DockNeighbours")?!true.Equals(row.Resources["DockNeighbours"]):!dock)return;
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
        // An unloaded folder can already have lost the template's visual tree.
        if(VisualTreeHelper.GetChildrenCount(button)==0&&(!apply||!button.ApplyTemplate()))return null;
        return button.Template.FindName("MotionContent",button) as FrameworkElement;
    }
    static void Play(FrameworkElement b,bool hover,bool adjacent) {
        Animate(b,hover,false,enabled?effect:5,duration,lift,zoom,adjacent,false);
    }
    // Scale X/Y and consecutive hover events share immutable timelines, never clocks.
    struct Curve : IEquatable<Curve> {
        public double From,To,Ms;
        public bool Reverse;
        public bool Equals(Curve other){return From==other.From&&To==other.To&&Ms==other.Ms&&Reverse==other.Reverse;}
        public override int GetHashCode(){return From.GetHashCode()*397^To.GetHashCode()^Ms.GetHashCode()^(Reverse?1:0);}
    }
    static readonly Dictionary<Curve,DoubleAnimation> curves=new Dictionary<Curve,DoubleAnimation>();
    // Uniform zoom uses a single clock so both axes stay in phase.
    static void Apply(Animatable obj,DependencyProperty prop,DoubleAnimationBase timeline) {
        if(obj is ScaleTransform){
            var clock=timeline==null?null:timeline.CreateClock();
            obj.ApplyAnimationClock(ScaleTransform.ScaleXProperty,clock);
            obj.ApplyAnimationClock(ScaleTransform.ScaleYProperty,clock);
        }else obj.BeginAnimation(prop,timeline);
    }
    static void SetRest(Animatable obj,DependencyProperty prop,double rest) {
        obj.SetValue(prop,rest);
        if(obj is ScaleTransform)obj.SetValue(ScaleTransform.ScaleYProperty,rest);
    }
    static void Tween(Animatable obj,DependencyProperty prop,double end,double ms,bool pulse) {
        double rest=pulse?(obj is ScaleTransform?1.0:0.0):end;
        double from=(double)obj.GetValue(prop);
        if(Math.Abs(from-end)<.0001&&Math.Abs(from-rest)<.0001){
            if(obj.HasAnimatedProperties){
                Apply(obj,prop,null);
                if((double)obj.GetValue(prop)!=rest)SetRest(obj,prop,rest);
            }
            return;
        }
        // Explicit From protects a running transition while the new base value is set.
        SetRest(obj,prop,rest);
        var time=TimeSpan.FromMilliseconds(ms);
        if(pulse&&Math.Abs(from-rest)>.0001){
            var sequence=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            sequence.KeyFrames.Add(new LinearDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
            sequence.KeyFrames.Add(new EasingDoubleKeyFrame(end,KeyTime.FromTimeSpan(time),ease));
            sequence.KeyFrames.Add(new EasingDoubleKeyFrame(rest,KeyTime.FromTimeSpan(time+time),ease));
            Apply(obj,prop,sequence);return;
        }
        var key=new Curve{From=from,To=end,Ms=ms,Reverse=pulse};
        DoubleAnimation anim;
        if(!curves.TryGetValue(key,out anim)){
            anim=new DoubleAnimation(from,end,time){AutoReverse=pulse,FillBehavior=FillBehavior.Stop,EasingFunction=ease};
            anim.Freeze();
            if(curves.Count>=96)curves.Clear();
            curves.Add(key,anim);
        }
        Apply(obj,prop,anim);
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
            if(adjacent){y=-Math.Min(Math.Min(1,rise),room);scale=Math.Min(9,scale);angle=0;}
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
        Tween(group.Children[1],TranslateTransform.YProperty,y,time,hover && !adjacent && (mode==0 || demo));
        Tween(group.Children[2],RotateTransform.AngleProperty,angle,time,angle!=0);
    }
}
