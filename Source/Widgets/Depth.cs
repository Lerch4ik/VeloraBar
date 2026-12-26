using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Xml.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Shapes;

public class AuraDepthOptions {
    public int Font=6, Color, Size=174, Alpha=96, Softness=36, Fade=52;
    public double X=50,Y=16;
    public bool Hidden, Date=true, Heavy=true, Short;
    public int[] Ridge=new int[0]; // alternating x, y in thousandths
}

public class AuraDepth {
    const double W=1200;
    static double H {get{var r=System.Windows.Forms.Screen.PrimaryScreen.Bounds;return W*r.Height/r.Width;}}
    static readonly string[] Fonts={"Segoe UI","Bahnschrift","Arial","Georgia","Consolas","Segoe UI Light","Segoe UI Variable Display, Segoe UI","Arial Black"};
    static readonly string[] Colors={"#FFFFFF","#FFEDCC","#BADFFF","#F5CFFF","#BFFFE2","#161824"};
    static AuraDepthOptions active;
    static readonly CultureInfo Ru=CultureInfo.GetCultureInfo("ru-RU");
    static readonly XmlSerializer Codec=new XmlSerializer(typeof(AuraDepthOptions));
    static int Limit(int x,int a,int b){return Math.Max(a,Math.Min(b,x));}

    internal static double Position(double value){
        return double.IsNaN(value)?0:Math.Round(Math.Max(0,Math.Min(100,value)),2);
    }
    static AuraDepthOptions Load(string path){
        if(String.IsNullOrEmpty(path)) return active??new AuraDepthOptions();
        if(!File.Exists(path))return new AuraDepthOptions();
        using(var file=File.OpenRead(path)){
            if(file.Length>65536)throw new InvalidDataException();
            var o=(AuraDepthOptions)Codec.Deserialize(file);
            o.Font=Limit(o.Font,0,Fonts.Length-1); o.Color=Limit(o.Color,0,Colors.Length-1);
            o.X=Position(o.X); o.Y=Position(o.Y);
            o.Size=Limit(o.Size,35,300); o.Alpha=Limit(o.Alpha,15,100); o.Softness=Limit(o.Softness,0,100); o.Fade=Limit(o.Fade,0,100);
            if(o.Ridge==null || o.Ridge.Length>2002)o.Ridge=new int[0];
            return o;
        }
    }
    static SortedDictionary<int,int> Points(AuraDepthOptions o){
        var p=new SortedDictionary<int,int>();
        for(int i=1;i<o.Ridge.Length;i+=2)p[Limit(o.Ridge[i-1],0,1000)]=Limit(o.Ridge[i],0,1000);
        return p;
    }
    static PointCollection Edge(AuraDepthOptions o,double height){
        var line=new PointCollection();
        foreach(var p in Points(o)) line.Add(new Point(p.Key*W/1000,p.Value*height/1000));
        if(line.Count>0){
            line.Insert(0,new Point(0,line[0].Y));
            line.Add(new Point(W,line[line.Count-1].Y));
        }
        return line;
    }
    // Measure visible glyphs once per time/style, excluding line padding.
    // Preview drags change position frequently while these metrics stay fixed.
    static string measuredText;
    static int measuredFont=-1, measuredSize;
    static bool measuredBold;
    static double inkTop, inkBottom;
    static void ApplyFade(TextBlock digits,AuraDepthOptions o){
        if(measuredText!=digits.Text || measuredFont!=o.Font ||
           measuredSize!=o.Size || measuredBold!=o.Heavy){
            var face=new Typeface(digits.FontFamily,digits.FontStyle,digits.FontWeight,digits.FontStretch);
            var metrics=new FormattedText(digits.Text,CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,face,digits.FontSize,Brushes.White,1.0);
            inkBottom=metrics.Height+metrics.OverhangAfter;
            inkTop=inkBottom-metrics.Extent;
            measuredText=digits.Text; measuredFont=o.Font;
            measuredSize=o.Size; measuredBold=o.Heavy;
        }
        var end=System.Windows.Media.Colors.White;
        end.A=(byte)Math.Round(255*(1-o.Fade/100.0));
        var fade=new LinearGradientBrush{
            MappingMode=BrushMappingMode.Absolute,
            StartPoint=new Point(0,inkTop),EndPoint=new Point(0,inkBottom)
        };
        fade.GradientStops.Add(new GradientStop(System.Windows.Media.Colors.White,0));
        fade.GradientStops.Add(new GradientStop(end,1));
        fade.Freeze();
        digits.OpacityMask=fade;
    }
    // Both surfaces measure the same text in a 1200-unit coordinate space.
    static StackPanel Draw(AuraDepthOptions o, out Rect bounds){return DrawAt(o,H,out bounds);}
    static StackPanel DrawAt(AuraDepthOptions o,double heightUnits,out Rect bounds){
        var now=DateTime.Now;
        var block=new StackPanel{Opacity=o.Alpha/100.0};
        var color=(Color)ColorConverter.ConvertFromString(Colors[o.Color]);
        // Keep the digit baseline and its intersection with the ridge fixed.
        block.Children.Add(new TextBlock{
            Visibility=o.Date?Visibility.Visible:Visibility.Hidden,
            Text=Ru.TextInfo.ToTitleCase(now.ToString("dddd",Ru))+"  ·  "+now.ToString("d MMMM",Ru),
            FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI"),FontSize=o.Size*.142,
            Foreground=new SolidColorBrush(color),FontWeight=FontWeights.SemiBold,
            HorizontalAlignment=HorizontalAlignment.Center});
        var digits=new TextBlock{
            Text=now.ToString(o.Short?"h:mm":"HH:mm",CultureInfo.InvariantCulture),
            Foreground=new SolidColorBrush(color),FontFamily=new FontFamily(Fonts[o.Font]),FontSize=o.Size,
            FontWeight=o.Heavy?FontWeights.Bold:FontWeights.Normal,
            Margin=new Thickness(0,-o.Size*.085,0,0),
            HorizontalAlignment=HorizontalAlignment.Center};
        System.Windows.Documents.Typography.SetNumeralAlignment(digits,FontNumeralAlignment.Tabular);
        ApplyFade(digits,o);
        block.Children.Add(digits);
        block.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        var s=block.DesiredSize;
        double x=(W-s.Width)*o.X/100,y=(heightUnits-s.Height)*o.Y/100;
        bounds=new Rect(x,y,s.Width,s.Height);
        var edge=Edge(o,heightUnits);
        if(edge.Count>0 && o.Softness>0){
            // Work in the same design coordinates in preview and on the desktop.
            // Include nearby slopes outside the clock bounds when measuring distance.
            double radius=Math.Max(.5,4.0*o.Softness/100.0);
            int pad=(int)Math.Ceiling(radius)+2;
            int width=(int)Math.Ceiling(s.Width)+pad*2;
            int height=(int)Math.Ceiling(s.Height);
            var ridge=new double[width];
            int j=1;
            for(int i=0;i<width;i++){
                double px=Math.Max(0,Math.Min(W,x+i-pad+.5));
                while(j<edge.Count-1 && edge[j].X<=px)j++;
                Point a=edge[j-1],b=edge[j];
                double t=b.X>a.X?(px-a.X)/(b.X-a.X):0;
                ridge[i]=a.Y+(b.Y-a.Y)*t-y;
            }
            var alpha=AuraFeather.Mask(ridge,height,radius,pad);
            var bitmap=BitmapSource.Create(width-2*pad,height,96,96,PixelFormats.Pbgra32,null,alpha,4*(width-2*pad));
            bitmap.Freeze();
            var brush=new ImageBrush(bitmap){Stretch=Stretch.Fill};
            brush.Freeze();
            block.OpacityMask=brush;
        }else if(edge.Count>0){
            var mask=new StreamGeometry();
            using(var g=mask.Open()){
                g.BeginFigure(new Point(-x,-y),true,true);
                foreach(var pt in edge)g.LineTo(new Point(pt.X-x,pt.Y-y),true,false);
                g.LineTo(new Point(W-x,-y),true,false);
            }
            mask.Freeze(); block.Clip=mask;
        }
        return block;
    }
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr hwnd,int index,int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    static readonly Dictionary<string,Window> clocks=new Dictionary<string,Window>();
    static readonly Dictionary<string,Window> copies=new Dictionary<string,Window>();
    static bool mirror;
    static Window plain;
    public static void SetDisplays(bool all,Window source){
        if(mirror==all && plain==source)return;
        mirror=all;plain=source;Refresh();
    }
    static void Prune(Dictionary<string,Window> windows,HashSet<string> keep){
        foreach(string name in new List<string>(windows.Keys)){
            if(keep.Contains(name))continue;
            var w=windows[name];windows.Remove(name);w.Content=null;w.Close();
        }
    }
    static Window Layer(Dictionary<string,Window> windows,string name){
        Window w;
        if(windows.TryGetValue(name,out w))return w;
        w=new Window{Title="VeloraBar Depth",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            ShowActivated=false,ShowInTaskbar=false,AllowsTransparency=true,Background=Brushes.Transparent,
            Width=1,Height=1,WindowStartupLocation=WindowStartupLocation.Manual};
        w.SourceInitialized+=delegate{
            var h=new WindowInteropHelper(w).Handle;
            SetWindowLongW(h,-20,GetWindowLongW(h,-20)|0x080000A0);
        };
        w.Closed+=delegate{windows.Remove(name);};
        windows[name]=w;
        return w;
    }
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flag);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    static IntPtr DesktopHost(){
        var list=IconList();
        return list==IntPtr.Zero?GetShellWindow():GetAncestor(list,2); // GA_ROOT
    }
    // Insert immediately above Explorer's desktop, without activating the clock
    // or joining the topmost band. HWND_BOTTOM can end up behind WorkerW.
    internal static IntPtr ClockAnchor(IntPtr desktop,IntPtr clock){
        if(desktop==IntPtr.Zero)return new IntPtr(1);
        var above=GetWindow(desktop,3); // GW_HWNDPREV
        if(above==clock)return clock;
        return above==IntPtr.Zero||(GetWindowLongW(above,-20)&8)!=0?IntPtr.Zero:above;
    }
    internal static void RepairLayer(IntPtr h,IntPtr desktop){
        if(h==IntPtr.Zero||desktop==IntPtr.Zero)return;
        if(IsIconic(h))ShowWindowAsync(h,4); // SW_SHOWNOACTIVATE
        // Only raise a buried clock. Do not reorder healthy mirrored layers.
        var next=desktop;
        for(int i=0;i<4096;i++){
            next=GetWindow(next,2); // GW_HWNDNEXT
            if(next==IntPtr.Zero)return;
            if(next!=h)continue;
            SetWindowPos(h,ClockAnchor(desktop,h),0,0,0,0,0x13);
            return;
        }
    }
    public static void RepairDesktop(){
        if(clocks.Count+copies.Count==0)return;
        var desktop=DesktopHost();
        foreach(var w in clocks.Values)RepairLayer(new WindowInteropHelper(w).Handle,desktop);
        foreach(var w in copies.Values)RepairLayer(new WindowInteropHelper(w).Handle,desktop);
    }
    static void Place(Window w,FrameworkElement visual,System.Drawing.Rectangle screen,Rect box,double scale){
        int[] pos=AuraClockLayout.Pixels(screen.Left,screen.Top,screen.Width,screen.Height,
            box.X,box.Y,box.Width,box.Height,scale);
        // Keep the fractional origin and size of the editor mask inside the integer HWND.
        var frame=new Canvas{Width=pos[2]/scale,Height=pos[3]/scale};
        Canvas.SetLeft(visual,box.X-(pos[0]-screen.Left)/scale);
        Canvas.SetTop(visual,box.Y-(pos[1]-screen.Top)/scale);
        visual.Width=box.Width;visual.Height=box.Height;
        frame.Children.Add(visual);
        w.Content=new Viewbox{Stretch=Stretch.Fill,Child=frame};
        if(w.WindowState==WindowState.Minimized)w.WindowState=WindowState.Normal;
        if(!w.IsVisible)w.Show();
        w.UpdateLayout();
        // SetWindowPos consumes physical virtual-desktop coordinates, including negative origins.
        // Viewbox adjusts the WPF content to the receiving window's DPI.
        var h=new WindowInteropHelper(w).Handle;
        var after=ClockAnchor(DesktopHost(),h);
        if(!SetWindowPos(h,after,pos[0],pos[1],pos[2],pos[3],after==h?0x14u:0x10u))
            SetWindowPos(h,IntPtr.Zero,pos[0],pos[1],pos[2],pos[3],0x14);
    }
    static void ClearDepth(){
        active=null;infoLines.Clear();
        Prune(clocks,new HashSet<string>());
    }
    public static void Stop(){
        ClearDepth();plain=null;mirror=false;
        Prune(copies,new HashSet<string>());
    }
    public static void Restore(string file){if(File.Exists(file)){var o=Load(file);if(!o.Hidden)Show(o);else ClearDepth();}}
    public static void CopyLayout(string source,string target,bool apply){
        if(!File.Exists(source))throw new FileNotFoundException();
        var o=Load(source);
        if(apply)o.Hidden=false;
        string temp=target+".tmp";
        using(var f=File.Create(temp))Codec.Serialize(f,o);
        if(File.Exists(target))File.Replace(temp,target,apply?target+".bak":null);
        else File.Move(temp,target);
        if(apply)Show(o);
    }
    static string info="";
    static readonly List<TextBlock> infoLines=new List<TextBlock>();
    public static void UpdateInfo(string s){
        s=s??"";
        if(s==info)return;
        bool layout=(s.Length==0)!=(info.Length==0);
        info=s;
        if(layout && active!=null)Refresh();
        else foreach(var t in infoLines)t.Text=s;
    }
    static void Show(AuraDepthOptions o){active=o;Refresh();}
    public static void Refresh(){
        if(active==null && plain==null && copies.Count==0)return;
        infoLines.Clear();
        var depthKeys=new HashSet<string>();
        var plainKeys=new HashSet<string>();
        var source=mirror && plain!=null && plain.IsVisible
            ?System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(plain).Handle):null;
        foreach(var display in System.Windows.Forms.Screen.AllScreens){
            var r=display.Bounds;
            if(r.Width<1 || r.Height<1)continue;
            string key=display.DeviceName;
            if(active!=null && !active.Hidden && (mirror || display.Primary)){
                Rect b;
                double scale=r.Width/W;
                var block=DrawAt(active,r.Height/scale,out b);
                FrameworkElement content=block;
                // Keep the mask exactly the size of the original digits.
                if(info.Length>0 && b.Bottom+25<=r.Height/scale){
                    double width=Math.Min(W,Math.Max(345,b.Width));
                    double x=Math.Max(0,Math.Min(W-width,b.X+(b.Width-width)/2));
                    var canvas=new Canvas{Width=width,Height=b.Height+25};
                    block.Width=b.Width;block.Height=b.Height;
                    Canvas.SetLeft(block,b.X-x);
                    canvas.Children.Add(block);
                    var label=new TextBlock{Width=width,Text=info,FontSize=13,
                        TextTrimming=TextTrimming.CharacterEllipsis,TextAlignment=TextAlignment.Center,
                        Foreground=((TextBlock)block.Children[1]).Foreground,Opacity=block.Opacity};
                    Canvas.SetTop(label,b.Height+2);canvas.Children.Add(label);
                    infoLines.Add(label);content=canvas;
                    b=new Rect(x,b.Y,width,canvas.Height);
                }
                Place(Layer(clocks,key),content,r,b,scale);
                depthKeys.Add(key);
            }
            if(source!=null && source.DeviceName!=key && plain.ActualWidth>0 && plain.ActualHeight>0){
                var p=plain.PointToScreen(new Point(0,0));
                var end=plain.PointToScreen(new Point(plain.ActualWidth,plain.ActualHeight));
                var bounds=source.Bounds;
                double x=(p.X-bounds.X)/Math.Max(1,bounds.Width-end.X+p.X);
                double y=(p.Y-bounds.Y)/Math.Max(1,bounds.Height-end.Y+p.Y);
                var w=Layer(copies,key);
                if(!w.IsVisible){
                    w.Show();
                    SetWindowPos(new WindowInteropHelper(w).Handle,new IntPtr(1),r.Left+r.Width/2,r.Top+r.Height/2,1,1,0x10);
                }
                var dpi=PresentationSource.FromVisual(w).CompositionTarget.TransformToDevice.M11;
                var visual=new Border{Width=plain.ActualWidth,Height=plain.ActualHeight,
                    Background=new VisualBrush((Visual)plain.Content)};
                Place(w,visual,r,new Rect(x*(r.Width/dpi-visual.Width),y*(r.Height/dpi-visual.Height),
                    visual.Width,visual.Height),dpi);
                plainKeys.Add(key);
            }
        }
        Prune(clocks,depthKeys);Prune(copies,plainKeys);
    }

    Window dialog;
    Grid stage;
    Canvas layer,marks;
    Image photo;
    SortedDictionary<int,int> points;
    T Get<T>(string name) where T:class{return (T)dialog.FindName(name);}
    int Dial(string name){return (int)Get<Slider>(name).Value;}
    bool On(string name){return Get<CheckBox>(name).IsChecked==true;}
    AuraDepthOptions Read(){
        var values=new List<int>();
        foreach(var p in points){values.Add(p.Key);values.Add(p.Value);}
        return new AuraDepthOptions{Font=Get<ListBox>("Face").SelectedIndex,Color=Get<ListBox>("Tint").SelectedIndex,
            X=Position(Get<Slider>("Across").Value),Y=Position(Get<Slider>("Down").Value),Size=Dial("SizeDial"),Alpha=Dial("Alpha"),Softness=Dial("Softness"),Fade=Dial("Fade"),
            Heavy=On("Heavy"),Date=On("DateLine"),Short=On("ShortTime"),Ridge=values.ToArray()};
    }
    Rect digitArea;
    bool moving;
    void Preview(){
        if(moving)return;
        foreach(var name in new[]{"Fade","Softness","SizeDial","Alpha","Across","Down"})
            Get<TextBlock>(name+"Value").Text=Get<Slider>(name).Value.ToString("0.##")+(name=="SizeDial"?"":" %");

        var o=Read(); Rect b;
        var text=Draw(o,out b);digitArea=b;
        layer.Children.Clear(); Canvas.SetLeft(text,b.X); Canvas.SetTop(text,b.Y); layer.Children.Add(text);
        marks.Children.Clear();
        if(!On("Guide")||points.Count==0)return;
        foreach(var pen in new Brush[]{Brushes.MidnightBlue,Brushes.Aquamarine})
            marks.Children.Add(new Polyline{Points=Edge(o,H),Stroke=pen,StrokeThickness=pen==Brushes.Aquamarine?3:6});
        if(points.Count<=60)foreach(var p in points){
            var dot=new Ellipse{Width=12,Height=12,Stroke=Brushes.MidnightBlue,Fill=Brushes.White,StrokeThickness=2};
            Canvas.SetLeft(dot,p.Key*W/1000-6);Canvas.SetTop(dot,p.Value*H/1000-6);marks.Children.Add(dot);
        }
    }
    int last=-1;
    void Trace(Point pt,bool erase){
        int x=Limit((int)Math.Round(pt.X*1000/W),0,1000),y=Limit((int)Math.Round(pt.Y*1000/H),0,1000);
        int nearest=-1; double best=double.MaxValue;
        var drop=new List<int>();
        foreach(var p in points){
            double d=Math.Pow(p.Key-x,2)+Math.Pow((p.Value-y)*H/W,2);
            if(d<best){best=d;nearest=p.Key;}
            if(Math.Abs(p.Key-x)<=3 || (last>=0 && p.Key>Math.Min(last,x)&&p.Key<Math.Max(last,x)))drop.Add(p.Key);
        }
        if(erase)points.Remove(nearest);
        else{
            foreach(int k in drop)points.Remove(k);
            points[x]=y;last=x;
        }
        Get<CheckBox>("Guide").IsChecked=true; Preview();
    }
    void Detect(Point? seed=null){
        if(photo.Source==null)return;
        const int w=1000;
        int h=Limit((int)Math.Round(w*H/W),40,1800);
        var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())dc.DrawRectangle(new ImageBrush(photo.Source){Stretch=Stretch.UniformToFill},null,new Rect(0,0,w,h));
        bitmap.Render(visual);
        byte[] rgb=new byte[w*h*4];bitmap.CopyPixels(rgb,4*w,0);
        var b=digitArea;
        int target=(int)((b.Y+b.Height*.72)*h/H);
        int anchor=-1;
        if(seed.HasValue){
            anchor=Limit((int)(seed.Value.X*w/W),0,w-1);
            target=(int)Math.Round(seed.Value.Y*h/H);
        }
        var ridge=AuraRidge.Find(rgb,w,h,target,anchor);
        if(ridge==null){Get<TextBlock>("Hint").Text="Не вижу чёткой границы. Укажи край через Shift + щелчок или обведи его вручную.";return;}
        points.Clear();
        // Interpolate pixel centres onto the saved grid without overwriting even columns.
        for(int i=0;i<=w;i++){
            int a=ridge[Math.Max(0,i-1)],z=ridge[Math.Min(w-1,i)];
            points[i]=(int)Math.Round((a+z)*500.0/h);
        }
        // Preserve the exact user anchor after sampling between pixel centres.
        if(seed.HasValue){
            int x=Limit((int)Math.Round(seed.Value.X*1000/W),0,1000);
            points[x]=Limit((int)Math.Round(seed.Value.Y*1000/H),0,1000);
        }
        Get<CheckBox>("Guide").IsChecked=true; Preview();
        Get<TextBlock>("Hint").Text="Другая граница? В режиме «Контур» зажми Shift и щёлкни по нужному краю для повторного поиска.";
    }
    internal static bool VisibleDigits(AuraDepthOptions options){
        if(options.Ridge.Length<2)return true;
        // Test the actual clipped glyphs, excluding the optional date.
        bool date=options.Date;
        try{
            options.Date=false;
            Rect bounds;
            var block=DrawAt(options,H,out bounds);
            block.Arrange(new Rect(bounds.Size));
            int width=(int)Math.Ceiling(bounds.Width),height=(int)Math.Ceiling(bounds.Height);
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            image.Render(block);
            var pixels=new byte[width*height*4];
            image.CopyPixels(pixels,width*4,0);
            for(int i=3;i<pixels.Length;i+=4)if(pixels[i]>0)return true;
            return false;
        }finally{options.Date=date;}
    }
    void Commit(string path,bool hide){
        try{
            var o=Read();
            o.Hidden=hide;
            if(!hide&&!VisibleDigits(o)){
                MessageBox.Show(dialog,"Контур полностью закрывает время. Подними часы выше или нажми «Стереть контур».","Часы на обоях");
                return;
            }
            if(!String.IsNullOrEmpty(path)){
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                string temp=path+".tmp";
                using(var f=File.Create(temp))Codec.Serialize(f,o);
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }
            if(hide){ClearDepth();active=o;}
            dialog.Close();
            if(!hide)Show(o);
        }catch(Exception e){MessageBox.Show(dialog,e.Message,"VeloraBar");}
    }
    void Hint(string text){Get<TextBlock>("Hint").Text=text;}
    void UseImage(BitmapSource image,string label,string message){
        image.Freeze();
        photo.Source=image;Get<Viewbox>("Sample").Visibility=Visibility.Collapsed;
        Get<Button>("Detect").IsEnabled=true;
        Get<TextBlock>("SourceLabel").Text=label;
        Hint(message);
    }
    bool TryImage(string image,string label){
        if(String.IsNullOrEmpty(image)||!File.Exists(image))return false;
        try{
            var bmp=new BitmapImage();
            using(var stream=File.OpenRead(image)){
                bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;
                bmp.StreamSource=stream;bmp.DecodePixelWidth=1600;bmp.EndInit();
            }
            UseImage(bmp,label,"Подгони положение часов и нажми «Автовыделение». Для живых обоев сверни другие окна и нажми «Снять кадр».");
            return true;
        }catch(Exception){return false;}
    }
    void SystemImage(string[] images){
        foreach(var file in images)
            if(!String.IsNullOrEmpty(file) && !file.StartsWith(@"\\") && TryImage(file,"Фон Windows"))return;
        Hint("Фон Windows недоступен. Сними кадр основного экрана или открой изображение из файла.");
    }
    // Cloak keeps the WPF modal session alive while the compositor hides Aura.
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    static void Cloak(IntPtr handle,bool hide){
        int value=hide?1:0;
        int hr=DwmSetWindowAttribute(handle,13,ref value,4);
        if(hide)Marshal.ThrowExceptionForHR(hr);
    }
    static BitmapSource ScreenFrame(){
        var r=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
        const System.Drawing.Imaging.PixelFormat format=System.Drawing.Imaging.PixelFormat.Format32bppRgb;
        using(var frame=new System.Drawing.Bitmap(r.Width,r.Height,format)){
            using(var g=System.Drawing.Graphics.FromImage(frame))
                g.CopyFromScreen(r.Left,r.Top,0,0,r.Size,System.Drawing.CopyPixelOperation.SourceCopy);
            var data=frame.LockBits(new System.Drawing.Rectangle(0,0,r.Width,r.Height),
                System.Drawing.Imaging.ImageLockMode.ReadOnly,format);
            try{
                return BitmapSource.Create(r.Width,r.Height,96,96,PixelFormats.Bgr32,null,
                    data.Scan0,data.Stride*r.Height,data.Stride);
            }finally{frame.UnlockBits(data);}
        }
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    static IntPtr IconList(){
        foreach(string host in new[]{"Progman","WorkerW"}){
            IntPtr root=IntPtr.Zero;
            while((root=FindWindowEx(IntPtr.Zero,root,host,null))!=IntPtr.Zero){
                IntPtr view=FindWindowEx(root,IntPtr.Zero,"SHELLDLL_DefView",null);
                if(view==IntPtr.Zero)continue;
                IntPtr list=FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
                if(list!=IntPtr.Zero)return list;
            }
        }
        return IntPtr.Zero;
    }
    // Hide only Explorer's desktop list for the final compositor frames.
    // Never toggle the persistent Explorer preference or reveal a hidden list.
    static BitmapSource CleanFrame(){
        IntPtr list=IconList();
        if(list==IntPtr.Zero)throw new InvalidOperationException("Не найден слой значков рабочего стола.");
        bool restore=IsWindowVisible(list);
        try{
            if(restore){
                if(!ShowWindowAsync(list,0))throw new InvalidOperationException("Не удалось скрыть значки.");
                for(int i=0;i<30 && IsWindowVisible(list);i++)System.Threading.Thread.Sleep(10);
                if(IsWindowVisible(list))throw new InvalidOperationException("Проводник не успел скрыть значки.");
                DwmFlush();DwmFlush();
            }
            return ScreenFrame();
        }finally{
            if(restore)ShowWindowAsync(list,8);
        }
    }
    Window panel,plainClock;
    bool capturing;
    async void Capture(){
        if(capturing)return;
        capturing=true;
        var handles=new List<IntPtr>();
        bool closed=false;
        EventHandler cancel=delegate{closed=true;};
        dialog.Closed+=cancel;
        try{
            var layers=new List<Window>{dialog,dialog.Owner,panel,plainClock};
            layers.AddRange(clocks.Values);layers.AddRange(copies.Values);
            foreach(Window w in layers){
                if(w==null || !w.IsVisible)continue;
                IntPtr handle=new WindowInteropHelper(w).Handle;
                Cloak(handle,true);handles.Add(handle);
            }
            await System.Threading.Tasks.Task.Delay(2000);
            if(closed)return;
            UseImage(CleanFrame(),"Кадр рабочего стола","Сохранённый контур оставлен на месте. Для пересчёта нажми «Автовыделение».");
            if(points.Count==0){
                try{Detect();Get<CheckBox>("Guide").IsChecked=false;Preview();}
                catch(Exception){Hint("Кадр готов. Обведи край вручную в режиме «Контур».");}
            }
        }catch(Exception){
            if(!closed)Hint("Не удалось снять кадр. Открой снимок основного экрана через «Из файла…».");
        }finally{
            foreach(var handle in handles)Cloak(handle,false);
            dialog.Closed-=cancel;
            capturing=false;
            if(!closed)dialog.Activate();
        }
    }
    // Ctrl-click can deselect a single-selection ListBox. The clock renderer
    // always needs a valid font, color and editing mode.
    internal static void KeepChoice(ListBox list,Action changed){
        int selected=list.SelectedIndex;
        list.SelectionChanged+=delegate{
            if(list.SelectedIndex<0){
                if(selected>=0 && selected<list.Items.Count)list.SelectedIndex=selected;
                return;
            }
            selected=list.SelectedIndex;
            changed();
        };
    }
    public void Edit(Window owner,string xaml,string path,string[] images,bool engine,Window auraPanel,Window clock){
        panel=auraPanel;plainClock=clock;
        dialog=(Window)XamlReader.Parse(File.ReadAllText(xaml));
        dialog.Owner=owner;
        dialog.MaxHeight=SystemParameters.WorkArea.Height;
        dialog.MaxWidth=SystemParameters.WorkArea.Width;
        stage=Get<Grid>("Stage");stage.Width=W;stage.Height=H;
        layer=Get<Canvas>("Layer");marks=Get<Canvas>("Marks");photo=Get<Image>("Wallpaper");
        Get<Button>("Snap").Click+=delegate{Capture();};
        Get<Button>("LoadImage").Click+=delegate{
            var picker=new Microsoft.Win32.OpenFileDialog{
                Title="Выбери кадр для примерки часов",Filter="Изображения|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff"};
            if(picker.ShowDialog(dialog)==true && !TryImage(picker.FileName,"Из файла"))
                Hint("Не удалось открыть файл. Выбери изображение PNG или JPEG.");
        };
        Get<Button>("UseSystem").Click+=delegate{SystemImage(images);};
        Get<Button>("Detect").IsEnabled=false;
        if(engine){
            Get<TextBlock>("SourceLabel").Text="Wallpaper Engine";
            Hint("Сверни другие окна и нажми «Снять кадр». VeloraBar временно скроет значки рабочего стола. Снимок не сохраняется.");
        }else SystemImage(images);
        AuraDepthOptions o;
        try{o=Load(path);}catch(Exception){o=new AuraDepthOptions();}
        points=Points(o);
        var face=Get<ListBox>("Face");
        var tint=Get<ListBox>("Tint");
        foreach(var font in Fonts){
            var example=new TextBlock{Text="09",FontFamily=new FontFamily(font),
                FontSize=24,FontWeight=FontWeights.SemiBold,ToolTip=font.Split(',')[0]};
            System.Windows.Automation.AutomationProperties.SetName(example,font);
            face.Items.Add(example);
        }
        var names=new[]{"Снег","Ваниль","Лёд","Сирень","Мята","Графит"};
        for(int i=0;i<Colors.Length;i++){
            var chip=new Ellipse{Width=22,Height=22,ToolTip=names[i],
                Fill=(Brush)new BrushConverter().ConvertFromString(Colors[i]),
                Stroke=new SolidColorBrush(Color.FromArgb(70,255,255,255))};
            System.Windows.Automation.AutomationProperties.SetName(chip,names[i]);
            tint.Items.Add(chip);
        }
        face.SelectedIndex=o.Font;tint.SelectedIndex=o.Color;
        Get<Slider>("SizeDial").Value=o.Size;Get<Slider>("Across").Value=o.X;
        Get<Slider>("Down").Value=o.Y;Get<Slider>("Alpha").Value=o.Alpha;
        Get<Slider>("Softness").Value=o.Softness;
        Get<Slider>("Fade").Value=o.Fade;
        Get<CheckBox>("DateLine").IsChecked=o.Date;Get<CheckBox>("Heavy").IsChecked=o.Heavy;
        Get<CheckBox>("ShortTime").IsChecked=o.Short;
        foreach(string name in new[]{"Fade","Softness","SizeDial","Across","Down","Alpha"})Get<Slider>(name).ValueChanged+=delegate{Preview();};
        foreach(string name in new[]{"DateLine","Heavy","ShortTime","Guide"})Get<CheckBox>(name).Click+=delegate{Preview();};
        KeepChoice(face,Preview);KeepChoice(tint,Preview);
        var mode=Get<ListBox>("Mode");
        Action updateMode=delegate{
            bool draw=mode.SelectedIndex==1;
            stage.Cursor=draw?Cursors.Cross:Cursors.SizeAll;
            Get<CheckBox>("Guide").IsChecked=draw;
            Get<TextBlock>("ActionHint").Text=draw
                ?"Shift + щелчок — найти край здесь. Веди мышью для правки. ПКМ удаляет точку."
                :"Перетаскивай часы мышью. Колесо меняет размер. Для рисования выбери «Контур».";
            Preview();
        };
        KeepChoice(mode,updateMode);
        updateMode();
        Point start=new Point();
        Rect origin=Rect.Empty;
        stage.MouseLeftButtonDown+=(s,e)=>{
            last=-1;start=e.GetPosition(stage);origin=digitArea;
            if((Keyboard.Modifiers & ModifierKeys.Shift)!=0 && photo.Source!=null){
                mode.SelectedIndex=1;
                try{Detect(start);}catch(Exception ex){Hint(ex.Message);}
                return;
            }
            stage.CaptureMouse();
            if(mode.SelectedIndex==1)Trace(start,false);
        };
        stage.MouseMove+=(s,e)=>{
            if(!stage.IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed)return;
            Point pos=e.GetPosition(stage);
            if(mode.SelectedIndex==1){Trace(pos,false);return;}
            moving=true;
            try{
                if(W>origin.Width)Get<Slider>("Across").Value=Position(100*(origin.X+pos.X-start.X)/(W-origin.Width));
                if(H>origin.Height)Get<Slider>("Down").Value=Position(100*(origin.Y+pos.Y-start.Y)/(H-origin.Height));
            }finally{moving=false;}
            Preview();
        };
        stage.MouseWheel+=(s,e)=>{
            if(mode.SelectedIndex!=0 || stage.IsMouseCaptured)return;
            Get<Slider>("SizeDial").Value+=Math.Sign(e.Delta)*4;
            e.Handled=true;
        };
        stage.MouseLeftButtonUp+=delegate{stage.ReleaseMouseCapture();last=-1;};
        stage.MouseRightButtonDown+=(s,e)=>{if(mode.SelectedIndex==1)Trace(e.GetPosition(stage),true);};
        Get<Button>("ClearLine").Click+=delegate{points.Clear();Preview();};
        Get<Button>("Detect").Click+=delegate{try{mode.SelectedIndex=1;Detect();}catch(Exception e){Get<TextBlock>("Hint").Text=e.Message;}};
        Get<Button>("ApplyClock").Click+=delegate{Commit(path,false);};
        Get<Button>("HideClock").Click+=delegate{Commit(path,true);};
        var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        int minute=DateTime.Now.Minute;
        tick.Tick+=delegate{if(minute!=DateTime.Now.Minute){minute=DateTime.Now.Minute;Preview();}};
        tick.Start();
        try{dialog.ShowDialog();}finally{tick.Stop();}
    }
}

// A skyline is a single path across the frame. Combine colour changes at
// three scales, discount thin stripes and texture, then link coherent edges.
public static class AuraRidge {
    static double Edge(byte[] p,int i,int step,int spread){
        int near=0,mid=0,far=0;
        for(int c=i;c<i+3;c++){
            near+=Math.Abs(p[c-step]-p[c]);
            mid+=Math.Abs(p[c-2*step]+p[c-3*step]-p[c+step]-p[c+2*step]);
            far+=Math.Abs(p[c-spread*step]+p[c-(spread-1)*step]
                        -p[c+(spread-1)*step]-p[c+(spread-2)*step]);
        }
        double local=near/3.0, broad=Math.Min(mid,far)/6.0;
        return 46*local/(local+24)+34*broad/(broad+28)+12*Math.Min(local,broad)/(Math.Min(local,broad)+20);
    }
    public static int[] Find(byte[] image,int w,int h,int target,int anchor=-1){
        int band=Math.Min(8,Math.Max(3,h/48));
        target=Math.Max(band,Math.Min(h-band,target));
        int stride=4*w;
        var parent=new int[w*h];
        var prev=new double[h];
        var next=new double[h];
        for(int x=0;x<w;x++){
            for(int y=band;y<=h-band;y++){
                int pixel=y*stride+4*x;
                double edge=Edge(image,pixel,stride,band);
                if(x>0 && x+1<w)
                    edge=.6*edge+.2*(Edge(image,pixel-4,stride,band)+Edge(image,pixel+4,stride,band));
                double best=double.NegativeInfinity;
                int index=x*h+y;
                for(int z=Math.Max(band,y-5);z<=Math.Min(h-band,y+5);z++){
                    int d=Math.Abs(z-y);
                    double score=prev[z]-3.2*d-.65*d*d;
                    if(score>best){best=score;parent[index]=z;}
                }
                double distance=Math.Abs(y-target)/(double)h;
                double prior=anchor<0?1.35:.48+1.6*Math.Max(0,1-6.0*Math.Abs(anchor-x)/w);
                next[y]=best+edge-prior*distance*(48+edge*.85);
                if(x==anchor && y!=target)next[y]=double.NegativeInfinity;
            }
            var swap=prev;prev=next;next=swap;
        }
        int end=band;
        for(int i=band+1;i<=h-band;i++)if(prev[i]>prev[end])end=i;
        var path=new int[w];
        int supported=0;
        for(int i=w-1;i>=0;i--){
            path[i]=end;
            if(Edge(image,end*stride+4*i,stride,band)>19)supported++;
            end=parent[i*h+end];
        }
        if(supported<w*.24)return null;
        // Suppress isolated jumps over texture without flattening continuous slopes.
        var clean=(int[])path.Clone();
        for(int i=1;i<w-1;i++){
            if(i==anchor)continue;
            int lo=Math.Min(path[i-1],path[i+1]),hi=Math.Max(path[i-1],path[i+1]);
            if(path[i]<lo-1||path[i]>hi+1)clean[i]=(lo+hi)/2;
        }
        return clean;
    }
}

// Distance to the foreground, in design units. The ridge is a height field,
// so only horizontal and downward neighbours can be closer than this column.
// Two horizontal sweeps per row approximate Euclidean distance on slopes.
public static class AuraFeather {
    public static int[] Mask(double[] ridge,int height,double radius,int pad){
        int w=ridge.Length, stride=w-2*pad;
        var pixels=new int[stride*height];
        var row=new double[w];
        var below=new double[w];
        const double diagonal=1.41421356237;
        for(int y=height-1;y>=0;y--){
            for(int x=0;x<w;x++){
                double d=Math.Max(0,Math.Min(radius,ridge[x]-y-.5));
                if(x>0)d=Math.Min(d,row[x-1]+1);
                if(y<height-1){
                    d=Math.Min(d,below[x]+1);
                    if(x>0)d=Math.Min(d,below[x-1]+diagonal);
                    if(x<w-1)d=Math.Min(d,below[x+1]+diagonal);
                }
                row[x]=d;
            }
            for(int x=w-2;x>=0;x--)row[x]=Math.Min(row[x],row[x+1]+1);
            for(int x=0;x<stride;x++){
                double t=row[x+pad]/radius;
                int a=(int)(255*t*t*(3-2*t)+.5);
                pixels[y*stride+x]=a<<24;
            }
            var swap=row;row=below;below=swap;
        }
        return pixels;
    }
}

public static class AuraClockLayout {
    public static int[] Pixels(int left,int top,int width,int height,double x,double y,double w,double h,double scale){
        int cw=Math.Max(1,Math.Min(width,(int)Math.Ceiling(w*scale)));
        int ch=Math.Max(1,Math.Min(height,(int)Math.Ceiling(h*scale)));
        return new[]{left+Math.Max(0,Math.Min(width-cw,(int)Math.Round(x*scale))),
                     top+Math.Max(0,Math.Min(height-ch,(int)Math.Round(y*scale))),cw,ch};
    }
}
