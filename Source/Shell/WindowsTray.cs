using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;

internal sealed partial class Aura {
 Bar traySource;
 IntPtr maskedBar,routeBar;
 uint routePid;
 enum TrayRoute { Direct, Host, Focus, Reveal }
 TrayRoute lastRoute;
 string trayStatus="ещё не открывался";
 void FinishTrayHost(IntPtr bar){
  if(maskedBar!=bar||bar==IntPtr.Zero)return;
  maskedBar=IntPtr.Zero;
  if(!Replacing)return; // normal shutdown and Windows panel mode use Restore()
  AuraShell.DisableTrayHost(bar);
  Defer("Освободить область трея",100,()=>{
   if(Replacing&&maskedBar==IntPtr.Zero&&bar==AuraShell.Taskbar()&&!AuraShell.IsWindowVisible(bar))
    AuraShell.ReleaseTrayMask(bar);
  },true);
 }
 CancellationTokenSource trayCancel;
 static readonly SemaphoreSlim trayGate=new SemaphoreSlim(1);
 static AutomationElement lastChevron;
 static IntPtr lastBar;
 static uint lastPid;
 // Only used on the MTA worker under trayGate. Validate the live element on reuse.
 sealed class TrayAttempt {
  internal volatile string Step="поиск кнопки";
  internal volatile bool sent,started;
  internal int roots,nodes,normal,marked,anchors,before,focusIndex;
  internal bool requestedFocus,hostFocused;
  internal TrayProof invoked;
  internal string match="";
  internal string Report(string title){
   return started?title+" — "+Step+(roots>0?" ("+roots+" корн., "+nodes+" элем., "+normal+" кноп., "+marked+" стрел., значков "+anchors+", до них "+before+", фокус "+(requestedFocus?(hostFocused?"панель/":"ожидание/"):"без запроса/")+focusIndex+")":"")+". ":"";
  }
 }
 static bool OperateChevron(AutomationElement el,IntPtr bar,uint pid,bool prepare,CancellationToken cancel,TrayAttempt result,bool structural=false){
  if(el==null||cancel.IsCancellationRequested)return false;
  var info=el.Current;
  if(pid==0||info.ProcessId!=pid)return false;
  if(structural){
   if(!AuraShell.TrayButton(info.ClassName,info.AutomationId))return false;
  }else if(!AuraShell.IsChevron(info.ClassName,info.AutomationId,info.Name))return false;
  if(!info.IsEnabled){result.Step="кнопка недоступна";return false;}
  object pattern;
  if(!el.TryGetCurrentPattern(InvokePattern.Pattern,out pattern)&&
     !el.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out pattern)&&
     !el.TryGetCurrentPattern(TogglePattern.Pattern,out pattern)){
   result.Step="нет команды открытия";return false;
  }
  if(cancel.IsCancellationRequested||bar!=AuraShell.Taskbar()||AuraShell.WindowOwner(bar)!=pid)return false;
  // Never reuse a structural match without rechecking uniqueness.
  if(!structural){lastChevron=el;lastBar=bar;lastPid=pid;}
  if(prepare||AuraShell.OpenOverflow()!=IntPtr.Zero)return true;
  if(structural){
   try{result.invoked=new TrayProof(bar,pid,el.GetRuntimeId(),info.Name,Environment.TickCount);}
   catch(ElementNotAvailableException){return false;}
   catch(InvalidOperationException){result.invoked=null;}
  }
  if(result.match=="Win+B"&&!AuraShell.TrayFocusHost(bar,AuraNative.GetForegroundWindow(),pid))return false;
  if(cancel.IsCancellationRequested||bar!=AuraShell.Taskbar()||AuraShell.WindowOwner(bar)!=pid||AuraShell.OpenOverflow()!=IntPtr.Zero)return false;
  result.Step="команда отправлена";result.sent=true;
  if(pattern is ExpandCollapsePattern)((ExpandCollapsePattern)pattern).Expand();
  else if(pattern is InvokePattern)((InvokePattern)pattern).Invoke();
  else ((TogglePattern)pattern).Toggle();
  return true;
 }
 int trayEpoch;
 Bar queuedTray;
 Task trayDismissal;
 int dismissSequence;
 async Task DismissTray(IntPtr bar,IntPtr popup,int epoch){
  // An in-flight Explorer invocation can produce its window after cancellation.
  // Keep this wait inside the same session so no timer can hide a later popup.
  for(int n=0;popup==IntPtr.Zero&&n<12;n++){
   if(ending||epoch!=trayEpoch||bar!=AuraShell.Taskbar())return;
   await Task.Delay(12);
   popup=AuraShell.OpenOverflow();
  }
  if(ending||epoch!=trayEpoch||popup==IntPtr.Zero||bar!=AuraShell.Taskbar()||popup!=AuraShell.OpenOverflow())return;
  uint owner=AuraShell.WindowOwner(bar);
  int request=++dismissSequence;
  Func<bool> current=()=>!ending&&epoch==trayEpoch&&request==dismissSequence&&bar==AuraShell.Taskbar()&&
   owner==AuraShell.WindowOwner(bar)&&popup==AuraShell.OpenOverflow();
  try{
   AuraShell.CancelOverflow(popup);
   // The chevron is a toggle. Invoking it during dismissal can reopen the tray.
   await Task.Delay(70);
   if(current()&&AuraShell.HideStuckOverflow(bar,owner,popup)){
    // ShowWindowAsync queues the hide. Let Explorer process it before reuse.
    for(int n=0;n<10&&current();n++)await Task.Delay(12);
   }
  }catch(Exception e){Log(e);}
 }
 void StopTray(){
  var bar=AuraShell.Taskbar();
  if(trayCancel==null||trayCancel.IsCancellationRequested)return;
  trayCancel.Cancel();
  trayDismissal=DismissTray(bar,AuraShell.OpenOverflow(),trayEpoch);
 }
 // Resolve the button while Explorer still exposes its tree. Never invoke it at startup.
 static void PrepareTray(){
  IntPtr bar=AuraShell.Taskbar();
  if(bar==IntPtr.Zero||!AuraShell.IsWindowVisible(bar))return;
  Task.Run(()=>{
   using(var limit=new CancellationTokenSource(400))RequestOverflow(bar,limit.Token,new TrayAttempt(),true);
  });
 }
 static AutomationElement FindTrayButton(AutomationElement container,uint pid,CancellationToken cancel,TrayAttempt result,IntPtr bar){
  // Read both types in one UIA snapshot. Separate queries cannot preserve
  // tree order when Explorer inserts or removes a notification icon.
  var buttonType=new AndCondition(
   new PropertyCondition(AutomationElement.ClassNameProperty,"SystemTray.NormalButton"),
   new PropertyCondition(AutomationElement.AutomationIdProperty,"SystemTrayIcon"));
  var items=container.FindAll(TreeScope.Descendants,new AndCondition(
   new PropertyCondition(AutomationElement.ProcessIdProperty,(int)pid),
   new OrCondition(buttonType,new PropertyCondition(AutomationElement.AutomationIdProperty,"NotifyItemIcon"),
    new PropertyCondition(AutomationElement.ClassNameProperty,"SystemTray.NotifyIconView"))));
  var candidates=new System.Collections.Generic.List<AutomationElement>();
  int anchors=0,before=0;
  foreach(AutomationElement item in items){
   if(cancel.IsCancellationRequested)return null;
   var info=item.Current;
   if(!AuraShell.TrayButton(info.ClassName,info.AutomationId)){anchors++;continue;}
   if(anchors==0)before++;
   candidates.Add(item);
  }
  if(candidates.Count==0||cancel.IsCancellationRequested)return null;
  result.normal=candidates.Count;result.marked=0;result.anchors=anchors;result.before=before;
  if(candidates.Count==1){result.match="SystemTrayIcon";return candidates[0];}
  var proof=confirmedTray;
  var choices=new TrayChoice[candidates.Count];
  for(int i=0;i<candidates.Count;i++){
   if(cancel.IsCancellationRequested)return null;
   var button=candidates[i];
   var entry=choices[i]=InspectTrayButton(button,pid,cancel);
   if(entry.marker)result.marked++;
   if(proof!=null&&proof.Valid(bar,pid,Environment.TickCount)){
    try{entry.known=proof.Same(button.GetRuntimeId(),button.Current.Name);}
    catch(InvalidOperationException){}
   }
  }
  int slot=PickTrayButton(choices,anchors,before,false);
  if(slot>=0){
   result.match=choices[slot].marker?"метка стрелки":choices[slot].known?"подтверждённая кнопка":"перед значками";
   return candidates[slot];
  }
  // Focus can arrive on the XAML wrapper after Win+B, including during
  // the delayed retry. Do not send a second shortcut or guess by position.
  if(result.marked==0&&result.requestedFocus){
   for(int poll=0;poll<7&&!cancel.IsCancellationRequested;poll++){
    if(AuraShell.TrayFocusHost(bar,AuraNative.GetForegroundWindow(),pid)){
     result.hostFocused=true;
     try{
      ReadTrayFocus(choices,candidates,pid,cancel);
      slot=PickTrayButton(choices,anchors,before,true);
      if(slot>=0){
       result.focusIndex=slot+1;result.match="Win+B";return candidates[slot];
      }
     }catch(ElementNotAvailableException){}
    }else if(result.hostFocused)break;
    if(poll<6&&!cancel.IsCancellationRequested)Thread.Sleep(16);
   }
  }
  result.Step="неоднозначный выбор";return null;
 }
 static bool RequestOverflow(IntPtr bar,CancellationToken cancel,TrayAttempt result,bool prepare=false,bool focused=false){
  result.started=true;
  if(!trayGate.Wait(prepare?0:100)){result.Step="Проводник занят";return false;}
  try{
   if(cancel.IsCancellationRequested||bar!=AuraShell.Taskbar())return false;
   uint pid=AuraShell.WindowOwner(bar);
   Func<AutomationElement,bool> attempt=el=>{
    try{return OperateChevron(el,bar,pid,prepare,cancel,result);}
    catch(Exception e){result.Step="UIA 0x"+e.HResult.ToString("X8");return result.sent;}
   };
   if(focused&&AuraShell.TrayFocusHost(bar,AuraNative.GetForegroundWindow(),pid)){
    try{
     var el=AutomationElement.FocusedElement;
     for(int depth=0;depth<4&&el!=null&&!cancel.IsCancellationRequested;depth++){
      if(el.Current.ProcessId!=pid)break;
      if(attempt(el))return true;
      el=TreeWalker.RawViewWalker.GetParent(el);
     }
    }catch(ElementNotAvailableException){}
   }
   if(!focused&&lastChevron!=null&&bar==lastBar&&pid==lastPid&&attempt(lastChevron))return true;
   lastChevron=null;
   // FindFirst is important: a slow or unresponsive neighbouring icon must not
   // hold up an otherwise valid chevron until a full taskbar scan finishes.
   var exact=new OrCondition(
    new PropertyCondition(AutomationElement.ClassNameProperty,"SystemTray.ChevronIconView"),
    new PropertyCondition(AutomationElement.AutomationIdProperty,"SystemTrayIconChevron"),
    new PropertyCondition(AutomationElement.AutomationIdProperty,"HiddenIconsButton"),
    new PropertyCondition(AutomationElement.AutomationIdProperty,"SystemTrayChevron"),
    new PropertyCondition(AutomationElement.NameProperty,"Меню скрытых значков"),
    new PropertyCondition(AutomationElement.NameProperty,"Hidden icons menu"),
    new PropertyCondition(AutomationElement.NameProperty,"Показать скрытые значки"),
    new PropertyCondition(AutomationElement.NameProperty,"Notification Chevron"),
    new PropertyCondition(AutomationElement.NameProperty,"Show hidden icons"));
   var roots=AuraShell.TrayRoots(bar);result.roots=roots.Length;
   var wholeFirst=(IntPtr[])roots.Clone();
   Array.Reverse(wholeFirst);
   for(int pass=0;pass<3;pass++)foreach(IntPtr root in pass==1?wholeFirst:roots){
    if(cancel.IsCancellationRequested||bar!=AuraShell.Taskbar())return false;
    try{
     var container=AutomationElement.FromHandle(root);
     if(cancel.IsCancellationRequested)return false;
     if(pass==0){
      if(attempt(container.FindFirst(TreeScope.Descendants,exact)))return true;
      continue;
     }
     if(pass==1){
      // Check the whole taskbar first. A bridge may expose only a subset.
      if(result.normal!=0)continue;
      var candidate=FindTrayButton(container,pid,cancel,result,bar);
      if(candidate!=null&&OperateChevron(candidate,bar,pid,prepare,cancel,result,true))return true;
      continue;
     }
     var cache=new CacheRequest{TreeFilter=Automation.RawViewCondition};
     foreach(var prop in new[]{AutomationElement.NameProperty,AutomationElement.AutomationIdProperty,AutomationElement.ClassNameProperty})cache.Add(prop);
     AutomationElementCollection buttons;
     // XAML can report the chevron as Custom, Group or MenuItem. Read
     // identity properties in one batch and validate before invoking anything.
     using(cache.Activate())buttons=container.FindAll(TreeScope.Descendants,Automation.RawViewCondition);
     result.nodes+=buttons.Count;
     foreach(AutomationElement el in buttons){
      if(cancel.IsCancellationRequested)return false;
      var info=el.Cached;
      if(AuraShell.IsChevron(info.ClassName,info.AutomationId,info.Name)&&attempt(el))return true;
     }
    }catch(Exception e){result.Step="поиск UIA 0x"+e.HResult.ToString("X8");if(result.sent)return true;}
   }
   if(result.Step=="поиск кнопки")result.Step="кнопка не найдена";
  }catch(Exception e){result.Step="UIA 0x"+e.HResult.ToString("X8");Log(e);}
  finally{trayGate.Release();}
  return false;
 }
 async Task<bool> TryOverflow(IntPtr bar,CancellationToken lifetime,TrayAttempt result,bool hosted=false,bool focused=false){
  using(var attempt=CancellationTokenSource.CreateLinkedTokenSource(lifetime)){
   var token=attempt.Token;
   attempt.CancelAfter(hosted?700:300);
   var worker=Task.Run(()=>RequestOverflow(bar,token,result,false,focused));
   try{
    // Do not wait for an Invoke provider to return before observing the popup.
    while(!token.IsCancellationRequested&&!worker.IsCompleted&&!result.sent){
     if(AuraShell.OpenOverflow()!=IntPtr.Zero)return true;
     await Task.WhenAny(worker,Task.Delay(12));
    }
    if(!worker.IsCompleted&&!result.sent)result.Step="истёк срок поиска";
    if(result.sent){
     var wait=System.Diagnostics.Stopwatch.StartNew();
     while(!lifetime.IsCancellationRequested&&wait.ElapsedMilliseconds<360){
      if(AuraShell.OpenOverflow()!=IntPtr.Zero)return true;
      await Task.Delay(12);
     }
    }
    return AuraShell.OpenOverflow()!=IntPtr.Zero;
   }finally{attempt.Cancel();}
  }
 }
 static readonly SemaphoreSlim measureGate=new SemaphoreSlim(1);
 static int[] MeasureTray(IntPtr popup,CancellationToken cancel){
  if(!measureGate.Wait(0))return null;
  try{
   if(cancel.IsCancellationRequested||popup!=AuraShell.OpenOverflow()||!AuraShell.ModernOverflow(popup))return null;
   var root=AutomationElement.FromHandle(popup);
   var frame=root.Current.BoundingRectangle;
   if(frame.IsEmpty)return null;
   var cache=new CacheRequest{TreeFilter=Automation.RawViewCondition};
   cache.Add(AutomationElement.BoundingRectangleProperty);
   AutomationElementCollection icons;
   using(cache.Activate())icons=root.FindAll(TreeScope.Descendants,new OrCondition(
    new PropertyCondition(AutomationElement.ClassNameProperty,"SystemTray.NotifyIconView"),
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)));
   var starts=new System.Collections.Generic.SortedSet<int>();
   foreach(AutomationElement icon in icons){
    var box=icon.Cached.BoundingRectangle;
    if(box.IsEmpty||box.Width<2||box.Height<12||box.Top<frame.Top-2||box.Top>=frame.Bottom||box.Left<frame.Left||box.Left>=frame.Right)continue;
    starts.Add((int)Math.Round(box.Left-frame.Left));
   }
   if(starts.Count<2||starts.Count>8||cancel.IsCancellationRequested)return null;
   int pitch=(int)Math.Round((starts.Max-starts.Min)/(double)(starts.Count-1));
   int n=0;
   foreach(int x in starts)if(Math.Abs(x-starts.Min-n++*pitch)>3)return null;
   return new[]{starts.Min,starts.Max,pitch};
  }catch(Exception){return null;}finally{measureGate.Release();}
 }
 // ShowWindowAsync queues a request. Confirm visibility before accepting the
 // route, and never invoke the toggle if Explorer has already shown its popup.
 static async Task<bool> ShowExistingTray(Func<bool> valid,Func<bool> visible,Func<bool> reveal){
  if(!valid())return false;
  if(visible())return true;
  if(!reveal())return valid()&&visible();
  for(int n=0;n<16&&valid();n++){
   if(visible())return true;
   await Task.Delay(12);
  }
  return valid()&&visible();
 }
 void Overflow(Bar b){
  if(ending||windowsPanel||b.closed)return;
  ToggleTray(b,RunTray,StopTray,120);
 }
 // All input and continuations run on the WPF dispatcher. Keep one owner until
 // the old popup and its outstanding hide request have both finished.
 async void ToggleTray(Bar b,Func<Bar,CancellationToken,Task> run,Action stop,int reopenDelay=0){
  if(trayCancel!=null){
   if(trayCancel.IsCancellationRequested)queuedTray=queuedTray==null?b:null;
   else stop();
   return;
  }
  while(b!=null&&!ending&&!windowsPanel&&!b.closed){
   var cancel=trayCancel=new CancellationTokenSource();
   queuedTray=null;trayDismissal=null;
   try{
    await run(b,cancel.Token);
    if(trayDismissal!=null){
     await trayDismissal;
     // Keep the closing session active while Explorer settles. Clicks in
     // this interval still toggle the queued intent, as during dismissal.
     if(reopenDelay>0&&!ending)await Task.Delay(reopenDelay);
    }
   }catch(Exception ex){Log(ex);queuedTray=null;}
   finally{
    var source=traySource;
    traySource=null;trayCancel=null;trayDismissal=null;
    cancel.Dispose();
    if(source!=null)source.AfterTray();
   }
   b=queuedTray;queuedTray=null;
   if(card!=null||launcher!=null||AuraShell.TrayEscape())break;
  }
 }
 async Task RunTray(Bar b,CancellationToken token){
  DiscordOverflow(false);
  long clicked=life.ElapsedMilliseconds;
  if(trayBackup!=null){CloseCard();return;}
  CloseLauncher();CloseCard();
  var bar=AuraShell.Taskbar();
  if(bar==IntPtr.Zero){trayStatus="Проводник не найден";OpenTrayBackup(b);return;}
  int epoch=++trayEpoch;
  traySource=b;b.Wings();
  var button=b.Btn("TrayArrow");
  var oldBrush=button.Background;
  var oldForeground=button.Foreground;
  button.Foreground=Paint(Accent);
  button.Background=Paint(Accent,.32);
  button.ToolTip="Открываем системный трей…";
  bool wasDown=AuraShell.TrayMouse(),wasEsc=AuraShell.TrayEscape(),hadPopup=false;
  var watch=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(22)};
  bool arrowDown=false;
  watch.Tick+=delegate{
   if(token.IsCancellationRequested||ending||b.closed||bar!=AuraShell.Taskbar()){watch.Stop();return;}
   bool down=AuraShell.TrayMouse(),esc=AuraShell.TrayEscape();
   // The arrow handles mouse-down itself. Do not let polling cancel first
   // and turn the same WPF press into a queued reopen. If Explorer captures
   // the entire click, release still closes this session.
   if(esc&&!wasEsc)StopTray();
   else if(down&&!wasDown&&AuraShell.OutsideOverflow(AuraShell.OpenOverflow())){
    arrowDown=b.PointerOver(button);
    if(!arrowDown)StopTray();
   }else if(!down&&wasDown&&arrowDown)StopTray();
   wasDown=down;wasEsc=esc;
  };
  watch.Start();
  var arrow=button.Content as FrameworkElement;
  Func<bool> valid=()=>!ending&&!b.closed&&!token.IsCancellationRequested&&bar==AuraShell.Taskbar()&&!windowsPanel&&card==null;
  var suppressedTransitions=new System.Collections.Generic.HashSet<IntPtr>();
  uint shellOwner=AuraShell.WindowOwner(bar);
  try{
   var layout=new AuraShell.OverflowLayout();
   Action<IntPtr> position=h=>{
    if(!Replacing||!button.IsLoaded||!valid())return;
    var x=button.PointToScreen(new Point(button.ActualWidth/2,0));
    var edge=b.w.PointToScreen(new Point(0,14));var d=b.d;
    layout.Position(h,(int)x.X,(int)edge.Y,d.Left,d.Top,d.Right,d.Bottom,life.ElapsedMilliseconds);
   };
   var foreground=AuraNative.GetForegroundWindow();
   var direct=new TrayAttempt();var host=new TrayAttempt();var focus=new TrayAttempt();var retry=new TrayAttempt();
   uint pid=AuraShell.WindowOwner(bar);
   var preferred=Replacing&&pid!=0&&pid==routePid&&bar==routeBar?lastRoute:TrayRoute.Direct;
   // Once the button is known, ask the live host first. Win+B is only
   // needed if Explorer rebuilt its tree and the ID can no longer be found.
   var proof=confirmedTray;
   if(preferred==TrayRoute.Focus&&proof!=null&&proof.Valid(bar,pid,Environment.TickCount))preferred=TrayRoute.Host;
   var used=TrayRoute.Direct;
   trayStatus="запрос к Проводнику";
   if(!valid())return;
   Func<bool> visible=()=>AuraShell.OpenOverflow()!=IntPtr.Zero;
   Action preparePosition=()=>{
    if(!Replacing||!button.IsLoaded||!valid())return;
    var x=button.PointToScreen(new Point(button.ActualWidth/2,0));
    var edge=b.w.PointToScreen(new Point(0,14));var d=b.d;
    AuraShell.PositionHiddenOverflow(bar,(int)x.X,(int)edge.Y,d.Left,d.Top,d.Right,d.Bottom,suppressedTransitions);
   };
   Func<bool> reveal=()=>{
    if(!Replacing)return false;
    preparePosition();
    return AuraShell.RevealOverflow(bar);
   };
   preparePosition();
   bool known=pid!=0&&pid==routePid&&bar==routeBar;
   bool opened=visible();
   if(!opened&&Replacing&&known&&preferred==TrayRoute.Reveal)
    opened=await ShowExistingTray(valid,visible,reveal);
   if(!valid())return;
   if(opened)used=TrayRoute.Reveal;
   bool preferHost=preferred==TrayRoute.Host||preferred==TrayRoute.Focus;
   // A hidden taskbar may expose a cached button that accepts Invoke without
   // creating a flyout. Start with the live masked host on a cold session.
   if(!opened&&!preferHost&&(!Replacing||known))opened=await TryOverflow(bar,token,direct);
   if(!valid())return;
   if(!opened&&Replacing){
    opened=AuraShell.OpenOverflow()!=IntPtr.Zero;
    if(!opened){
     var failure=AuraShell.EnableTrayHost(bar);
     if(failure==null){
      maskedBar=bar;
      for(int i=0;i<16&&valid()&&!AuraShell.IsWindowVisible(bar);i++)await Task.Delay(12);
      if(!valid())return;
      if(AuraShell.TrayMasked(bar)&&AuraShell.IsWindowVisible(bar)){
       // Try each path at most once, starting with the last successful one.
       for(int pass=0;pass<2&&valid()&&!opened;pass++){
        if(AuraShell.OpenOverflow()!=IntPtr.Zero){opened=true;break;}
        if(!AuraShell.TrayMasked(bar)||host.sent||focus.sent)break;
        bool focused=(pass==0)==(preferred==TrayRoute.Focus);
        if(focused){
         var currentForeground=AuraNative.GetForegroundWindow();
         if(currentForeground!=foreground&&currentForeground!=bar)continue;
         focus.requestedFocus=AuraNative.FocusNotificationArea(currentForeground);
         if(!focus.requestedFocus&&currentForeground!=bar)continue;
         used=TrayRoute.Focus;
         for(int i=0;i<8&&valid()&&AuraNative.GetForegroundWindow()!=bar&&AuraShell.OpenOverflow()==IntPtr.Zero;i++)await Task.Delay(12);
         if(!valid())return;
        }else used=TrayRoute.Host;
        preparePosition();
        opened=AuraShell.OpenOverflow()!=IntPtr.Zero||await TryOverflow(bar,token,focused?focus:host,true,focused);
       }
       if(!opened&&valid()&&!host.sent&&!focus.sent&&AuraShell.TrayMasked(bar)){
        // Explorer can expose an empty XAML tree while resuming a hidden taskbar.
        await Task.Delay(180);
        if(!valid())return;
        if(AuraShell.TrayMasked(bar)){
         used=TrayRoute.Host;
         retry.requestedFocus=focus.requestedFocus;
         opened=AuraShell.OpenOverflow()!=IntPtr.Zero||await TryOverflow(bar,token,retry,true,retry.requestedFocus);
        }
       }
      }else{host.started=true;host.Step="системная панель не готова";}
     }else{
      host.started=true;host.Step=failure;
      if(preferHost||!known)opened=await TryOverflow(bar,token,direct);
     }
    }
   }
   if(!valid())return;
   if(!opened&&Replacing){
    opened=await ShowExistingTray(valid,visible,reveal);
    if(!valid())return;
    if(opened)used=TrayRoute.Reveal;
   }
   string elapsed=(life.ElapsedMilliseconds-clicked)+" мс";
   if(!opened){
    confirmedTray=null;routeBar=IntPtr.Zero;
    trayStatus="окно не появилось за "+elapsed+". "+direct.Report("Прямой вызов")+
     host.Report("Проводник")+focus.Report("Фокус")+retry.Report("Повтор");
    OpenTrayBackup(b);
    return;
   }
   string route=used==TrayRoute.Reveal?"окно Проводника":used==TrayRoute.Focus?"область уведомлений":
    used==TrayRoute.Host?"системная панель":"прямой вызов";
   // Cache only a popup that stayed open beyond the first animation frames.
   var matched=used==TrayRoute.Focus?focus:used==TrayRoute.Direct?direct:retry.sent?retry:host;
   if(matched.sent&&matched.match!="")route+=" · "+matched.match;
   trayStatus="проверка окна · "+route;
   var candidate=AuraShell.OpenOverflow();
   bool reachable=false;
   for(int n=0;n<24&&valid();n++){
    var h=AuraShell.OpenOverflow();
    // Classic Explorer can dismiss the first flyout while its owner is
    // changing visibility. Reuse the initialized toolbar once, never toggle.
    if(n==9&&h==IntPtr.Zero&&Replacing&&candidate!=IntPtr.Zero&&
       !AuraShell.ModernOverflow(candidate)&&!AuraShell.TrayEscape()&&!AuraShell.TrayMouse()&&reveal()){
     used=TrayRoute.Reveal;route="окно Проводника";
    }
    if(h!=IntPtr.Zero&&button.IsLoaded){
     candidate=h;
     var d=b.d;
     position(h);
     // Give Explorer a dispatcher turn to apply the move before uncloaking.
     if(n>=2&&AuraShell.IsStagedOverflow(h))AuraShell.RevealStagedOverflow(shellOwner);
     if(n>=2&&AuraShell.TrayReachable(h,d.Left,d.Top,d.Right,d.Bottom)){reachable=true;break;}
     if(n==5||n==15)AuraShell.RaiseOverflow(h);
    }
    await Task.Delay(16);
   }
   if(!valid())return;
   if(!reachable){
    confirmedTray=null;routeBar=IntPtr.Zero;
    trayStatus=(AuraShell.OpenOverflow()==IntPtr.Zero?"окно исчезло":"окно недоступно")+" · "+route+layout.Report;
    if(candidate!=IntPtr.Zero&&candidate==AuraShell.OpenOverflow())await DismissTray(bar,candidate,epoch);
    if(valid())OpenTrayBackup(b);
    return;
   }
   trayStatus="открыт · "+route+" · "+(life.ElapsedMilliseconds-clicked)+" мс";
   button.ToolTip="Скрыть значки";
   hadPopup=true;
   if(arrow!=null){arrow.RenderTransformOrigin=new Point(.5,.5);arrow.RenderTransform=new RotateTransform(180);}
   string openedStatus=trayStatus;
   Task<int[]> measure=null;bool measured=false;
   int missing=0;IntPtr tracked=AuraShell.OpenOverflow();
   for(int i=0;valid();i++){
    var pop=AuraShell.OpenOverflow();
    if(pop==IntPtr.Zero){
     if(++missing>=2){
      if(i<7&&valid()&&!AuraShell.TrayMouse()&&!AuraShell.TrayEscape()){
       confirmedTray=null;routeBar=IntPtr.Zero;
       trayStatus="Проводник сразу закрыл окно · "+route+" · "+elapsed;
       OpenTrayBackup(b);
      }
      break;
     }
    }
    else if(tracked!=IntPtr.Zero&&tracked!=pop){tracked=pop;layout=new AuraShell.OverflowLayout();measured=false;measure=null;}
    else{
     missing=0;
     if(i==7){
      routeBar=bar;routePid=pid;lastRoute=used;
      // Cache an ID, never a button index, and only after a stable, reachable popup.
      if(used!=TrayRoute.Reveal&&matched.sent&&matched.invoked!=null&&pop==candidate&&
         AuraShell.WindowOwner(pop)==pid)confirmedTray=matched.invoked;
     }
     if((i<14||i%4==0)&&Replacing&&button.IsLoaded){
      var x=button.PointToScreen(new Point(button.ActualWidth/2,0));
      var edge=b.w.PointToScreen(new Point(0,14));var d=b.d;
      if(!measured&&i>=16){
       if(measure==null)measure=Task.Run(()=>MeasureTray(pop,token));
       else if(measure.IsCompleted){
        measured=true;var icons=measure.Result;
        if(icons!=null)layout.SetIcons(icons);
       }
      }
      layout.Position(pop,(int)x.X,(int)edge.Y,d.Left,d.Top,d.Right,d.Bottom,life.ElapsedMilliseconds);
      trayStatus=openedStatus+layout.Report;
     }
    }
    await Task.Delay(i<13||missing!=0?16:48);
   }
  }catch(Exception e){
   Log(e);
   if(valid()){trayStatus="Ошибка Windows 0x"+e.HResult.ToString("X8");OpenTrayBackup(b);}
  }
  finally{
   watch.Stop();
   AuraShell.RevealStagedOverflow(shellOwner);
   foreach(var h in suppressedTransitions)AuraShell.RestoreOverflowTransitions(h,shellOwner);
   button.Background=oldBrush;
   button.Foreground=oldForeground;
   button.ToolTip="Скрытые значки Windows · ПКМ — параметры панели задач";
   FinishTrayHost(bar);
   if(!hadPopup&&token.IsCancellationRequested)trayStatus="отменено";
   if(trayBackup==null&&!ending&&bar==AuraShell.Taskbar()&&!token.IsCancellationRequested&&!valid())
    trayDismissal=DismissTray(bar,AuraShell.OpenOverflow(),epoch);
   if(token.IsCancellationRequested&&!ending&&bar==AuraShell.Taskbar()&&trayDismissal==null)
    trayDismissal=DismissTray(bar,AuraShell.OpenOverflow(),epoch);
   if(arrow!=null)arrow.RenderTransform=Transform.Identity;
   if(!token.IsCancellationRequested)trayCancel.Cancel();
  }
 }
}
