using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

internal sealed partial class Aura {
 // One slot above the panel. Fresh battery alerts go first. Quiet mode
 // postpones an update without consuming its once-per-version notice.
 void DispatchNotices(){
  if(ending||demo||checking||game||toast!=null)return;
  var item=p.On("LowAlerts")?devices.Values.Where(x=>!alerts.Contains(x.Key)&&
    AuraSystemBattery.Low(x.Value,Profile.Threshold(p.studio,x.Key),x.Charging)&&
    (DateTime.UtcNow-x.Updated).TotalMinutes<3).OrderBy(x=>x.Value).FirstOrDefault():null;
  if(item==null&&!PendingUpdate())return;
  try{
   var bar=bars.FirstOrDefault(b=>b.primary&&!b.closed&&b.w.IsLoaded);
   if(bar==null||AuraDesk.QuietMode()||!ShowNotice(bar,item)){
    Defer("Ожидание уведомления",60000,DispatchNotices);
    return;
   }
   if(item!=null)alerts.Add(item.Key);else announced=available.Version;
  }catch(Exception e){Log(e);}
 }
 static Border NoticeIcon(string shape,Brush ink,string color){
  var badge=new Border{Width=42,Height=42,CornerRadius=new CornerRadius(14),Background=Paint(color,.14),
   BorderThickness=new Thickness(1),BorderBrush=Paint(color,.19),VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,0,13,0)};
  var canvas=new Canvas{Width=24,Height=24,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  Child(canvas,new System.Windows.Shapes.Path{Data=Geometry.Parse(shape),Stroke=ink,StrokeThickness=1.8,
   StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round});
  badge.Child=canvas;
  return badge;
 }
 Border NoticeBody(Device item,Version version,Action close,Action review){
  bool update=item==null;
  string tint=update?Accent:item.Value<=5?"#FF8295":"#FFBF72";
  Brush ink=Paint(tint);
  var shell=new Border{CornerRadius=new CornerRadius(20),BorderThickness=new Thickness(1),
   BorderBrush=Paint("#FFFFFF",.16),Background=Paint(Surface)};
  var gradient=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(tint),Colors.Transparent,22){Opacity=.105};
  var layout=new DockPanel{LastChildFill=true};
  shell.Child=new Border{CornerRadius=new CornerRadius(19),Background=gradient,Padding=new Thickness(16,15,12,15),Child=layout};
  var icon=NoticeIcon(update?"M12,3 V15 M7,10 L12,15 17,10 M3,15 V18 Q3,21 6,21 H18 Q21,21 21,18 V15":
    BatteryShape(item.Key=="computer"?"computer":BatteryKind(item.Kind,item.Name)),ink,tint);
  DockPanel.SetDock(icon,Dock.Left);layout.Children.Add(icon);
  var body=Child(layout,new StackPanel());
  var header=Child(body,new DockPanel());
  var dismiss=Mini(header,"\uE711","Закрыть уведомление",close);
  dismiss.Width=26;dismiss.Margin=new Thickness(6,-2,0,0);dismiss.FontSize=10;
  dismiss.Background=Paint("#FFFFFF",.06);dismiss.Focusable=false;
  DockPanel.SetDock(dismiss,Dock.Right);
  Child(header,new TextBlock{Text=update?"Доступно обновление":"Низкий заряд",FontSize=16,FontWeight=FontWeights.SemiBold,
   Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
  var subtitle=Child(body,new TextBlock{Text=update?"VeloraBar  "+UpdatePackage.CurrentVersion+"  →  "+version:item.Name,
   Foreground=Paint("#F1F1FF",.78),FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,2,6,0)});
  if(update){
   var open=ActionButton(body,"К обновлению   ›",review);
   open.Margin=new Thickness(0,13,0,0);open.MinHeight=30;open.FontSize=13;open.FontWeight=FontWeights.SemiBold;
   open.Padding=new Thickness(12,5,12,5);open.HorizontalAlignment=HorizontalAlignment.Left;
   open.Background=Paint(tint,.20);open.Foreground=Brushes.White;open.Focusable=false;
  }else{
   subtitle.ToolTip=item.Name;
   var line=Child(body,new DockPanel{Margin=new Thickness(0,8,5,0)});
   var level=Child(line,new TextBlock{Text=item.Value+"%",Foreground=ink,FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(12,0,0,0)});
   DockPanel.SetDock(level,Dock.Right);
   var track=Child(line,new Border{Background=Paint("#FFFFFF",.12),Height=6,CornerRadius=new CornerRadius(3),VerticalAlignment=VerticalAlignment.Center});
   var fill=new Border{Background=ink,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(3)};
   track.Child=fill;track.SizeChanged+=delegate{fill.Width=Math.Max(0,track.ActualWidth*item.Value/100d);};
  }
  return shell;
 }
 bool ShowNotice(Bar bar,Device item){
  var d=bar.d;
  var source=PresentationSource.FromVisual(bar.w);
  if(source==null||source.CompositionTarget==null)return false;
  double dpi=source.CompositionTarget.TransformToDevice.M11;
  double width=Math.Min(362,(d.WorkRight-d.WorkLeft)/dpi-28);
  if(width<272)return false;
  var w=Frame(item==null?"Обновление VeloraBar":"Низкий заряд",width,false);
  w.ShowActivated=false;w.AllowsTransparency=true;w.Background=Brushes.Transparent;
  w.SourceInitialized+=delegate{AuraDesk.PanelStyle(new WindowInteropHelper(w).Handle);};
  var body=NoticeBody(item,item==null?available.Version:null,w.Close,()=>{w.Close();Settings(7);});
  body.Opacity=0;w.Content=body;
  body.Measure(new Size(width,double.PositiveInfinity));
  double height=Math.Ceiling(body.DesiredSize.Height);
  int bottom=Math.Min(d.Bottom,d.WorkBottom);
  if(!bar.hidden)bottom=Math.Min(bottom,(int)bar.w.PointToScreen(new Point(0,20)).Y);
  if(bottom-d.WorkTop<(height+18)*dpi){w.Close();return false;}
  int right=Math.Min(d.Right,d.WorkRight);
  w.Left=right/dpi-width-14;w.Top=bottom/dpi-height-12;
  bool animate=Effects&&SystemParameters.ClientAreaAnimation;
  var timeout=new DispatcherTimer(DispatcherPriority.Background,ui){Interval=TimeSpan.FromSeconds(item==null?12:8)};
  timeout.Tick+=delegate{
   timeout.Stop();
   if(toast!=w||w.IsMouseOver)return;
   if(!animate){w.Close();return;}
   var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(145));
   fade.Completed+=delegate{if(toast==w&&!w.IsMouseOver)w.Close();};
   body.BeginAnimation(UIElement.OpacityProperty,fade);
  };
  w.MouseEnter+=delegate{timeout.Stop();body.BeginAnimation(UIElement.OpacityProperty,null);body.Opacity=1;};
  w.MouseLeave+=delegate{if(toast==w)timeout.Start();};
  w.ContentRendered+=delegate{
   if(toast!=w)return;
   int ww=(int)Math.Ceiling(w.ActualWidth*dpi),hh=(int)Math.Ceiling(w.ActualHeight*dpi);
   AuraDesk.Place(new WindowInteropHelper(w).Handle,right-(int)(14*dpi)-ww,bottom-(int)(12*dpi)-hh,ww,hh);
   if(animate)RevealStart(body,7,190);else body.Opacity=1;
   if(!w.IsMouseOver)timeout.Start();
  };
  w.Closed+=delegate{
   timeout.Stop();
   if(toast!=w)return;
   toast=null;toastKey=null;
   Defer("Следующее уведомление",320,DispatchNotices,true);
  };
  toast=w;toastKey=item==null?null:item.Key;
  try{w.Show();return true;}
  catch{timeout.Stop();toast=null;toastKey=null;throw;}
 }
}
