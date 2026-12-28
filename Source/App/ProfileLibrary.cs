using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 const int MaxStyles=16;
 static Map[] SavedStyles(Profile profile){
  return Profile.List(profile.data,"appearanceProfiles").OfType<Map>()
   .Where(x=>Profile.Get(x,"name")!=""&&Profile.Get(x,"style")!="").Take(MaxStyles).ToArray();
 }
 static bool StoreStyle(Profile profile,string name,Map replace=null){
  name=(name??"").Trim();
  var styles=SavedStyles(profile).ToList();
  if(name.Length<1||name.Length>40||styles.Any(x=>x!=replace&&string.Equals(Profile.Get(x,"name"),name,StringComparison.OrdinalIgnoreCase)))return false;
  if(replace==null){
   if(styles.Count>=MaxStyles)return false;
   replace=new Map();styles.Add(replace);
  }
  replace["name"]=name;replace["style"]=Profile.Json.Serialize(profile.Appearance().data);
  profile.data["appearanceProfiles"]=styles.ToArray();
  return true;
 }
 static void UseStyle(Profile profile,Map row){
  profile.ApplyAppearance(new Profile(Profile.Get(row,"style")));
 }
 void ProfileLibrary(){
  Heading("Мои профили");
  Hint("Профиль хранит оформление всех экранов и расположение виджетов. Чтобы оставить изменения, нажми «Готово».");
  var header=Child(content,new DockPanel{Margin=new Thickness(0,6,0,6)});
  TextBox title=new TextBox{MaxLength=40,ToolTip="Название нового профиля",VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,3,6,3)};
  var note=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=Paint(Accent)};
  var save=ActionButton(header,"Сохранить текущий вид",()=>{
   if(StoreStyle(C,title.Text))RefreshPage();
   else note.Text=SavedStyles(C).Length==MaxStyles?"Уже сохранено 16 профилей":"Введи новое название профиля";
  });
  DockPanel.SetDock(save,Dock.Right);header.Children.Add(title);
  content.Children.Add(note);
  foreach(var entry in SavedStyles(C)){
   var row=Child(content,new DockPanel{Margin=new Thickness(0,2,0,2)});
   string name=Profile.Get(entry,"name");
   var remove=ActionButton(row,"Удалить",()=>{
    if(MessageBox.Show(settings,"Удалить профиль «"+name+"»?","VeloraBar",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
    C.data["appearanceProfiles"]=SavedStyles(C).Where(x=>x!=entry).ToArray();RefreshPage();
   });
   DockPanel.SetDock(remove,Dock.Right);
   var replace=ActionButton(row,"Перезаписать",()=>{
    if(MessageBox.Show(settings,"Сохранить текущий вид вместо «"+name+"»?","VeloraBar",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes){
     StoreStyle(C,name,entry);RefreshPage();
    }
   });
   DockPanel.SetDock(replace,Dock.Right);
   var apply=ActionButton(row,name,()=>{UseStyle(C,entry);ThemeChanged();});
   apply.Content=new TextBlock{Text=name,TextTrimming=TextTrimming.CharacterEllipsis};
   apply.HorizontalContentAlignment=HorizontalAlignment.Left;apply.ToolTip="Применить профиль «"+name+"»";
   apply.Background=Paint(Accent,.24);
  }
 }
}
