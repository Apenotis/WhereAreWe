using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace WhereAreWe.Extended {
public static partial class ScummVmBridge {
 static bool WriteNativeCreationDraft(int isolatedPid, byte[] expected, byte[] desired){
  if(!WritesEnabled()||!WhereAreWe.Global.Cheats)return false;
  int phase,pid;
  if(FindNativeStartup(out phase,out pid)!=1||phase!=3||pid!=isolatedPid)return false;
  var original=EncodeNativeCreationRoll(expected);
  var replacement=EncodeNativeCreationRoll(desired);
  if(original==null||replacement==null||SameBytes(original,replacement))return false;
  using(var process=Process.GetProcessById(isolatedPid)){
   if(!process.ProcessName.Equals("scummvm",StringComparison.OrdinalIgnoreCase)||!Supported(process))return false;
   var handle=OpenProcess(0x438,false,(uint)isolatedPid);
   if(handle==IntPtr.Zero)return false;
   IntPtr thread=IntPtr.Zero,buffer=IntPtr.Zero;
   try{
    var initial=ReadNativeStartup(process,handle);
    if(!NativeCreationRollAvailable(initial))return false;
    long image=process.MainModule.BaseAddress.ToInt64(), frameSp=0;
    const long returnRva=0x24ecba0;
    long dialog=ReadNativeWindowFrame(process,handle,returnRva,(context,sp,stack,end)=>{
     if(sp<stack+40||sp>end)return 0;
     frameSp=sp;
     return Marshal.ReadInt64(context,216);
    });
    if(dialog<=0)return false;
    process.Refresh();
    IntPtr window=process.MainWindowHandle;
    uint owner;
    uint tid=GetWindowThreadProcessId(window,out owner);
    if(owner!=(uint)isolatedPid||tid==0)return false;
    thread=ShopOpenThread(0x4a,false,tid);
    if(thread==IntPtr.Zero||GetProcessIdOfThread(thread)!=owner)return false;
    buffer=Marshal.AllocHGlobal(0x4e0);
    var stoppedContext=new IntPtr((buffer.ToInt64()+15)&~15L);
    Marshal.Copy(new byte[0x4d0],0,stoppedContext,0x4d0);
    Marshal.WriteInt32(stoppedContext,48,0x100003);
    var change=new Change(dialog+0x130,replacement);
    var bytes=new byte[original.Length];
    uint previous=ShopSuspendThread(thread);
    if(previous==uint.MaxValue)return false;
    try{
     if(previous!=0||!ShopGetThreadContext(thread,stoppedContext))return false;
     long rsp=Marshal.ReadInt64(stoppedContext,152);
     ShopMemoryRegion savedStack,currentStack;
     if(rsp<=0||rsp>frameSp-40||
        VirtualQueryEx(handle,new IntPtr(frameSp-40),out savedStack,new UIntPtr((uint)Marshal.SizeOf(typeof(ShopMemoryRegion))))==UIntPtr.Zero||
        VirtualQueryEx(handle,new IntPtr(rsp),out currentStack,new UIntPtr((uint)Marshal.SizeOf(typeof(ShopMemoryRegion))))==UIntPtr.Zero||
        savedStack.Base!=currentStack.Base||
        Pointer(handle,frameSp-8)!=image+returnRva||Pointer(handle,frameSp-40)!=dialog)
      return false;
     var current=ReadNativeStartup(process,handle);
     if(!NativeCreationRollAvailable(current)||current.Engine!=initial.Engine||current.Party!=initial.Party||
        current.Mode!=initial.Mode||current.WindowMask!=initial.WindowMask||
        Pointer(handle,dialog)!=image+NativeCreationVtable||Pointer(handle,dialog+8)!=current.Engine||
        !Read(handle,change.Address,bytes)||!SameBytes(bytes,original))return false;
     bool applied=false;
     try{
      applied=Put(handle,change,replacement)&&Read(handle,change.Address,bytes)&&SameBytes(bytes,replacement);
      return applied;
     }finally{
      if(!applied&&(!Put(handle,change,original)||!Read(handle,change.Address,bytes)||!SameBytes(bytes,original)))
       throw new InvalidOperationException("Could not restore the original creation draft.");
     }
    }finally{ShopResumeThread(thread);}
   }finally{
    if(buffer!=IntPtr.Zero)Marshal.FreeHGlobal(buffer);
    if(thread!=IntPtr.Zero)ShopCloseThread(thread);
    CloseHandle(handle);
   }
  }
 }
}}

