using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

internal sealed partial class Aura {
 // The settings swatches and both panel layouts use the same material.
 // Keep frozen brushes across clock, focus and icon updates.
 sealed class PanelFinish {
  int style=-1;
  Color surface,accent;
  readonly Dictionary<double,Brush> fills=new Dictionary<double,Brush>();
  internal static Color Saturate(Color input,double strength){
   double gray=.2126*input.R+.7152*input.G+.0722*input.B;
   Func<byte,byte> channel=x=>(byte)Math.Round(Math.Min(255,Math.Max(0,gray+(x-gray)*strength)));
   return Color.FromRgb(channel(input.R),channel(input.G),channel(input.B));
  }
  internal static Color Mix(Color a,Color b,double t){
   return Color.FromRgb((byte)(a.R+(b.R-a.R)*t),(byte)(a.G+(b.G-a.G)*t),(byte)(a.B+(b.B-a.B)*t));
  }
  internal void Select(int skin,Color background,Color highlight){
   if(style==skin&&surface==background&&accent==highlight)return;
   style=skin;surface=background;accent=highlight;fills.Clear();
  }
  Brush Fill(double amount){
   Brush cached;
   if(fills.TryGetValue(amount,out cached))return cached;
   var ramp=new LinearGradientBrush{StartPoint=new Point(.5,0),EndPoint=new Point(.5,1),Opacity=amount};
   var stops=ramp.GradientStops;
   switch(style){
    case 0:
     cached=new SolidColorBrush(surface){Opacity=amount};
     break;
    case 2:
     var tint=Mix(surface,accent,.28);
     stops.Add(new GradientStop(Mix(tint,Colors.White,.44),0));
     stops.Add(new GradientStop(Mix(tint,Colors.White,.12),.11));
     stops.Add(new GradientStop(Mix(surface,accent,.13),.64));
     stops.Add(new GradientStop(tint,1));
     cached=ramp;
     break;
    case 3:
     cached=new SolidColorBrush(Mix(surface,Colors.Black,.36)){Opacity=amount};
     break;
    case 4:
     stops.Add(new GradientStop(Mix(surface,accent,.19),0));
     stops.Add(new GradientStop(Mix(surface,Colors.Black,.34),.75));
     stops.Add(new GradientStop(Mix(surface,accent,.08),1));
     cached=ramp;
     break;
    default:
     stops.Add(new GradientStop(Mix(surface,accent,.1),0));
     stops.Add(new GradientStop(surface,1));
     cached=ramp;
     break;
   }
   cached.Freeze();
   if(fills.Count>=8)fills.Clear();
   return fills[amount]=cached;
  }
  readonly Dictionary<Border,Brush> transitions=new Dictionary<Border,Brush>();
  internal void Apply(Border plate,double amount,bool full,bool fade=false){
   Brush next=Fill(amount),old=plate.Background;
   Brush running;
   bool same=transitions.TryGetValue(plate,out running)&&running==next&&old!=null&&old.HasAnimatedProperties;
   if(!same&&fade&&old!=null&&old!=next){
    transitions[plate]=next;
    var duration=new Duration(TimeSpan.FromMilliseconds(240));
    var animated=next.Clone();
    var alpha=new DoubleAnimation(old.Opacity,next.Opacity,duration){EasingFunction=new QuadraticEase()};
    alpha.Completed+=delegate{if(plate.Background==animated){plate.Background=next;transitions.Remove(plate);}};
    animated.BeginAnimation(Brush.OpacityProperty,alpha);
    var before=old as LinearGradientBrush;var after=animated as LinearGradientBrush;
    if(before!=null&&after!=null&&before.GradientStops.Count==after.GradientStops.Count){
     for(int i=0;i<after.GradientStops.Count;i++)
      after.GradientStops[i].BeginAnimation(GradientStop.ColorProperty,new ColorAnimation(before.GradientStops[i].Color,after.GradientStops[i].Color,duration));
    }else if(old is SolidColorBrush&&animated is SolidColorBrush)
     animated.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(((SolidColorBrush)old).Color,((SolidColorBrush)next).Color,duration));
    plate.Background=animated;
   }else if(!same){transitions.Remove(plate);plate.Background=next;}
   bool edge=style==2||style==4||style==3;
   plate.BorderThickness=!edge?new Thickness(0):full?new Thickness(0,1,0,0):new Thickness(1);
   plate.BorderBrush=!edge?null:style==2?Paint("#FFFFFF",amount*.78):Paint(accent.ToString(),amount*(style==4?.52:.32));
  }
 }
}
