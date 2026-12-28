using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

internal sealed partial class Aura {
 static void CheckTrayIdentity(){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Выбор кнопки трея · "+name);};
  var two=new[]{new TrayChoice(),new TrayChoice()};
  check(PickTrayButton(two,0,2,false)<0,"две неизвестные кнопки, значков и фокуса нет");
  two[1].focused=true;
  check(PickTrayButton(two,0,2,false)<0&&PickTrayButton(two,0,2,true)==1,"поздний фокус Win+B");
  two[0].focused=true;
  check(PickTrayButton(two,0,2,true)<0,"противоречивый фокус");
  two[1].known=true;
  check(PickTrayButton(two,0,2,false)==1,"ранее подтверждённая кнопка");
  Array.Reverse(two);
  check(PickTrayButton(two,0,2,false)==0,"перестановка кнопок");
  two[1].marker=true;
  check(PickTrayButton(two,0,2,false)==1,"явная метка выше кэша");
  two[0].marker=true;
  check(PickTrayButton(two,0,2,false)<0,"две метки");
  two[0].excluded=true;
  check(PickTrayButton(two,0,2,false)==1,"пропуск чужого значка");
  var bar=new IntPtr(123);
  var proof=new TrayProof(bar,12,new[]{41,73},"",100);
  check(proof.Valid(bar,12,110)&&!proof.Valid(bar,13,110)&&!proof.Valid(new IntPtr(124),12,110)&&
   !proof.Valid(bar,12,600101)&&proof.Same(new[]{41,73},"")&&!proof.Same(new[]{41,75},"")&&
   !proof.Same(new[]{41,73},"Other"),"смена Проводника и проверка срока");
  check(TrayShortcut("Win + B")&&TrayShortcut("Windows+B")&&!TrayShortcut("Win+V")&&
   AuraShell.IsChevron("SystemTray.NormalButton","SystemTrayIcon","Отобразить скрытые значки, кнопка")&&
   !AuraShell.IsChevron("SystemTray.NotifyIconView","SystemTrayIcon","Отобразить скрытые значки, кнопка"),"доступные названия");
  Console.WriteLine("PASS: tray ambiguity, deferred focus, reordered buttons and Explorer restart");
  if(Environment.GetEnvironmentVariable("VELORA_PREVIEW")=="1")CheckTrayAutomation();
 }
 // Exercise the real UI Automation client on our own disposable WPF controls.
 // No keyboard input, invocation or interaction with the Explorer taskbar.
 sealed class TrayProbeButton : Button {
  protected override AutomationPeer OnCreateAutomationPeer(){return new TrayProbePeer(this);}
 }
 sealed class TrayProbePeer : FrameworkElementAutomationPeer {
  internal TrayProbePeer(TrayProbeButton owner):base(owner){}
  protected override string GetClassNameCore(){return "SystemTray.NormalButton";}
  protected override AutomationControlType GetAutomationControlTypeCore(){return AutomationControlType.Button;}
 }
 static void CheckTrayAutomation(){
  var pair=new StackPanel();
  for(int n=0;n<2;n++){
   var button=new TrayProbeButton{Width=36,Height=32};
   AutomationProperties.SetAutomationId(button,"SystemTrayIcon");
   if(n==1)AutomationProperties.SetHelpText(button,"Отобразить скрытые значки, кнопка");
   pair.Children.Add(button);
  }
  var window=new Window{ShowInTaskbar=false,ShowActivated=false,Opacity=0,WindowStyle=WindowStyle.None,
    Width=60,Height=80,Content=pair};
  try{
   window.Show();window.UpdateLayout();
   var handle=new WindowInteropHelper(window).Handle;
   var frame=new DispatcherFrame();
   var dispatcher=window.Dispatcher;
   var worker=Task.Run(()=>{
    try{
     var container=AutomationElement.FromHandle(handle);
     var attempt=new TrayAttempt();
     var button=FindTrayButton(container,Pid,CancellationToken.None,attempt,handle);
     if(attempt.normal!=2||attempt.anchors!=0||attempt.before!=2||attempt.marked!=1||
        button==null||button.Current.HelpText!="Отобразить скрытые значки, кнопка")
      throw new InvalidDataException("Проверка UIA · "+attempt.normal+" / "+attempt.marked+" / "+attempt.match);
     var proof=new TrayProof(handle,Pid,button.GetRuntimeId(),button.Current.Name,Environment.TickCount);
     dispatcher.Invoke(new Action(()=>AutomationProperties.SetHelpText(pair.Children[1],"")));
     var anonymous=new TrayAttempt();
     if(FindTrayButton(container,Pid,CancellationToken.None,anonymous,handle)!=null||
        anonymous.normal!=2||anonymous.marked!=0||anonymous.anchors!=0||anonymous.before!=2)
      throw new InvalidDataException("Проверка UIA · выбрана неподтверждённая кнопка");
     confirmedTray=proof;
     var again=new TrayAttempt();
     var found=FindTrayButton(container,Pid,CancellationToken.None,again,handle);
     if(found==null||!Automation.Compare(button,found)||again.marked!=0)
      throw new InvalidDataException("Проверка UIA · изменилась кнопка после исчезновения подсказки");
    }finally{confirmedTray=null;dispatcher.BeginInvoke(new Action(()=>frame.Continue=false));}
   });
   Dispatcher.PushFrame(frame);worker.GetAwaiter().GetResult();
   Console.WriteLine("PASS: WPF automation selects by HelpText, refuses ambiguity and recovers the verified tray button after the hint disappears");
  }finally{window.Close();}
 }
}
