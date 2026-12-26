using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Text.RegularExpressions;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Windows.Media.Control;

internal sealed partial class Aura {
 static readonly SemaphoreSlim callGate=new SemaphoreSlim(1);
 static readonly HashSet<string> clients=new HashSet<string>("ms-teams|Teams|Zoom|CptHost|Telegram|WhatsApp|WhatsApp.Root|Viber|Signal|Slack|Webex|CiscoCollabHost|Skype|Element|Guilded|TeamSpeak|ts3client_win64|Mumble|VK Calls|MAX|Messenger|GoogleMeet|Jitsi Meet|WeChat|LINE".Split('|'),StringComparer.OrdinalIgnoreCase);
 static string CallKey(string caption){
  var label=Regex.Replace(caption??"",@"\s*\((?:Alt|Ctrl|Shift)[^)]*\)\s*$","").Trim().ToLowerInvariant();
  if(Regex.IsMatch(label,@"^(unmute( my audio| microphone)?|включить (микрофон|мой микрофон))$"))return "MicOff";
  if(Regex.IsMatch(label,@"^(mute( my audio| microphone)?|выключить микрофон|отключить микрофон)$"))return "Mic";
  if(Regex.IsMatch(label,@"^(start video|turn (on camera|camera on)|включить (камеру|видео)|начать видео)$"))return "CamOff";
  if(Regex.IsMatch(label,@"^(stop video|turn (off camera|camera off)|выключить (видео|камеру)|отключить (видео|камеру)|остановить видео)$"))return "Cam";
  if(Regex.IsMatch(label,@"^(hang up|leave (call|meeting|huddle)|end call|disconnect|выйти из (звонка|встречи|конференции|чата)|завершить (звонок|вызов)|отключиться|покинуть (встречу|конференцию))$"))return "Leave";
  return "";
 }
 static Dictionary<string,string> CallButtons(IntPtr handle,uint owner,string path,string action,string expected,CancellationToken cancel){
  var result=new Dictionary<string,string>();var buttons=new Dictionary<string,AutomationElement>();var seen=new HashSet<string>();
  if(cancel.IsCancellationRequested||owner==0||AuraNative.ProcessId(handle)!=owner||AuraNative.ProcessPath(handle)!=path)return result;
  var root=AutomationElement.FromHandle(handle);if(root==null||root.Current.ProcessId!=owner)return result;
  var query=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button);
  var cache=new CacheRequest();cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.IsEnabledProperty);cache.Add(AutomationElement.IsInvokePatternAvailableProperty);
  AutomationElementCollection items;using(cache.Activate())items=root.FindAll(TreeScope.Descendants,query);
  foreach(AutomationElement el in items){
   if(cancel.IsCancellationRequested)return new Dictionary<string,string>();
   if(!el.Cached.IsEnabled||!(bool)el.GetCachedPropertyValue(AutomationElement.IsInvokePatternAvailableProperty))continue;
   string label=el.Cached.Name,key=CallKey(label).Replace("Off","");
   if(key=="")continue;
   if(!seen.Add(key)){result.Remove(key);continue;}
   buttons[key]=el;result[key]=label;
  }
  if(!result.ContainsKey("Leave")||(!result.ContainsKey("Mic")&&!result.ContainsKey("Cam")))result.Clear();
  if(action!=null&&result.ContainsKey(action)&&result[action]==expected){
   var target=buttons[action];var invoke=(InvokePattern)target.GetCurrentPattern(InvokePattern.Pattern);
   if(target.Current.IsEnabled&&target.Current.Name==expected&&target.Current.ProcessId==owner&&AuraNative.ProcessId(handle)==owner&&AuraNative.ProcessPath(handle)==path&&!cancel.IsCancellationRequested)invoke.Invoke();
  }
  return result;
 }
 async void Calls(UniformGrid panel,Window host,IntPtr h,uint pid,string path,string action=null,string expected=null){
  if(!callGate.Wait(0))return;
  var cancel=new CancellationTokenSource(1700);
  EventHandler close=(s,e)=>cancel.Cancel();host.Closed+=close;
  bool again=false;
  try{
   var result=await Task.Run(()=>CallButtons(h,pid,path,action,expected,cancel.Token));
   if(host!=card||cancel.IsCancellationRequested)return;
   if(action!=null){again=true;return;}
   panel.Children.Clear();
   foreach(var pair in result){
    string id=pair.Key,name=pair.Value;
    var b=ActionButton(panel,id=="Mic"?"Микрофон":id=="Cam"?"Камера":"Выйти",()=>Calls(panel,host,h,pid,path,id,name));
    b.ToolTip=name;b.Padding=new Thickness(4);b.FontSize=13;
    if(id=="Leave"||CallKey(name).EndsWith("Off"))b.Foreground=Brushes.LightCoral;
   }
  }catch(Exception e){Log(e);}
  finally{
   host.Closed-=close;cancel.Dispose();callGate.Release();
   if(again&&host==card)Defer("Звонок",230,()=>{if(host==card)Calls(panel,host,h,pid,path);},true);
  }
 }
 void QuickControls(StackPanel panel,Item item,IntPtr handle,uint owner){
  string name=Path.GetFileNameWithoutExtension(item.path);
  if(clients.Contains(name)){
   Calls(Child(panel,new UniformGrid{Rows=1}),card,handle,owner,item.path);return;
  }
  if(player==null||String.IsNullOrEmpty(name))return;
  try{
   string package=AuraNative.ProcessAppId(owner);
   var sessions=player.GetSessions().Where(s=>{
    string id=s.SourceAppUserModelId;
    return AuraAudio.MediaProcess(id,name,package)||
     (package==""&&name.Equals("Spotify",StringComparison.OrdinalIgnoreCase)&&id!=null&&id.StartsWith("SpotifyAB.SpotifyMusic_",StringComparison.OrdinalIgnoreCase));
   }).ToArray();
   if(sessions.Length!=1)return;
   var media=sessions[0];var state=media.GetPlaybackInfo();var info=state.Controls;
   var tools=Child(panel,new UniformGrid{Rows=1});
   if(info.IsPreviousEnabled)Mini(tools,"\uE892","Предыдущий трек",()=>QuickPlay(media,"back"));
   if(PlayCommand(state)!="")Mini(tools,"\uE768  \uE769","Воспроизведение или пауза",()=>QuickPlay(media,"toggle"));
   if(info.IsNextEnabled)Mini(tools,"\uE893","Следующий трек",()=>QuickPlay(media,"next"));
   foreach(Button control in tools.Children)control.Margin=new Thickness(2,6,2,0);
  }catch{}
 }
 async void QuickPlay(Session media,string action){
  try{
   if(action=="back")await Await(media.TrySkipPreviousAsync());
   if(action=="toggle")await TogglePlayback(media);
   if(action=="next")await Await(media.TrySkipNextAsync());
  }catch(Exception e){Log(e);}
 }
 void CoverLink(Panel panel){
  var form=Child(panel,new StackPanel{Visibility=Visibility.Collapsed});
  var text=Child(form,new TextBox{MaxLength=500,ToolTip="Ссылка на трек Spotify или SoundCloud"});
  string song=mediaId;
  var button=ActionButton(panel,"Обложка по ссылке",()=>{});
  button.Click+=async delegate{
   if(form.Visibility!=Visibility.Visible){form.Visibility=Visibility.Visible;text.Focus();button.Content="Найти в Spotify или SoundCloud";return;}
   string url=text.Text.Trim().Split('?','#')[0];
   bool spotify=Regex.IsMatch(url,@"^https://open\.spotify\.com/track/[a-zA-Z0-9]{22}$");
   if(!spotify&&!Regex.IsMatch(url,@"^https://soundcloud\.com/[a-zA-Z0-9_-]+/[a-zA-Z0-9_-]+$")){button.Content="Вставь ссылку на трек";return;}
   button.IsEnabled=false;
   try{
    string endpoint=spotify?"https://open.spotify.com/oembed?url=":"https://soundcloud.com/oembed?format=json&url=";
    var row=await JsonGet(endpoint+Uri.EscapeDataString(url));
    var image=new Uri(Profile.Get(row,"thumbnail_url"));
    if(image.Scheme!="https"||!(image.Host.EndsWith(".scdn.co")||image.Host.EndsWith(".sndcdn.com")||image.Host.EndsWith(".spotifycdn.com")))throw new InvalidDataException();
    var bytes=await http.Value.GetByteArrayAsync(image);
    var pic=await Task.Run(()=>Decode(bytes,136));
    if(song!=mediaId||ending)return;
    art=pic;gradient=Gradient(pic);RefreshSong();button.Content="Обложка применена";form.Visibility=Visibility.Collapsed;
   }catch{button.Content="Не удалось загрузить. Повторить";}finally{button.IsEnabled=true;}
  };
 }
}
