using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.RegularExpressions;

internal sealed partial class Aura {
 int hoverToken;
 bool switchingPreview;
 WindowPreview peek;
 void Preview(Button b,Item item,List<IntPtr> windows,int index=0,IntPtr observedMenu=default(IntPtr)){
  if(ending||!b.IsVisible||windows.Count==0)return;
  var owner=Window.GetWindow(b);
  if(owner==null||!owner.IsVisible)return;
  var valid=windows.Where(h=>titles.ContainsKey(h.ToInt64())&&AuraNative.ProcessId(h)!=0).ToList();
  if(valid.Count==0)return;
  var hnd=valid[Math.Min(index,valid.Count-1)];
  var pid=AuraNative.ProcessId(hnd);
  if(pid==0)return;
  try{
   var previous=peek;
   switchingPreview=true;CloseCard();
   peek=new WindowPreview(this,b,owner,item,hnd,pid);
   try{peek.Open(valid,false,observedMenu,previous);}
   catch(Exception){
    // A shell HWND can disappear between measurement and CreateWindowEx.
    if(peek==null||peek.MenuOwner==IntPtr.Zero||!b.IsLoaded||!b.IsVisible||ending)throw;
    CloseCard();
    if(AuraNative.ProcessId(hnd)!=pid)return;
    SwitchNote("Пуск · не удалось создать связанное окно");
    peek=new WindowPreview(this,b,owner,item,hnd,pid);
    peek.Open(valid,true,IntPtr.Zero,previous);
   }
  }catch(Exception e){Log(e);CloseCard();peek=null;preview=false;anchor=null;}
  finally{switchingPreview=false;}
 }
 static Button Mini(Panel parent,string glyph,string tip,Action run){
  var b=ActionButton(parent,glyph,run);
  b.Padding=new Thickness(0);b.Margin=new Thickness(1,0,1,0);
  b.FontFamily=new FontFamily("Segoe MDL2 Assets");b.FontSize=13;
  b.MinHeight=26;b.Height=26;b.HorizontalContentAlignment=HorizontalAlignment.Center;
  b.ToolTip=tip;System.Windows.Automation.AutomationProperties.SetName(b,tip);
  return b;
 }
 sealed class WindowPreview {
  readonly Aura a;
  readonly Button tile;
  readonly Item item;
  readonly uint pid;
  internal readonly Window Owner;
  internal readonly IntPtr Handle;
  internal string ItemId{get{return item.id;}}
  Window host;
  IntPtr thumb,hwnd;
  Image logo,large;
  TextBlock letter,caption;
  Border box;
  StackPanel fallback;
  readonly List<WindowPreview> cells=new List<WindowPreview>();
  WindowPreview root;
  ScrollViewer viewport;
  Window look;
  IntPtr lookThumb;
  int lookTicket;
  bool Active{get{return !disposed&&a.peek==root;}}
  Button mute;
  List<IntPtr> group;
  bool placing,disposed,panelOnly,retried;
  internal IntPtr MenuOwner{get;private set;}
  int lastLayer=-2;
  internal bool Offset{get;private set;}
  int offsetX,offsetY,attempts;
  double zoom=1;
  Border layout;
  int anchorX,anchorY,anchorWidth,anchorHeight;
  IntPtr PanelHandle{get{return new WindowInteropHelper(Owner).Handle;}}
  int audio=-1;
  internal WindowPreview(Aura app,Button source,Window owner,Item it,IntPtr h,uint process){
   root=this;a=app;tile=source;item=it;Owner=owner;Handle=h;pid=process;
  }
  internal bool Valid(){
   return !disposed&&a.titles.ContainsKey(Handle.ToInt64())&&AuraNative.ProcessId(Handle)==pid;
  }
  internal void Icon(BitmapSource image){
   if(image==null||disposed)return;
   foreach(var cell in cells)if(cell!=this)cell.Icon(image);
   logo.Source=large.Source=image;letter.Visibility=Visibility.Collapsed;
  }
  internal void Sync(List<IntPtr> windows){
   if(group.Count!=windows.Count||cells.Any(c=>!windows.Contains(c.Handle)||!c.Valid())){
    if(windows.Count==0)a.CloseCard();
    else a.Preview(tile,(Item)tile.Tag,windows);
    return;
   }
   foreach(var cell in cells){
    string title;
    if(a.titles.TryGetValue(cell.Handle.ToInt64(),out title)){cell.caption.Text=title;cell.caption.ToolTip=title;}
   }
   Reposition();
  }
  internal bool CheckLayout(){
   if(disposed||logo.Source==null||host.ActualWidth>248||box.ActualWidth<192||box.ActualHeight<86||
      (thumb==IntPtr.Zero&&fallback.Visibility!=Visibility.Visible))throw new InvalidOperationException("Разметка миниатюры");
   return thumb!=IntPtr.Zero;
  }
  void Release(){
   if(thumb!=IntPtr.Zero){AuraDesk.DwmUnregisterThumbnail(thumb);thumb=IntPtr.Zero;}
  }
  void Closed(object sender,EventArgs e){
   disposed=true;
   tile.Unloaded-=TileGone;Owner.LocationChanged-=OwnerMoved;
   foreach(var cell in cells){cell.disposed=true;cell.StopLook();cell.Release();}
   if(a.peek!=this)return;
   a.card=null;a.peek=null;a.anchor=null;a.preview=false;
   if(!a.switchingPreview&&!a.checking&&!a.ending)a.Defer("После миниатюры",60,a.UpdateActive,true);
   if(!a.switchingPreview)foreach(var bar in a.bars)if(!bar.closed)bar.Wings();
  }
  void TileGone(object s,RoutedEventArgs e){if(a.peek==this)a.CloseCard();}
  void OwnerMoved(object s,EventArgs e){Reposition();}
  void Activate(){
   if(!Active)return;
   bool ok=Valid();a.CloseCard();
   if(ok&&AuraNative.ProcessId(Handle)==pid)a.Focus(Handle,false,a.bars.FirstOrDefault(b=>b.w==Owner),IntPtr.Zero);
  }
  // The audio API addresses one application, even when the preview grid
  // has several windows. Query once and keep every cell in the same state.
  internal void RenderSound(int result){
   foreach(var cell in cells){
    cell.audio=result;
    var button=cell.mute;
    button.Visibility=V(result>=0);button.IsEnabled=result>=0;
    button.Content=result==1?"\uE74F":"\uE767";
    button.Foreground=result==1?Brushes.LightCoral:Brushes.White;
    button.ToolTip=result==1?"Включить звук приложения":"Отключить звук приложения";
    System.Windows.Automation.AutomationProperties.SetName(button,(string)button.ToolTip);
   }
  }
  async void Sound(int desired){
   if(!Valid()||!Active)return;
   foreach(var cell in root.cells)cell.mute.IsEnabled=false;
   try{
    int result=await Task.Run(()=>AuraNative.ProcessId(Handle)==pid?AuraAudio.AppSound(item.path,desired):-1);
    if(Active)root.RenderSound(result);
   }catch(Exception e){Log(e);if(Active)root.RenderSound(-1);}
  }
  StackPanel BuildCell(){
   string title=a.titles[Handle.ToInt64()];
   var body=new StackPanel{Margin=new Thickness(9,6,9,9)};
   body.Background=Brushes.Transparent;
   var header=Child(body,new DockPanel{Height=28,Margin=new Thickness(2,0,0,5)});
   var icon=Child(header,new Grid{Width=18,Height=18,Margin=new Thickness(0,0,8,0)});
   letter=Child(icon,new TextBlock{Text="\uECAA",FontFamily=new FontFamily("Segoe MDL2 Assets"),Foreground=Paint(a.Accent),FontSize=17});
   logo=Child(icon,new Image{Stretch=Stretch.Uniform});RenderOptions.SetBitmapScalingMode(logo,BitmapScalingMode.HighQuality);
   var close=Mini(header,"\uE8BB","Закрыть окно приложения",()=>{a.CloseCard();AuraDesk.CloseWindow(Handle,pid);});
   close.Width=27;close.Background=Brushes.Transparent;DockPanel.SetDock(close,Dock.Right);
   close.MouseEnter+=delegate{close.Background=Paint("#D83D52");};close.MouseLeave+=delegate{close.Background=Brushes.Transparent;};
   mute=Mini(header,"\uE767","Звук приложения",()=>Sound(audio==1?0:1));
   mute.Width=28;mute.Visibility=Visibility.Collapsed;DockPanel.SetDock(mute,Dock.Right);
   caption=Child(header,new TextBlock{FontSize=12,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,
    TextWrapping=TextWrapping.NoWrap,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,5,0)});
   box=Child(body,new Border{Height=124,Cursor=Cursors.Hand,CornerRadius=new CornerRadius(8),
    BorderThickness=new Thickness(1),BorderBrush=Paint("#26FFFFFF"),Background=Paint("#080B12",.72)});
   box.MouseEnter+=delegate{box.BorderBrush=Paint(a.Accent,.85);};
   box.MouseLeave+=delegate{box.BorderBrush=Paint("#26FFFFFF");};
   box.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;Activate();};
   box.Child=fallback=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
   large=Child(fallback,new Image{Width=36,Height=36,Stretch=Stretch.Uniform});
   Child(fallback,new TextBlock{Text="Открыть окно",Opacity=.76,FontSize=12,Margin=new Thickness(0,8,0,0)});
   BitmapSource bmp;if(a.icons.TryGetValue(ItemId,out bmp))Icon(bmp);
   else if(tile.Content is Image)Icon(((Image)tile.Content).Source as BitmapSource);
   var tools=Child(body,new StackPanel());
   var style=new Style(typeof(Button),(Style)host.FindResource(typeof(Button)));
   style.Setters.Add(new Setter(Control.MinHeightProperty,27d));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(1)));
   style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(2,6,2,0)));
   style.Setters.Add(new Setter(Control.FontSizeProperty,12d));
   style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Center));
   tools.Resources[typeof(Button)]=style;
   if(Regex.IsMatch(item.path??"",@"\\Discord(?:Canary|PTB|Development)?\.exe$",RegexOptions.IgnoreCase))Discord(tools);
   else a.QuickControls(tools,item,Handle,pid);
   caption.Text=title;caption.ToolTip=title;
   body.MouseEnter+=delegate{QueueLook(false);};
   body.MouseLeave+=delegate{StopLook();};
   return body;
  }
  internal void Open(List<IntPtr> windows,bool forcePanel,IntPtr observedMenu,WindowPreview previous){
   a.preview=true;a.anchor=tile;
   string title=a.titles[Handle.ToInt64()];
   host=a.card=a.Frame(title,244);
   host.ShowActivated=false;host.Focusable=false;panelOnly=forcePanel;
   host.Closed+=Closed;
   host.MouseLeave+=delegate{foreach(var cell in cells)cell.StopLook();a.HidePreview(tile);};
   tile.Unloaded+=TileGone;Owner.LocationChanged+=OwnerMoved;
   group=windows.ToList();
   var transform=PresentationSource.FromVisual(tile).CompositionTarget;
   var screen=System.Windows.Forms.Screen.FromHandle(PanelHandle).Bounds;
   double available=(screen.Width-24)/transform.TransformToDevice.M11;
   int columns=Math.Max(1,Math.Min(group.Count,(int)(available/208)));
   double width=Math.Min(244,Math.Floor(available/columns));
   host.Width=columns*width;
   var grid=new UniformGrid{Columns=columns};
   foreach(var h in group){
    var cell=h==Handle?this:new WindowPreview(a,tile,Owner,item,h,AuraNative.ProcessId(h));
    cell.root=this;cell.host=host;cells.Add(cell);
    grid.Children.Add(cell.BuildCell());
   }
   viewport=new ScrollViewer{Content=grid,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=Math.Max(170,screen.Height/transform.TransformToDevice.M22-120)};
   viewport.ScrollChanged+=delegate{Reposition();};
   viewport.PreviewMouseWheel+=(s,e)=>{
    if(viewport.ScrollableHeight<=0)return;
    viewport.ScrollToVerticalOffset(viewport.VerticalOffset+(e.Delta>0?-1:1)*grid.ActualHeight/Math.Ceiling((double)group.Count/columns));
    e.Handled=true;
   };
   layout=new Border{Child=viewport,Width=host.Width};
   host.Content=layout;
   // Compute the first frame from the owner's actual monitor and scale.
   layout.Measure(new Size(host.Width,Double.PositiveInfinity));
   ArrangeAnchor(host.Width,layout.DesiredSize.Height,transform.TransformToDevice);
   // Keep the Aura bar as the layout anchor. Only the native owner of
   // our new popup changes, and only on an actual overlap with Start.
   MenuOwner=FindStart();
   // An existing DWM thumbnail may have changed size since the first
   // layout pass. Preserve a verified overlap during that one recreation.
   if(!a.checking&&MenuOwner==IntPtr.Zero&&AuraNative.CanOwnPreview(observedMenu)&&AuraShell.SameScreen(PanelHandle,observedMenu))
    MenuOwner=observedMenu;
   if(a.checking&&a.testPreviewOwner&&!forcePanel)MenuOwner=new WindowInteropHelper(a.settings).Handle;
   if(a.launcher!=null&&a.launchBar!=null&&a.launchBar.w==Owner&&a.launcher.IsVisible)host.Owner=a.launcher;
   else if(MenuOwner==IntPtr.Zero||panelOnly)host.Owner=Owner;
   else new WindowInteropHelper(host).Owner=MenuOwner;
   // Preserve the offset when recreating the popup for the Start menu.
   if(previous!=null&&previous.Offset&&previous.tile==tile&&previous.ItemId==ItemId&&
      MenuOwner!=IntPtr.Zero&&previous.MenuOwner==MenuOwner&&a.C.On("StartPreviewFit")){
    Offset=true;offsetX=previous.offsetX;offsetY=previous.offsetY;zoom=previous.zoom;
    layout.LayoutTransform=new ScaleTransform(zoom,zoom);host.Width=layout.Width*zoom;
   }
   var initial=transform.TransformFromDevice.Transform(Offset?new Point(offsetX,offsetY):new Point(anchorX,anchorY));
   host.Left=initial.X;host.Top=initial.Y;
   host.SourceInitialized+=delegate{
    hwnd=new WindowInteropHelper(host).Handle;
    AuraDesk.PanelStyle(hwnd); // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
    HwndSource.FromHwnd(hwnd).AddHook(Messages);
   };
   host.SizeChanged+=delegate{Reposition();};
   host.ContentRendered+=delegate{Reposition();};
   host.Show();Reposition();
   if(a.checking)return;
   if(group.Count==1&&tile.IsMouseOver)QueueLook(true);
   if(MenuOwner!=IntPtr.Zero)
    a.SwitchNote(AuraNative.OwnedBy(hwnd,MenuOwner)?"Миниатюра VeloraBar · связь с Пуском установлена":"Миниатюра VeloraBar · Windows не подтвердила связь с Пуском");
   a.Defer("Слой миниатюры",50,CheckLayer,true);
   if(!tile.IsMouseOver&&!host.IsMouseOver)a.HidePreview(tile);
   a.Defer("Изображение окна",110,()=>{if(a.peek==this)Reposition();},true);
   a.Defer("Слой после анимации",360,()=>{if(a.peek==this){Reposition();CheckLayer();}},true);
   a.Defer("Звук окна",80,()=>{if(a.peek==this)Sound(-1);},true);
  }
  IntPtr Messages(IntPtr w,int msg,IntPtr wp,IntPtr lp,ref bool handled){
   if(msg==0x21){handled=true;return new IntPtr(3);}
   if(msg==0x2e0)a.Defer("Масштаб миниатюры",20,Reposition,true);
   return IntPtr.Zero;
  }
  int pad;
  System.Drawing.Rectangle monitor;
  void ArrangeAnchor(double width,double height,Matrix src){
   monitor=System.Windows.Forms.Screen.FromHandle(PanelHandle).Bounds;
   var pos=tile.PointToScreen(new Point(tile.ActualWidth/2,0));
   pad=(int)Math.Ceiling(6*src.M11);
   anchorWidth=(int)Math.Ceiling(width*src.M11);anchorHeight=(int)Math.Ceiling(height*src.M22);
   anchorX=AuraDesk.Fit((int)pos.X-anchorWidth/2,anchorWidth,monitor.Left+pad,monitor.Right-pad);
   int edge=(int)Math.Min(pos.Y-6*src.M22,Owner.PointToScreen(new Point(0,20)).Y);
   anchorY=AuraDesk.Fit(edge-anchorHeight-pad,anchorHeight,monitor.Top+pad,monitor.Bottom-pad);
  }
  IntPtr FindStart(){
   if(a.checking||a.launcher!=null)return IntPtr.Zero;
   var menu=AuraDesk.StartInWay(PanelHandle,AuraNative.GetForegroundWindow(),anchorX,anchorY,anchorWidth,anchorHeight,AuraNative.StartHost);
   return AuraNative.CanOwnPreview(menu)?menu:IntPtr.Zero;
  }
  bool MoveClear(IntPtr menu){
   if(!a.C.On("StartPreviewFit")||attempts>=2||host.IsMouseOver)return false;
   attempts++;
   int left,top;double factor;
   int width=(int)Math.Ceiling(anchorWidth/zoom),height=(int)Math.Ceiling(anchorHeight/zoom);
   int x=anchorX+(anchorWidth-width)/2,y=anchorY+anchorHeight-height;
   if(!AuraDesk.StartSpace(menu,x,y,width,height,monitor.Left,monitor.Top,monitor.Right,monitor.Bottom,
                          pad,out left,out top,out factor))return false;
   if(Offset&&left==offsetX&&top==offsetY&&factor==zoom)return false;
   Offset=true;offsetX=left;offsetY=top;zoom=factor;
   layout.LayoutTransform=new ScaleTransform(zoom,zoom);
   host.Width=layout.Width*zoom;
   host.UpdateLayout();
   Reposition();
   a.SwitchNote("Пуск перекрыл карточку · перенос на свободное место, "+Math.Round(zoom*100)+"%");
   a.Defer("Проверка места миниатюры",75,CheckLayer,true);
   return true;
  }
  internal void CheckLayer(){
   if(disposed||a.checking||a.ending||a.peek!=this||!Valid()||!Owner.IsVisible||!tile.IsVisible||
      (!tile.IsMouseOver&&!host.IsMouseOver)||Mouse.LeftButton!=MouseButtonState.Released||a.drag!=null)return;
   var menu=FindStart();
   // Only the card's position changes when its size changes. Do not cycle
   // between native owners for one-pixel differences in the measured height.
   if(menu==IntPtr.Zero&&AuraNative.CanOwnPreview(MenuOwner)&&AuraShell.SameScreen(PanelHandle,MenuOwner))return;
   if(menu!=MenuOwner){
    if(host.IsMouseOver&&Offset&&menu==IntPtr.Zero)return;
    // Recreate rather than changing the ownership of a live WPF HWND.
    int index=group.IndexOf(Handle);
    var live=tile.Tag as Item;
    if(index>=0&&live!=null&&live.id==ItemId)a.Preview(tile,live,group,index,menu);
    return;
   }
   if(menu==IntPtr.Zero||!host.IsVisible)return;
   int layer=AuraDesk.PreviewLayer(hwnd,menu,h=>{
    var root=AuraNative.GetAncestor(h,2);
    if(root==hwnd||root==menu)return root;
    return AuraNative.ProcessId(root)==AuraNative.ProcessId(menu)?menu:root;
   });
   if(layer<0&&MoveClear(menu))return;
   if(layer<0&&!retried){
    retried=true;
    Reposition();
    a.Defer("Повторная проверка слоя",100,CheckLayer,true);
    return;
   }
   if(layer==lastLayer)return;
   lastLayer=layer;
   a.SwitchNote(layer>0?(Offset?"Рядом с Пуском · открыты 9 из 9 точек":"Над Пуском · 9 из 9 точек миниатюры"):layer<0?"Пуск перекрывает миниатюру":"Порядок окон не подтверждён");
  }
  internal void Reposition(){
   if(placing||disposed||a.peek!=this||hwnd==IntPtr.Zero||!host.IsVisible||!tile.IsVisible||host.ActualHeight<=0)return;
   placing=true;
   try{
    var src=PresentationSource.FromVisual(host).CompositionTarget.TransformToDevice;
    ArrangeAnchor(host.ActualWidth,host.ActualHeight,src);
    if(Offset){
     int x=AuraDesk.Fit(offsetX,anchorWidth,monitor.Left+pad,monitor.Right-pad);
     int y=AuraDesk.Fit(Math.Min(anchorY,offsetY),anchorHeight,monitor.Top+pad,monitor.Bottom-pad);
     AuraDesk.RaisePreview(hwnd,x,y,anchorWidth,anchorHeight);
    }else AuraDesk.RaisePreview(hwnd,anchorX,anchorY,anchorWidth,anchorHeight);
    foreach(var cell in cells)cell.Draw(src);
   }finally{placing=false;}
  }
  void Draw(Matrix src){
    if(!Valid()||box.ActualWidth<8||box.ActualHeight<8){Release();StopLook();return;}
    var bounds=box.TranslatePoint(new Point(),root.viewport);
    if(bounds.Y< -1||bounds.Y+box.ActualHeight>root.viewport.ActualHeight+1){Release();StopLook();return;}
    if(thumb==IntPtr.Zero){
     thumb=AuraDesk.RegisterPreview(root.hwnd,Handle);
     if(thumb!=IntPtr.Zero){
      double aspect=AuraDesk.PreviewRatio(thumb);
      double height=Math.Max(88,Math.Min(132,Math.Round(218/aspect)+8));
      if(root.group.Count==1&&box.Height!=height){box.Height=height;a.Defer("Пропорции окна",15,Reposition,true);}
     }
    }
    var p=box.TranslatePoint(new Point(4,4),host);
    bool ok=AuraDesk.ShowPreview(thumb,(int)Math.Round(p.X*src.M11),(int)Math.Round(p.Y*src.M22),
     (int)Math.Round((box.ActualWidth-8)*root.zoom*src.M11),(int)Math.Round((box.ActualHeight-8)*root.zoom*src.M22));
    fallback.Visibility=V(!ok);
    if(!ok)Release();
  }
  void QueueLook(bool fromTile){
   if(!a.C.On("WindowLook")||a.checking||look!=null)return;
   int ticket=++lookTicket;
   a.Defer("Просмотр окна",fromTile?420:230,()=>{
    if(!Active||ticket!=lookTicket||!Valid()||a.drag!=null||Mouse.LeftButton!=MouseButtonState.Released)return;
    if(fromTile?!tile.IsMouseOver:!((FrameworkElement)box.Parent).IsMouseOver)return;
    ShowLook();
   },true);
  }
  internal void StopLook(){
   ++lookTicket;
   if(lookThumb!=IntPtr.Zero){AuraDesk.DwmUnregisterThumbnail(lookThumb);lookThumb=IntPtr.Zero;}
   var old=look;look=null;
   if(old!=null)old.Close();
  }
  internal void ShowLook(){
   if(!Active||!Valid()||look!=null||AuraNative.GetForegroundWindow()==Handle)return;
   try{
    // Only the DWM copy is placed on screen. Never restore or activate the source.
    var area=System.Windows.Forms.Screen.FromHandle(PanelHandle).WorkingArea;
    int bottom=Math.Min(area.Bottom,(int)Owner.PointToScreen(new Point(0,20)).Y);
    if(bottom-area.Top<100)return;
    var overlay=look=a.Frame("",1,false);
    overlay.ShowActivated=false;overlay.Focusable=false;overlay.IsHitTestVisible=false;
    overlay.SizeToContent=SizeToContent.Manual;overlay.Height=1;
    var dest=new WindowInteropHelper(overlay).EnsureHandle();
    AuraDesk.PassiveToast(dest);
    lookThumb=AuraDesk.RegisterPreview(dest,Handle);
    int left,top,width,height;
    if(!AuraDesk.LookBounds(Handle,lookThumb,area.Left,area.Top,area.Right,bottom,out left,out top,out width,out height)){
     StopLook();return;
    }
    overlay.Show();
    AuraDesk.RaisePreview(dest,left,top,width,height);
    if(!AuraDesk.ShowPreview(lookThumb,0,0,width,height)){StopLook();return;}
    root.Reposition();
   }catch(Exception e){StopLook();Log(e);}
  }
  void Discord(StackPanel panel){
   var tools=Child(panel,new UniformGrid{Rows=1});
   int count=a.C.N("DiscordButtons",4,3,4);
   foreach(string cmd in new[]{"Camera","Mic","Audio","Leave"}){
    if(cmd=="Camera"&&count==3)continue;
    string name=cmd=="Camera"?"Камера":cmd=="Mic"?"Микрофон":cmd=="Audio"?"Наушники":"Отключиться от канала";
    string glyph=cmd=="Camera"?"\uE714":cmd=="Mic"?"\uE720":cmd=="Audio"?"\uE7F6":"\uE8BB";
    string key=pid+"."+cmd;
    var btn=Mini(tools,glyph,name,()=>{});btn.Margin=new Thickness(2,6,2,0);
    var face=new Grid{Width=22,Height=20};
    Child(face,new TextBlock{Text=glyph,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
    var slash=Child(face,new System.Windows.Shapes.Line{X1=2,Y1=1,X2=20,Y2=19,Stroke=Brushes.LightCoral,StrokeThickness=2});
    btn.Content=face;
    Action refresh=()=>{
     bool off=a.discord.ContainsKey(key)&&a.discord[key];
     slash.Visibility=V(off);btn.Foreground=off||cmd=="Leave"?Brushes.LightCoral:Brushes.White;
     btn.Background=cmd=="Leave"?Paint("#562837"):Paint("#12FFFFFF");
    };
    refresh();
    btn.Click+=delegate{
     if(!Valid()||AuraNative.DiscordThumbClick(Handle,pid,count,cmd)!="Queued"){btn.ToolTip="Команда Discord недоступна";return;}
     if(cmd=="Leave"){a.discord.Clear();a.CloseCard();return;}
     a.discord[key]=!a.discord.ContainsKey(key)||!a.discord[key];refresh();
    };
   }
  }
 }
}
