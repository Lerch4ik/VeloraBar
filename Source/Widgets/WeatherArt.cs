using System;
using System.Windows;
using System.Windows.Media;
using Sky=WeatherData.Sky;

internal static class WeatherArt {
 static Color ColorOf(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
 static Brush Ink(string hex){return new SolidColorBrush(ColorOf(hex));}
 static Brush Blend(string from,string to,double angle=90){return new LinearGradientBrush(ColorOf(from),ColorOf(to),angle);}
 static void Shape(DrawingContext dc,string path,Brush fill){
  dc.DrawGeometry(fill,null,Geometry.Parse(path));
 }
 static void Stroke(DrawingContext dc,string path,string color,double width){
  var pen=new Pen(Ink(color),width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
  dc.DrawGeometry(null,pen,Geometry.Parse(path));
 }
 // The same 100-unit artwork is used for the large illustration and forecast rows.
 static void Symbol(DrawingContext dc,Sky sky,bool night){
  bool clear=sky==Sky.Clear;
  if(clear||sky==Sky.Partly){
   if(!clear)dc.PushTransform(new MatrixTransform(.71,0,0,.71,27,-1));
   if(night){
    Shape(dc,"M60,14 A36,36 0 1 0 86,66 A38,38 0 0 1 60,14",Blend("#FFFADD","#FFDA8B"));
    Shape(dc,"M75,16 L78,26 88,29 78,32 75,42 72,32 62,29 72,26Z",Ink("#FFF6CA"));
   }else{
    dc.DrawEllipse(Blend("#FFF3A1","#FFAD38"),null,new Point(50,50),29,29);
    for(int i=0;i<8;i++){
     dc.PushTransform(new RotateTransform(i*45,50,50));
     Stroke(dc,"M50,5 L50,12","#FFE6A5",5);
     dc.Pop();
    }
   }
   if(!clear)dc.Pop();
  }
  if(clear||sky==Sky.Unknown)return;
  bool wet=sky!=Sky.Cloud&&sky!=Sky.Partly;
  dc.PushTransform(new TranslateTransform(0,wet?-10:6));
  Shape(dc,"M22,69 A17,17 0 0 1 20,35 C24,8 63,6 70,32 C98,28 103,69 78,69 Z",Blend("#FFFFFF",night?"#A8B6E9":"#B4D8FF"));
  Shape(dc,"M38,69 C25,69 24,48 40,47 C46,27 70,30 73,45 C94,41 96,69 79,69 Z",Blend("#F9FCFF","#C4DAFB"));
  dc.Pop();
  if(sky==Sky.Storm)Shape(dc,"M48,48 L30,75 47,75 42,96 72,61 55,61 65,48 Z",Ink("#FFDC63"));
  if(sky==Sky.Fog)Stroke(dc,"M16,71 H73 M33,85 H87","#DEE9FF",6);
  if(sky==Sky.Drizzle||sky==Sky.Rain||sky==Sky.Sleet)
   Stroke(dc,sky==Sky.Drizzle?"M28,70 l-3,6 M52,76 l-3,6 M76,70 l-3,6":"M30,69 l-7,14 M54,75 l-7,14 M78,69 l-7,14","#7CE5FF",6);
  if(sky==Sky.Snow||sky==Sky.Sleet){
   foreach(int x in new[]{24,50,76}){
    dc.PushTransform(new TranslateTransform(x,x==50?84:76));
    Stroke(dc,"M0,-8 V8 M-7,-4 L7,4 M7,-4 L-7,4","#F0FBFF",3.5);
    dc.Pop();
   }
  }
 }
 static void Scene(DrawingContext dc,Sky sky,bool night){
  bool storm=sky==Sky.Rain||sky==Sky.Storm||sky==Sky.Sleet||sky==Sky.Drizzle;
  var area=new Rect(0,0,346,134);
  dc.DrawRectangle(night?Blend("#191D48","#605DA6",28):storm?Blend("#213451","#5E859D",25):
   sky==Sky.Snow?Blend("#2F4D72","#87B6D7",24):Blend("#243D8E","#75BFFA",22),null,area);
  if(night){
   var stars=Ink("#CFFFFFFF");
   for(int n=0;n<27;n++)dc.DrawEllipse(stars,null,new Point(144+(n*31)%194,7+(n*47)%87),n%3==0?1.2:.65,n%3==0?1.2:.65);
  }
  if(sky==Sky.Clear||sky==Sky.Partly){
   var glow=new RadialGradientBrush(ColorOf("#50FFF2BD"),ColorOf("#00FFF2BD"));
   dc.DrawEllipse(glow,null,new Point(275,56),85,85);
  }
  Shape(dc,"M0,117 L54,103 111,114 148,95 163,97 211,70 227,82 241,78 281,95 330,65 346,68 V134 H0Z",Ink("#38E3F3FF"));
  Shape(dc,"M174,95 L211,70 227,82 241,78 252,84 234,82 225,87 211,78 206,83 200,82Z",Ink("#65E5F8FF"));
  Shape(dc,"M0,110 Q75,107 137,120 L174,111 195,113 256,89 287,94 321,83 346,75 V134 H0Z",Ink("#673D528A"));
  Shape(dc,"M0,116 C80,105 111,138 198,119 Q236,112 275,109 L317,94 346,90 V134 H0Z",Ink("#881D325C"));
  Shape(dc,"M0,134 Q78,117 155,130 C240,144 272,112 346,106 V134Z",Ink("#A5152648"));
  dc.DrawRectangle(Blend("#59101A40","#001D3168",0),null,area);
  dc.PushTransform(new MatrixTransform(.94,0,0,.94,223,6));Symbol(dc,sky,night);dc.Pop();
 }
 // One frozen drawing per condition, time of day and size class.
 [ThreadStatic] static DrawingImage[,,] images;
 internal static ImageSource Draw(Sky sky,bool night,bool scene=false){
  if(images==null)images=new DrawingImage[Enum.GetValues(typeof(Sky)).Length,2,2];
  var cached=images[(int)sky,night?1:0,scene?1:0];
  if(cached!=null)return cached;
  var group=new DrawingGroup();
  var area=scene?new Rect(0,0,346,134):new Rect(0,0,100,100);
  group.ClipGeometry=new RectangleGeometry(area);
  using(var dc=group.Open()){
   dc.DrawRectangle(Brushes.Transparent,null,area);
   if(scene)Scene(dc,sky,night);else Symbol(dc,sky,night);
  }
  var image=new DrawingImage(group);image.Freeze();images[(int)sky,night?1:0,scene?1:0]=image;return image;
 }
}
