using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class Aura {
 void CheckNotices(){
  var probe=new Aura{p=new Profile("{}")};
  var current=new Version(UpdatePackage.CurrentVersion);
  var next=new Version(current.Major,current.Minor,current.Build+1);
  var release=new UpdatePackage{Version=next};
  probe.ScheduleUpdates();
  if(probe.jobs[UpdateJob].Interval!=TimeSpan.FromSeconds(15))throw new InvalidDataException("First update check");
  probe.jobs[UpdateJob].Stop();probe.jobs.Remove(UpdateJob);
  var pendingLookup=new System.Threading.Tasks.TaskCompletionSource<UpdatePackage>();
  probe.lookup=pendingLookup.Task;
  probe.PollUpdates();
  if(probe.LatestRelease()!=pendingLookup.Task||probe.jobs[UpdateJob].Interval!=TimeSpan.FromMinutes(10))
   throw new InvalidDataException("Duplicate lookup or wrong interval");
  probe.p.options["AutoUpdates"]=false;probe.ScheduleUpdates();
  if(probe.jobs.ContainsKey(UpdateJob))throw new InvalidDataException("Update timer still scheduled");
  pendingLookup.SetResult(release);
  if(probe.available!=null)throw new InvalidDataException("Disabled check changed update state");
  probe.p.ResetAppearance();
  if(probe.p.On("AutoUpdates"))throw new InvalidDataException("Appearance changed update policy");
  probe.p.options["AutoUpdates"]=true;
  var button=new Button();var label=new TextBlock();
  var window=probe.Frame("Test",320);
  probe.BindUpdate(window,button,label,()=>{throw new InvalidDataException("Background install");});
  probe.SetAvailable(release,false);
  if(!probe.PendingUpdate()||!Equals(button.Content,"Обновиться")||!label.Text.Contains(next.ToString()))
   throw new InvalidDataException("Background update state");
  probe.announced=next;probe.SetAvailable(release,false);
  if(probe.PendingUpdate())throw new InvalidDataException("Duplicate notification");
  probe.SetAvailable(null,false);
  if(probe.PendingUpdate()||!Equals(button.Content,"Проверить"))throw new InvalidDataException("Withdrawn update");
  window.Close();

  var examples=Frame("Проверка уведомлений",402,false);
  var canvas=new StackPanel{Width=402,Background=Paint("#0D101B"),Margin=new Thickness(0)};
  examples.Content=canvas;
  int closed=0,reviewed=0;
  Action close=()=>closed++,review=()=>reviewed++;
  foreach(var device in new Device[]{null,new Device{Key="test",Name="VXE R1",Value=5},new Device{Key="game",Name="GameSir · 2,4 ГГц",Value=14,Kind="pad"}}){
   var panel=NoticeBody(device,next,close,review);
   panel.Margin=new Thickness(20,0,20,14);
   canvas.Children.Add(panel);
  }
  ((Border)canvas.Children[0]).Margin=new Thickness(20,16,20,14);
  canvas.Measure(new Size(402,double.PositiveInfinity));
  canvas.Arrange(new Rect(new Point(),canvas.DesiredSize));canvas.UpdateLayout();
  var buttons=Inspect<Button>(canvas).ToArray();
  if(buttons.Length!=4||buttons.Any(x=>x.ActualHeight<24)||!Inspect<TextBlock>(canvas).Any(x=>x.Text=="5%"))
   throw new InvalidDataException("Notification controls");
  foreach(var b in buttons)b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(closed!=3||reviewed!=1)throw new InvalidDataException("Notification actions");
  if(Environment.GetEnvironmentVariable("VELORA_PREVIEW")=="1"){
   var pixels=new RenderTargetBitmap(804,(int)Math.Ceiling(canvas.ActualHeight*2),192,192,PixelFormats.Pbgra32);
   pixels.Render(canvas);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(pixels));
   using(var output=File.Create(Path.Combine(Dir,"notifications.png")))png.Save(output);
  }
  var small=NoticeBody(new Device{Key="test",Name=new string('Я',120),Value=12},null,close,review);
  examples.Content=small;small.Measure(new Size(272,double.PositiveInfinity));
  small.Arrange(new Rect(new Point(),small.DesiredSize));small.UpdateLayout();
  if(small.DesiredSize.Height>125||!Inspect<TextBlock>(small).Any(x=>x.Text=="12%"&&x.ActualWidth>20))
   throw new InvalidDataException("Notification overflow");
  examples.Close();
  Console.WriteLine("PASS: update schedule, shared lookup, opt-out, deduplication and notification layout and buttons");
 }
}
