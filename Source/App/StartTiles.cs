using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

internal sealed partial class Aura {
 static int StartColumns(double width,int preference){
  // Leave room for the margins and vertical scrollbar before fitting the cells.
  return Math.Min(Math.Max(4,Math.Min(8,preference)),Math.Max(3,(int)((width-46)/72)));
 }
 void FolderTile(Button tile,string name,List<Entry> members,Color tint){
  tile.Height=86;tile.Margin=new Thickness(3);tile.Padding=new Thickness(3);
  tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  tile.Background=Paint(Accent,.055);tile.ToolTip=name+"  ·  "+members.Count;
  var face=new StackPanel{Height=78};tile.Content=face;
  var folder=Child(face,new Grid{Width=50,Height=44,Margin=new Thickness(0,0,0,2)});
  Child(folder,new System.Windows.Shapes.Path{
   Data=Geometry.Parse("M1,14 L1,7 Q1,1 7,1 L17,1 Q19,1 21,3 L24,6 L43,6 Q49,6 49,13 L49,20 L1,20 Z"),
   Fill=Paint(Accent,.74)});
  var front=Child(folder,new Border{Margin=new Thickness(0,7,0,0),CornerRadius=new CornerRadius(8),
   Background=Paint(Surface),
   BorderBrush=Paint(Accent,.55),BorderThickness=new Thickness(1)});
  var glass=new Border{CornerRadius=new CornerRadius(7),
   Background=new LinearGradientBrush(Color.FromArgb(98,tint.R,tint.G,tint.B),Color.FromArgb(44,tint.R,tint.G,tint.B),80)};
  front.Child=glass;
  if(members.Count==0){
   glass.Child=new TextBlock{Text="\uE710",FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=14,
    Foreground=Paint(Accent),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  }else{
   var mini=new UniformGrid{Rows=2,Columns=2,Margin=new Thickness(5,1,5,1)};glass.Child=mini;
   foreach(var member in members.Take(4))LaunchImage(Child(mini,new Grid{Width=14,Height=14}),member);
  }
  Child(face,new TextBlock{Text=name,FontSize=12,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
 }
 static void DocumentIcon(Grid box,string path){
  string type=Path.GetExtension(path).Substring(1).ToUpperInvariant();
  string color;
  switch(type){
   case "PDF":color="#CD4052";break;
   case "XLS":case "XLSX":case "ODS":case "CSV":case "TSV":color="#12795F";break;
   case "PPT":case "PPTX":case "ODP":color="#BB5129";break;
   case "DOC":case "DOCX":case "ODT":case "TXT":case "MD":case "RTF":color="#3367C8";break;
   default:color="#7053BC";break;
  }
  var image=new Grid{Width=36,Height=36};
  Child(box,new Viewbox{Child=image});
  Child(image,new System.Windows.Shapes.Path{
   Data=Geometry.Parse("M6,5 Q6,1 10,1 L22,1 L31,10 L31,31 Q31,35 27,35 L10,35 Q6,35 6,31 Z"),Fill=Paint("#F1F4FF")});
  Child(image,new System.Windows.Shapes.Path{Data=Geometry.Parse("M22,1 L31,10 L25,10 Q22,10 22,7 Z"),Fill=Paint(color,.5)});
  var tag=Child(image,new Border{Background=Paint(color),CornerRadius=new CornerRadius(3),Margin=new Thickness(1,14,2,6)});
  if(box.Width>=20)tag.Child=new TextBlock{Text=type,FontSize=type.Length>3?9:10,FontWeight=FontWeights.Bold,Foreground=Brushes.White,
    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
 }
 // FileDrop only. Advertising Move could make Explorer delete the originals.
 static DragDropEffects PinEffect(DragDropEffects allowed,string[] paths){
  if(paths==null||paths.Length==0||paths.Length>32||!paths.Any(StartDocument))return DragDropEffects.None;
  return (allowed&DragDropEffects.Link)!=0?DragDropEffects.Link:allowed&DragDropEffects.Copy;
 }
 static void EnableDocumentDrop(Window window,Func<bool> ready,Func<List<KeyValuePair<Button,Entry>>> tiles,
                                Func<string> folder,Action<string[],string> pin){
  window.AllowDrop=true;
  DragEventHandler handle=(sender,e)=>{
   if(!e.Data.GetDataPresent(DataFormats.FileDrop,false))return;
   e.Handled=true;e.Effects=DragDropEffects.None;
   if(!ready())return;
   var paths=e.Data.GetData(DataFormats.FileDrop,false) as string[];
   e.Effects=PinEffect(e.AllowedEffects,paths);
   if(e.Effects==DragDropEffects.None||e.RoutedEvent!=UIElement.PreviewDropEvent)return;
   string group=folder();
   if(group==""){
    var target=tiles().FirstOrDefault(pair=>pair.Value.path==null&&pair.Key.InputHitTest(e.GetPosition(pair.Key))!=null);
    if(target.Key!=null)group=target.Value.title;
   }
   pin(paths,group);
  };
  window.PreviewDragEnter+=handle;window.PreviewDragOver+=handle;window.PreviewDrop+=handle;
 }
 static Dictionary<string,Point> StartPositions(ScrollViewer scroll,List<KeyValuePair<Button,Entry>> tiles){
  var bounds=new Rect(scroll.RenderSize);
  var positions=new Dictionary<string,Point>(StringComparer.Ordinal);
  foreach(var pair in tiles){
   Point at=pair.Key.TranslatePoint(new Point(),scroll);
   if(bounds.IntersectsWith(new Rect(at,pair.Key.RenderSize)))positions[LaunchKey(pair.Value)]=at;
  }
  return positions;
 }
 static void AnimateStartOrder(Dictionary<string,Point> before,ScrollViewer scroll,List<KeyValuePair<Button,Entry>> tiles){
  var after=StartPositions(scroll,tiles);
  var easing=new CubicEase{EasingMode=EasingMode.EaseOut};
  foreach(var pair in tiles){
   string key=LaunchKey(pair.Value);
   Point start,end;
   if(!before.TryGetValue(key,out start)||!after.TryGetValue(key,out end))continue;
   var delta=start-end;
   if(delta.LengthSquared<1)continue;
   // Animate the face only. Mouse capture and the next drop use the final bounds.
   var face=pair.Key.Content as Panel;
   if(face==null)continue;
   if(delta.Length>120)delta*=120/delta.Length;
   var shift=new TranslateTransform();face.RenderTransform=shift;
   Func<double,DoubleAnimation> slide=d=>new DoubleAnimation(d,0,TimeSpan.FromMilliseconds(165)){
    EasingFunction=easing,FillBehavior=FillBehavior.Stop};
   shift.BeginAnimation(TranslateTransform.XProperty,slide(delta.X));
   shift.BeginAnimation(TranslateTransform.YProperty,slide(delta.Y));
  }
 }
}
