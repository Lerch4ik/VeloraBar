using System;
using System.IO;
using System.Runtime.InteropServices;

internal sealed partial class Aura {
 // Two pairs of pulses with a pause in between. Apply gain to the PCM, never
 // to the Windows output device, system sounds session or other applications.
 static class TimerSound {
  internal static readonly string[] Names={"Капли","Стекло","Импульс"};
  internal const int Milliseconds=2480;
  const int Rate=22050;
  internal static byte[] Render(int tone,int volume){
   int count=Rate*Milliseconds/1000;
   double gain=.52*Math.Max(0,Math.Min(100,volume))/100;
   using(var stream=new MemoryStream(44+count*2))
   using(var w=new BinaryWriter(stream)){
    w.Write(0x46464952);w.Write(36+count*2);w.Write(0x45564157); // RIFF, WAVE
    w.Write(0x20746d66);w.Write(16);w.Write((short)1);w.Write((short)1);
    w.Write(Rate);w.Write(Rate*2);w.Write((short)2);w.Write((short)16);
    w.Write(0x61746164);w.Write(count*2);
    int gap=Rate*320/1000;
    var pulse=new short[Rate*880/1000];
    for(int i=0;i<pulse.Length;i++)
     pulse[i]=(short)Math.Round(Pulse(i/(double)Rate,tone)*gain*short.MaxValue);
    for(int i=0;i<count;i++){
     int j=i%(count/2);
     int sample=j<pulse.Length?pulse[j]:0;
     if(j>=gap&&j-gap<pulse.Length)sample+=pulse[j-gap];
     w.Write((short)sample);
    }
    return stream.ToArray();
   }
  }
  static double Pulse(double t,int tone){
   double length=tone==1?.88:tone==2?.21:.31;
   if(t<0||t>=length)return 0;
   double angle=2*Math.PI*t;
   double edge=Math.Min(1,Math.Min(t/.014,(length-t)/.034));
   double window=.5-.5*Math.Cos(Math.PI*edge);
   if(tone==1){
    // Soft struck glass with short, inharmonic upper partials.
    return window*(.74*Math.Sin(angle*912)*Math.Exp(-5*t)+
     .19*Math.Sin(angle*2153)*Math.Exp(-12*t)+.07*Math.Sin(angle*3371)*Math.Exp(-22*t));
   }
   if(tone==2)return window*.68*Math.Sin(angle*526)*Math.Exp(-2*t);
   // Rounded rising chirp; the initial pitch change settles in 60 ms.
   double phase=angle*735-2*Math.PI*245*.03*(1-Math.Exp(-t/.03));
   return window*Math.Exp(-9*t)*(.89*Math.Sin(phase)+.11*Math.Sin(phase*2));
  }
 }

 // Async PlaySound reads the memory until playback stops. Pin one buffer for
 // that lifetime and replace it on the UI thread, including during previews.
 [DllImport("winmm.dll",EntryPoint="PlaySoundW")]
 static extern bool PlayTimerWave(IntPtr data,IntPtr module,uint flags);
 GCHandle timerWave;
 bool previewingTimer;
 Action timerPlaybackChanged;
 void StopTimerSound(){
  if(!timerWave.IsAllocated)return;
  PlayTimerWave(IntPtr.Zero,IntPtr.Zero,0);
  timerWave.Free();
  previewingTimer=false;
  if(timerPlaybackChanged!=null)timerPlaybackChanged();
 }
 void RingTimer(){PlayTimerSound(false);}
 bool PlayTimerSound(bool preview){
  StopTimerSound();
  if(ending||checking||agenda.Silent||agenda.TimerVolume==0)return false;
  try{
   var bytes=TimerSound.Render(agenda.TimerTone,agenda.TimerVolume);
   timerWave=GCHandle.Alloc(bytes,GCHandleType.Pinned);
   const uint asyncMemoryNoDefault=1|2|4; // SND_ASYNC | SND_MEMORY | SND_NODEFAULT
   if(!PlayTimerWave(timerWave.AddrOfPinnedObject(),IntPtr.Zero,asyncMemoryNoDefault)){
    StopTimerSound();return false;
   }
   previewingTimer=preview;
   Defer("Конец сигнала таймера",TimerSound.Milliseconds+150,StopTimerSound,true);
   if(timerPlaybackChanged!=null)timerPlaybackChanged();
   return true;
  }catch(Exception ex){StopTimerSound();Log(ex);return false;}
 }
}
