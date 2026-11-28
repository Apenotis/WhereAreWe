using System;using System.Diagnostics;using System.Runtime.CompilerServices;using System.Runtime.InteropServices;using WhereAreWe;
namespace WhereAreWe.Extended {public static partial class ScummVmBridge {
 [DllImport("kernel32.dll",EntryPoint="OpenThread")]static extern IntPtr ShopOpenThread(uint access,bool inherit,uint id);
 [DllImport("kernel32.dll",EntryPoint="CloseHandle")]static extern bool ShopCloseThread(IntPtr handle);
 [DllImport("kernel32.dll",EntryPoint="SuspendThread")]static extern uint ShopSuspendThread(IntPtr handle);
 [DllImport("kernel32.dll",EntryPoint="ResumeThread")]static extern uint ShopResumeThread(IntPtr handle);
 [DllImport("kernel32.dll",EntryPoint="GetThreadContext")]static extern bool ShopGetThreadContext(IntPtr handle,IntPtr context);
 [DllImport("kernel32.dll")]static extern uint GetProcessIdOfThread(IntPtr thread);
 [DllImport("kernel32.dll",CharSet=CharSet.Ansi,EntryPoint="LoadLibraryA")]static extern IntPtr ShopLoadLibrary(string name);
 [DllImport("kernel32.dll",CharSet=CharSet.Ansi,EntryPoint="GetProcAddress")]static extern IntPtr ShopGetProcAddress(IntPtr library,string name);
 [DllImport("dbghelp.dll",CharSet=CharSet.Ansi)]static extern bool SymInitialize(IntPtr process,string path,bool invade);
 [DllImport("dbghelp.dll")]static extern bool SymCleanup(IntPtr process);
 delegate bool ShopStackRead(IntPtr process,ulong address,IntPtr buffer,uint size,out uint read);
 [DllImport("dbghelp.dll")]static extern bool StackWalk64(uint machine,IntPtr process,IntPtr thread,IntPtr frame,IntPtr context,ShopStackRead read,IntPtr table,IntPtr module,IntPtr translate);
 static readonly object ShopSymbolsLock=new object();
 static readonly IntPtr ShopSymbolsLibrary=ShopLoadLibrary("dbghelp.dll");
 sealed class ShopCategoryCache {public State State;public long Dialog,Customer,Generation,Stamp;public byte[] Buttons;public int Category=-1;}
 static readonly ConditionalWeakTable<object,ShopCategoryCache> ShopCategoryCaches=new ConditionalWeakTable<object,ShopCategoryCache>();
 static int ClassifyShopFrame(long pc,long frameDialog,long dialog,ulong category,ulong mode,string action){
  int expected=action=="Buy"?1:action=="Sell"?2:action=="Identify"?10:action=="Repair"?9:-1;
  return (pc==0x24b8e35||pc==0x24b8e41)&&dialog>0&&frameDialog==dialog&&category<4&&expected>=0&&mode==(ulong)expected?(int)category:-1;
 }
 static Subscreen ShopCategoryScreen(int category){switch(category){case 0:return Subscreen.Weapons;case 1:return Subscreen.Armor;case 2:return Subscreen.Accessories;case 3:return Subscreen.Miscellaneous;default:return Subscreen.InventoryMain;}}
 static int ReadShopRegisterCategory(object hacker,State state,long dialog,string action){
  var process=(Process)Field("m_processGame").GetValue(hacker);if(!Supported(process))return -1;
  process.Refresh();uint owner;uint tid=GetWindowThreadProcessId(process.MainWindowHandle,out owner);
  if(tid==0||owner!=(uint)process.Id||ShopSymbolsLibrary==IntPtr.Zero)return -1;
  IntPtr table=ShopGetProcAddress(ShopSymbolsLibrary,"SymFunctionTableAccess64"),module=ShopGetProcAddress(ShopSymbolsLibrary,"SymGetModuleBase64");
  if(table==IntPtr.Zero||module==IntPtr.Zero)return -1;
  long image=process.MainModule.BaseAddress.ToInt64();
  lock(ShopSymbolsLock){
   // Resolve modules before stopping the target. Empty search path; no PDBs,
   // debug attachment, injected code or changes to target register values.
   if(!SymInitialize(state.Handle,"",true))return -1;
   IntPtr thread=IntPtr.Zero,allocation=IntPtr.Zero,frame=IntPtr.Zero;
   try{
    thread=ShopOpenThread(0x4a,false,tid);if(thread==IntPtr.Zero||GetProcessIdOfThread(thread)!=(uint)process.Id)return -1;
    allocation=Marshal.AllocHGlobal(0x4e0);var context=new IntPtr((allocation.ToInt64()+15)&~15L);frame=Marshal.AllocHGlobal(1024);
    Marshal.Copy(new byte[0x4d0],0,context,0x4d0);Marshal.Copy(new byte[1024],0,frame,1024);Marshal.WriteInt32(context,48,0x100003);
    byte[] stackBytes=null;long stack=0,end=0;
    uint previous=ShopSuspendThread(thread);if(previous==uint.MaxValue)return -1;
    try{
     // Only context/stack capture while stopped. Symbol walking happens after
     // ResumeThread, so slow module handling cannot prolong the target pause.
     if(previous!=0||!ShopGetThreadContext(thread,context))return -1;
     stack=Marshal.ReadInt64(context,152);ShopMemoryRegion region;
     if(VirtualQueryEx(state.Handle,new IntPtr(stack),out region,new UIntPtr((uint)Marshal.SizeOf(typeof(ShopMemoryRegion))))==UIntPtr.Zero||region.State!=0x1000||(region.Protect&0x101)!=0)return -1;
     end=region.Base.ToInt64()+(long)region.Size.ToUInt64();
     if(stack<=0||end<=stack||end-stack>1048576)return -1;
     stackBytes=new byte[(int)(end-stack)];if(!Read(state.Handle,stack,stackBytes))return -1;
    }finally{ShopResumeThread(thread);}
    foreach(int offset in new[]{0,32,48})Marshal.WriteInt32(frame,offset+12,3);
    Marshal.WriteInt64(frame,0,Marshal.ReadInt64(context,248));Marshal.WriteInt64(frame,32,Marshal.ReadInt64(context,160));Marshal.WriteInt64(frame,48,stack);
    ShopStackRead reader=delegate(IntPtr ignored,ulong address,IntPtr buffer,uint size,out uint done){
     done=0;if(size==0||size>1048576||address>long.MaxValue||address+size<address)return false;
     long at=(long)address;
     if(at>=stack&&at<end){if(size>end-at)return false;Marshal.Copy(stackBytes,(int)(at-stack),buffer,(int)size);done=size;return true;}
     // Unwind metadata must come from a committed image, never a live private
     // stack/heap frame left behind after our captured stack region.
     ShopMemoryRegion imageRegion;
     if(VirtualQueryEx(state.Handle,new IntPtr(at),out imageRegion,new UIntPtr((uint)Marshal.SizeOf(typeof(ShopMemoryRegion))))==UIntPtr.Zero||imageRegion.State!=0x1000||imageRegion.Type!=0x1000000||(imageRegion.Protect&0x101)!=0)return false;
     var bytes=new byte[(int)size];if(!Read(state.Handle,at,bytes))return false;Marshal.Copy(bytes,0,buffer,bytes.Length);done=size;return true;
    };
    long last=0;var time=Stopwatch.StartNew();
    for(int i=0;i<48&&time.ElapsedMilliseconds<25;i++){
     if(!StackWalk64(0x8664,state.Handle,thread,frame,context,reader,table,module,IntPtr.Zero))return -1;
     long pc=Marshal.ReadInt64(frame,0),sp=Marshal.ReadInt64(frame,48);
     if(sp<stack||sp>=end||i>0&&sp<=last||pc!=Marshal.ReadInt64(context,248))return -1;last=sp;
     if(pc>=image+0x24b7a70&&pc<image+0x24b9a00)return ClassifyShopFrame(pc-image,Marshal.ReadInt64(context,224),dialog,unchecked((ulong)Marshal.ReadInt64(context,232)),unchecked((ulong)Marshal.ReadInt64(context,240)),action);
    }
    return -1;
   }finally{if(frame!=IntPtr.Zero)Marshal.FreeHGlobal(frame);if(allocation!=IntPtr.Zero)Marshal.FreeHGlobal(allocation);if(thread!=IntPtr.Zero)ShopCloseThread(thread);SymCleanup(state.Handle);}
  }
 }
 public static int NativeShopCategory(object hacker){
  if(!IsScumm(hacker))return -1;var state=Current(hacker);var ui=ReadNativeUiSelection(hacker);if(state==null||ui==null||ui.LocationAction!=1||!ui.Inventory||ui.InputActive||CurrentShopBytes(hacker,state)==null)return -1;
  var search=ShopSearches.GetValue(hacker,delegate(object key){return new ShopSearch();});
  lock(search){
   var process=(Process)Field("m_processGame").GetValue(hacker);long vtable=process.MainModule.BaseAddress.ToInt64()+0x69cfe10;byte[] before;long customer;
   if(!ReadStableShopButtons(hacker,state,search.Dialog,vtable,out before,out customer))return -1;
   string action=ClassifyShopButtons(before);if(action==null)return -1;
   var cache=ShopCategoryCaches.GetValue(hacker,delegate(object key){return new ShopCategoryCache();});long now=Stopwatch.GetTimestamp();
   if(cache.Category>=0&&cache.Category<4&&SameReadContext(state,cache.State,true)&&cache.Dialog==search.Dialog&&cache.Customer==customer&&cache.Generation==search.Generation&&SameBytes(before,cache.Buttons)&&now>=cache.Stamp&&(now-cache.Stamp)/(double)Stopwatch.Frequency<0.5)return cache.Category;
   cache.Category=-1;
   int category;
   try{category=ReadShopRegisterCategory(hacker,state,search.Dialog,action);}catch(System.ComponentModel.Win32Exception){return -1;}catch(InvalidOperationException){return -1;}catch(DllNotFoundException){return -1;}catch(EntryPointNotFoundException){return -1;}
   byte[] after;long finalCustomer;
   if(category<0||!ReadStableShopButtons(hacker,state,search.Dialog,vtable,out after,out finalCustomer)||customer!=finalCustomer||!SameBytes(before,after)||!SameShopUi(ui,ReadNativeUiSelection(hacker))||!SameReadContext(state,Current(hacker),true))return -1;
   cache.State=state;cache.Dialog=search.Dialog;cache.Customer=customer;cache.Generation=search.Generation;cache.Buttons=before;cache.Stamp=Stopwatch.GetTimestamp();cache.Category=category;return category;
  }
 }
 public static object ApplyNativeShopScreen(object value,object hacker){
  var shops=value as Shops;if(shops==null||!IsScumm(hacker))return value;
  shops.Screen=ShopCategoryScreen(NativeShopCategory(hacker));return value;
 }
}}
