using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

internal sealed partial class Aura {
 bool languageBusy;
 uint activeOwner,pressOwner;
 IntPtr pressTarget;
 Bar pressSource;
 void RememberInput(Bar source){
  pressSource=source;pressTarget=InputWindow();
  pressOwner=pressTarget==IntPtr.Zero?0:AuraNative.ProcessId(pressTarget);
 }
 ToolTip languageTip;
 IntPtr InputWindow(){
  IntPtr fg=AuraNative.GetForegroundWindow();
  if(fg==IntPtr.Zero||bars.Any(b=>b.h==fg))
   return activeOwner!=0&&AuraNative.ProcessId(active)==activeOwner?active:IntPtr.Zero;
  return fg;
 }
 void RefreshLanguage(){
  foreach(var bar in bars)bar.Lang();
 }
 void LanguageHint(Bar source,string text){
  if(ending||source.closed)return;
  if(languageTip!=null)languageTip.IsOpen=false;
  languageTip=new ToolTip{Content=text,PlacementTarget=source.Btn("Language"),Placement=PlacementMode.Top,StaysOpen=true,IsOpen=true};
  Defer("Подсказка языка",2200,()=>{languageTip.IsOpen=false;languageTip=null;},true);
 }
 async void ChangeLanguage(Bar source){
  if(ending||source.closed||languageBusy)return;
  languageBusy=true;
  try{
   if(languageTip!=null)languageTip.IsOpen=false;
   bool pressed=pressSource==source;
   pressSource=null;
   IntPtr target=pressed?pressTarget:InputWindow();
   uint owner=pressed?pressOwner:target==IntPtr.Zero?0:AuraNative.ProcessId(target);
   if(target==IntPtr.Zero||owner==0||AuraNative.ProcessId(target)!=owner||
      !AuraNative.IsWindowVisible(target)||AuraNative.IsIconic(target)){
    LanguageHint(source,"Сначала выбери окно для ввода текста.");return;
   }
   IntPtr fg=AuraNative.GetForegroundWindow();
   if(fg==IntPtr.Zero){await Task.Delay(45);fg=AuraNative.GetForegroundWindow();}
   if(ending||source.closed||AuraNative.ProcessId(target)!=owner)return;
   IntPtr panel=IntPtr.Zero;
   if(fg!=target){
    // A previous panel interaction can leave the taskbar in the foreground.
    // Never direct simulated keys to the bar or a newly selected application.
    if(!bars.Any(b=>!b.closed&&b.h==fg)||target!=active||owner!=activeOwner)return;
    AuraNative.SetForegroundWindow(target);
    for(int i=0;i<4&&AuraNative.GetForegroundWindow()==fg;i++)await Task.Delay(25);
    if(ending||source.closed||AuraNative.ProcessId(target)!=owner)return;
    if(AuraNative.GetForegroundWindow()==fg&&bars.Any(b=>!b.closed&&b.h==fg))panel=fg;
    else if(AuraNative.GetForegroundWindow()!=target)return;
   }
   IntPtr before=AuraNative.CurrentLayout(target),desired=AuraNative.LayoutAfter(before);
   if(owner==0||before==IntPtr.Zero){LanguageHint(source,"Не удалось определить язык окна.");return;}
   // An accepted Win+Space is not an acknowledgement from the input service.
   // Observe the original window and only retry with an absolute HKL.
   string result=panel==IntPtr.Zero?AuraNative.SwitchLayout(target):
    AuraNative.LayoutKeysDown()?"Busy":"Direct";
   if(result=="Busy"){LanguageHint(source,"Отпусти клавиши Ctrl, Alt, Shift, Win и пробел.");return;}
   if(result=="Changed")return;
   bool moved=false;
   var watch=System.Diagnostics.Stopwatch.StartNew();
   long retry=result=="Sent"?340:0;
   int stage=0;
   while(watch.ElapsedMilliseconds<1150){
    await Task.Delay(45);
    if(ending||source.closed||AuraNative.ProcessId(target)!=owner)return;
    IntPtr current=AuraNative.CurrentLayout(target);
    var foreground=AuraNative.GetForegroundWindow();
    if(panel!=IntPtr.Zero&&foreground==target)panel=IntPtr.Zero;
    bool same=foreground==target||panel!=IntPtr.Zero&&foreground==panel&&
     bars.Any(b=>b.h==panel&&!b.closed)&&active==target&&activeOwner==owner;
    if(AuraNative.LayoutChanged(before,current)){
     if(same)RefreshLanguage();
     Defer("Язык после смены",120,RefreshLanguage,true);
     return;
    }
    if(!same)moved=true;
    if(moved&&foreground!=IntPtr.Zero&&foreground!=target&&AuraNative.ProcessId(foreground)!=owner)return;
    if(stage>=2||watch.ElapsedMilliseconds<retry||
       !AuraNative.CanRetryLayout(true,same,moved,before,current,desired))continue;
    if(AuraNative.LayoutKeysDown())return;
    string status=AuraNative.ApplyLayout(target,owner,before,desired,stage==1,panel);
    stage++;retry=watch.ElapsedMilliseconds+230;
    if(status=="Denied"){LanguageHint(source,"Windows не разрешила сменить раскладку в этом окне.");return;}
   }
   LanguageHint(source,moved?"Сменилось активное окно. Нажми ещё раз.":desired==IntPtr.Zero?
    "Вторая раскладка не найдена. Правая кнопка открывает параметры языка.":"Windows не подтвердила смену раскладки. Проверь Win + пробел.");
  }catch(Exception ex){Log(ex);LanguageHint(source,"Не удалось переключить раскладку.");}
  finally{languageBusy=false;if(!ending)RefreshLanguage();}
 }
}
