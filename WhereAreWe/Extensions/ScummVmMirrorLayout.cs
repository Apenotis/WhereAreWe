using System;using System.Collections.Generic;using System.Diagnostics;using System.Runtime.InteropServices;
namespace WhereAreWe.Extended {
 internal sealed class MirrorLayoutPlatform {
  internal Func<IntPtr[]> Loaded;internal Func<IntPtr> Current,LoadUs;internal Func<IntPtr,bool> Change,Unload;
  internal Func<bool> CanLoad,CallerUnchanged,RestoreCaller;
 }
 internal sealed class MirrorLayoutLease:IDisposable {
  readonly MirrorLayoutPlatform io;readonly IntPtr original;readonly IntPtr[] before;IntPtr added;bool restored;
  internal IntPtr Layout {get;private set;}internal bool Ready {get;private set;}
  internal MirrorLayoutLease(MirrorLayoutPlatform platform,Func<IntPtr,bool> canType){
   io=platform;original=io.Current();before=io.Loaded();Layout=original;
   try{if(original==IntPtr.Zero||before==null)return;if(canType(original)){Ready=true;return;}
    IntPtr chosen=IntPtr.Zero;foreach(var value in before)if(unchecked((uint)value.ToInt64())==0x04090409)chosen=value;
    if(chosen==IntPtr.Zero){if(!io.CanLoad())return;chosen=io.LoadUs();if(chosen!=IntPtr.Zero&&Array.IndexOf(before,chosen)<0)added=chosen;}
    if(chosen==IntPtr.Zero||unchecked((uint)chosen.ToInt64())!=0x04090409||!io.CallerUnchanged()||!canType(chosen))return;
    if(!io.Change(chosen)||io.Current()!=chosen)return;Layout=chosen;Ready=true;
   }finally{if(!Ready)Restore();}
  }
  internal bool Restore(){
   if(restored)return true;bool ok=true;
   try{if(original!=IntPtr.Zero&&io.Current()!=original)ok=io.Change(original)&&io.Current()==original;
    if(!io.CallerUnchanged())ok=io.RestoreCaller()&&ok;
    if(ok&&added!=IntPtr.Zero){ok=io.Unload(added);if(ok)added=IntPtr.Zero;}
    var after=io.Loaded();if(after==null||before==null||after.Length!=before.Length)ok=false;else foreach(var value in before)if(Array.IndexOf(after,value)<0)ok=false;
    restored=ok&&io.Current()==original&&io.CallerUnchanged();return restored;
   }catch{return false;}
  }
  public void Dispose(){Restore();}
 }
 public static partial class ScummVmBridge {
  [DllImport("user32.dll")]static extern int GetKeyboardLayoutList(int count,IntPtr[] values);
  [DllImport("user32.dll",EntryPoint="LoadKeyboardLayoutW",CharSet=CharSet.Unicode)]static extern IntPtr MirrorLoadLayout(string name,uint flags);
  [DllImport("user32.dll",EntryPoint="UnloadKeyboardLayout")]static extern bool MirrorUnloadLayout(IntPtr layout);
  [DllImport("user32.dll",EntryPoint="ActivateKeyboardLayout")]static extern IntPtr MirrorActivateLayout(IntPtr layout,uint flags);
  [DllImport("kernel32.dll",EntryPoint="GetCurrentThreadId")]static extern uint MirrorCurrentThread();
  [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",SetLastError=true)]static extern IntPtr MirrorLayoutMessage(IntPtr window,uint message,IntPtr wparam,IntPtr lparam,uint flags,uint timeout,out UIntPtr result);
  static IntPtr[] MirrorLoadedLayouts(){int count=GetKeyboardLayoutList(0,null);if(count<1||count>64)return null;var values=new IntPtr[count];return GetKeyboardLayoutList(count,values)==count?values:null;}
  static bool MirrorWordPlan(string word,IntPtr layout){if(!MirrorWordAllowed(word)||layout==IntPtr.Zero)return false;foreach(char c in word){short code=MirrorScan(c,layout);if(code==-1||MirrorShortcutCollision(code&255,(code>>8)&255))return false;}return true;}
  static bool MirrorChangeLayout(IntPtr window,uint process,uint thread,IntPtr desired){
   uint owner;if(desired==IntPtr.Zero||GetWindowThreadProcessId(window,out owner)!=thread||owner!=process)return false;
   UIntPtr ignored;if(MirrorLayoutMessage(window,0x50,IntPtr.Zero,desired,2,1000,out ignored)==IntPtr.Zero)return false;
   var time=Stopwatch.StartNew();do{if(GetWindowThreadProcessId(window,out owner)!=thread||owner!=process)return false;if(GetKeyboardLayout(thread)==desired)return true;System.Threading.Thread.Sleep(20);}while(time.ElapsedMilliseconds<500);return false;
  }
  static MirrorLayoutLease AcquireMirrorLayout(Process process,IntPtr window,uint thread,string word){
   int gamePid=process.Id;long gameStart=process.StartTime.ToUniversalTime().Ticks;var originalGame=GetKeyboardLayout(thread);uint worker=MirrorCurrentThread();var originalWorker=GetKeyboardLayout(worker);var callerWindow=MirrorForeground();uint callerOwner;uint callerThread=GetWindowThreadProcessId(callerWindow,out callerOwner);var originalUi=callerThread==0?IntPtr.Zero:GetKeyboardLayout(callerThread);uint ownPid=(uint)Process.GetCurrentProcess().Id;
   Func<bool> gameAlive=delegate{try{uint owner;if(GetWindowThreadProcessId(window,out owner)!=thread||owner!=(uint)gamePid)return false;using(var alive=Process.GetProcessById(gamePid))return !alive.HasExited&&alive.StartTime.ToUniversalTime().Ticks==gameStart;}catch(InvalidOperationException){return false;}catch(ArgumentException){return false;}};
   Func<bool> callerUiAlive=delegate{uint owner;return callerThread!=0&&GetWindowThreadProcessId(callerWindow,out owner)==callerThread&&owner==callerOwner;};
   var io=new MirrorLayoutPlatform{
    Loaded=MirrorLoadedLayouts,Current=delegate{return gameAlive()?GetKeyboardLayout(thread):originalGame;},
    CanLoad=delegate{uint owner;return callerOwner==ownPid&&callerWindow==MirrorForeground()&&GetWindowThreadProcessId(callerWindow,out owner)==callerThread&&owner==ownPid&&originalWorker==originalUi;},
    LoadUs=delegate{return MirrorLoadLayout("00000409",0x80);},Unload=MirrorUnloadLayout,
    Change=delegate(IntPtr layout){if(!gameAlive())return true;if(layout!=originalGame){MirrorFocus(window);System.Threading.Thread.Sleep(80);if(MirrorForeground()!=window)return false;}return MirrorChangeLayout(window,(uint)gamePid,thread,layout);},
    CallerUnchanged=delegate{return GetKeyboardLayout(worker)==originalWorker&&(!callerUiAlive()||GetKeyboardLayout(callerThread)==originalUi);},
    RestoreCaller=delegate{bool ok=true;if(callerUiAlive()&&GetKeyboardLayout(callerThread)!=originalUi)ok=MirrorChangeLayout(callerWindow,callerOwner,callerThread,originalUi);if(GetKeyboardLayout(worker)!=originalWorker)ok=MirrorActivateLayout(originalWorker,0)!=IntPtr.Zero&&ok;return ok;}
   };
   return new MirrorLayoutLease(io,delegate(IntPtr layout){return MirrorWordPlan(word,layout);});
  }
 }
}
