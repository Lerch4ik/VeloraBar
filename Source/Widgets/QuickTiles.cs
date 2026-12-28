using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

internal sealed partial class Aura {
 static readonly string[] quickIds={"wifi","bluetooth","flight","saver","brightness","rate","night"};
 static readonly string[] quickNames={"Wi-Fi","Bluetooth","Режим полёта","Энергосбережение","Яркость","Частота экрана","Ночной свет"};
 static readonly string[] quickGlyphs={"\uE701","\uE702","\uE709","\uEBA4","\uE706","\uE7F4","\uE708"};
 sealed class QuickLayout {
  internal const string Default="wifi,bluetooth,flight,saver";
  internal readonly List<int> order=new List<int>();
  internal readonly HashSet<int> wide=new HashSet<int>();
  internal QuickLayout(string text){
   foreach(var entry in (text??"").Split(',')){
    bool large=entry.StartsWith("+",StringComparison.Ordinal);
    int id=Array.IndexOf(quickIds,large?entry.Substring(1):entry);
    if(id<0||order.Contains(id))continue;
    order.Add(id);
    if(large)wide.Add(id);
   }
   if(order.Count==0)order.AddRange(new[]{0,1,2,3});
  }
  internal string Save(){return String.Join(",",order.Select(i=>(wide.Contains(i)?"+":"")+quickIds[i]));}
  internal void Arrange(Grid grid,Grid[] cells){
   grid.Children.Clear();grid.RowDefinitions.Clear();
   int row=-1,column=0;
   foreach(int id in order){
    int span=wide.Contains(id)?2:1;
    if(row<0||column+span>2){
     grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
     row++;column=0;
    }
    var cell=cells[id];
    Grid.SetRow(cell,row);Grid.SetColumn(cell,column);Grid.SetColumnSpan(cell,span);
    grid.Children.Add(cell);column+=span;
   }
  }
 }
 void EditQuickTiles(StackPanel page,QuickLayout current,Action<QuickLayout> apply){
  var draftTiles=new QuickLayout(current.Save());
  Action draw=null;
  draw=()=>{
   page.Children.Clear();
   Single(page,"На панели",13,true).Margin=new Thickness(5,2,0,6);
   foreach(int id in draftTiles.order){
    int index=draftTiles.order.IndexOf(id);
    bool wide=draftTiles.wide.Contains(id);
    var row=new DockPanel{Margin=new Thickness(9,7,5,7)};
    Child(page,new Border{CornerRadius=new CornerRadius(10),Margin=new Thickness(2,2,2,2),Background=Paint("#FFFFFF",.055),Child=row});
    Child(row,Glyph(quickGlyphs[id],15)).Margin=new Thickness(2,0,8,0);
    var hide=Mini(row,"\uE738","Скрыть · "+quickNames[id],()=>{draftTiles.order.Remove(id);draftTiles.wide.Remove(id);draw();});
    hide.IsEnabled=draftTiles.order.Count>1;
    var size=Mini(row,wide?"\uE73F":"\uE740",(wide?"В половину ряда":"Во весь ряд")+" · "+quickNames[id],()=>{
     if(wide)draftTiles.wide.Remove(id);else draftTiles.wide.Add(id);draw();
    });
    size.FontFamily=new System.Windows.Media.FontFamily("Segoe UI");size.FontSize=12;
    size.Content=wide?"1×2":"1×1";size.Width=42;size.Foreground=Paint(Accent);
    var down=Mini(row,"\uE70D","Ниже · "+quickNames[id],()=>{draftTiles.order.Remove(id);draftTiles.order.Insert(index+1,id);draw();});
    var up=Mini(row,"\uE70E","Выше · "+quickNames[id],()=>{draftTiles.order.Remove(id);draftTiles.order.Insert(index-1,id);draw();});
    hide.Width=up.Width=down.Width=29;
    up.IsEnabled=index!=0;down.IsEnabled=index!=draftTiles.order.Count-1;
    foreach(var b in new[]{hide,size,down,up})DockPanel.SetDock(b,Dock.Right);
    Single(row,quickNames[id],13,true);
   }
   if(draftTiles.order.Count<quickIds.Length){
    Single(page,"Добавить",13,true).Margin=new Thickness(5,10,0,5);
    var hidden=Child(page,new WrapPanel());
    foreach(int id in Enumerable.Range(0,quickIds.Length).Except(draftTiles.order)){
     var add=ActionButton(hidden,"＋  "+quickNames[id],()=>{draftTiles.order.Add(id);draw();});
     add.Padding=new Thickness(9,4,9,4);add.FontSize=12;
    }
   }
   var footer=Child(page,new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,10,0,0)});
   ActionButton(footer,"По умолчанию",()=>{draftTiles=new QuickLayout(QuickLayout.Default);draw();});
   var save=ActionButton(footer,"Применить",()=>apply(draftTiles));
   save.Background=Paint(Accent);save.Foreground=Paint("#131622");
  };
  draw();
 }
}
