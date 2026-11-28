using System;using System.Diagnostics;using System.Collections.Generic;using System.Runtime.InteropServices;using System.Windows.Forms;
namespace WhereAreWe.Extended {public static partial class ScummVmBridge {
 // Exact inspected WorldOfXeenEngine vtable, observed before any party load.
 const long NativeStartupVtable=0x69d00c0;
 const long NativeCreationVtable=0x69d0a50;
 sealed class NativeStartupSnapshot {public int Mode,GameMode,Count,Map,Phase,Pause,LoadSlot;public ulong WindowMask;public long Engine,Party,Windows,WindowArray,Characters;}
 static bool NativeStartupPlayMode(int mode){switch(mode){case -1:case 1:case 2:case 3:case 4:case 5:case 6:case 7:case 8:case 9:case 10:case 12:case 13:case 17:case 86:return true;default:return false;}}
 static int ClassifyNativeStartup(int mode,int gameMode,int count,long characters,int map,bool playable){
  if(count<0||count>8||characters<0||map<0||map>255)return 0;
  if(mode==0&&gameMode==0&&count==0&&characters==0&&map==0&&!playable)return 1;
  if((mode==4||mode==86||mode==5)&&gameMode==0&&map==0&&count>0&&characters>0&&characters%8==0&&!playable)return 3;
  if(mode==1&&gameMode==0&&map==0&&count>0&&characters>0&&characters%8==0&&!playable)return 4;
  return gameMode==0&&NativeStartupPlayMode(mode)&&count>0&&characters>0&&characters%8==0&&map>0&&playable?2:0;
 }
 static NativeStartupSnapshot ReadNativeStartup(Process process,IntPtr handle){
  if(handle==IntPtr.Zero||!Supported(process)||process.MainWindowTitle.IndexOf("World of Xeen",StringComparison.OrdinalIgnoreCase)<0)return null;
  long image=process.MainModule.BaseAddress.ToInt64(),reference=Pointer(handle,image+0x6802c60),engine=Pointer(handle,reference);
  if(engine<=0||Pointer(handle,engine)!=image+NativeStartupVtable)return null;
  long party=Pointer(handle,engine+0xe0),windows=Pointer(handle,engine+0x120);if(party<=0||windows<=0||Pointer(handle,engine+0xd8)<=0)return null;
  var modes=new byte[8];var header=new byte[12];var position=new byte[12];var windowHeader=new byte[16];
  if(!Read(handle,engine+0x128,modes)||!Read(handle,party+0x283c,header)||!Read(handle,party+0x478,position)||!Read(handle,windows,windowHeader)||I(windowHeader,4)!=42)return null;
  long array=BitConverter.ToInt64(windowHeader,8);if(array<=0)return null;var flags=new byte[42*0x148];var flagsAgain=new byte[flags.Length];var pause=new byte[4];var slot=new byte[4];
  if(!Read(handle,array,flags)||!Read(handle,engine+0x70,pause)||!Read(handle,engine+0xa4,slot))return null;ulong mask=0;
  for(int n=0;n<42;n++){byte flag=flags[n*0x148+0x140];if(flag>1)return null;if(flag!=0)mask|=1UL<<n;}
  int mode=I(modes,0),game=I(modes,4),count=I(header,0),map=I(position,8);long characters=BitConverter.ToInt64(header,4);
  bool playable=game==0&&mode!=0&&count>0&&Snapshot(process,handle)!=null;
  var modesAgain=new byte[8];var headerAgain=new byte[12];var positionAgain=new byte[12];var windowsAgain=new byte[16];
  if(!Read(handle,engine+0x128,modesAgain)||!Read(handle,party+0x283c,headerAgain)||!Read(handle,party+0x478,positionAgain)||!Read(handle,windows,windowsAgain)||!SameBytes(modes,modesAgain)||!SameBytes(header,headerAgain)||!SameBytes(position,positionAgain)||!SameBytes(windowHeader,windowsAgain)||Pointer(handle,reference)!=engine||Pointer(handle,engine)!=image+NativeStartupVtable||Pointer(handle,engine+0xe0)!=party||Pointer(handle,engine+0x120)!=windows)return null;
  if(!Read(handle,array,flagsAgain))return null;for(int n=0;n<42;n++)if(flags[n*0x148+0x140]!=flagsAgain[n*0x148+0x140])return null;
  var pauseAgain=new byte[4];var slotAgain=new byte[4];if(!Read(handle,engine+0x70,pauseAgain)||!Read(handle,engine+0xa4,slotAgain)||!SameBytes(pause,pauseAgain)||!SameBytes(slot,slotAgain))return null;
  int phase=ClassifyNativeStartup(mode,game,count,characters,map,playable);if(phase==0)return null;
  return new NativeStartupSnapshot{Mode=mode,GameMode=game,Count=count,Map=map,Characters=characters,Engine=engine,Party=party,Windows=windows,WindowArray=array,Phase=phase,Pause=I(pause,0),LoadSlot=I(slot,0),WindowMask=mask};
 }
 sealed class NativeStartupAttempt {public long Engine,Started;public DateTime First,Last;public int Count;public bool Finished;}
 static readonly Dictionary<int,NativeStartupAttempt> NativeStartupAttempts=new Dictionary<int,NativeStartupAttempt>();
 static bool NativeStartupAdvanceAllowed(int phase,ulong windows,int pause,int slot,int count,double elapsed){return phase==1&&windows==0&&pause==0&&slot==-1&&count>=0&&count<12&&elapsed>=0&&elapsed<15000;}
 static bool NativeStartupOption(){try{var type=typeof(WhereAreWe.MemoryHacker).Assembly.GetType("WhereAreWe.Properties.Settings");return (bool)type.GetProperty("SkipIntroductions").GetValue(type.GetProperty("Default").GetValue(null,null),null);}catch{return false;}}
 // Only Space: abort an introduction or open the title menu. Never Escape,
 // a menu action, or a save-slot response. Paused ScummVM GUI is excluded.
 public static bool AdvanceNativeStartup(int pid){
  if(pid<=0||!NativeStartupOption())return false;
  lock(NativeStartupAttempts)try{
   int candidates=0;foreach(var candidate in Process.GetProcessesByName("scummvm"))using(candidate){try{if(candidate.MainWindowTitle.IndexOf("World of Xeen",StringComparison.OrdinalIgnoreCase)>=0&&Supported(candidate))candidates++;}catch{}}
   if(candidates!=1)return false;
   using(var process=Process.GetProcessById(pid)){
    if(!process.ProcessName.Equals("scummvm",StringComparison.OrdinalIgnoreCase))return false;
    var handle=OpenProcess(0x410,false,(uint)pid);if(handle==IntPtr.Zero)return false;
    try{
     var state=ReadNativeStartup(process,handle);if(state==null)return false;var now=DateTime.UtcNow;long started=process.StartTime.ToUniversalTime().Ticks;
     NativeStartupAttempt attempt;if(!NativeStartupAttempts.TryGetValue(pid,out attempt)||attempt.Engine!=state.Engine||attempt.Started!=started){attempt=new NativeStartupAttempt{Engine=state.Engine,Started=started,First=now};NativeStartupAttempts[pid]=attempt;}
     if(state.Phase==2||state.WindowMask!=0){attempt.Finished=true;return false;}
     if(attempt.Finished||!NativeStartupAdvanceAllowed(state.Phase,state.WindowMask,state.Pause,state.LoadSlot,attempt.Count,(now-attempt.First).TotalMilliseconds)||(now-attempt.Last).TotalMilliseconds<700)return false;
     process.Refresh();var window=process.MainWindowHandle;uint owner;uint thread=GetWindowThreadProcessId(window,out owner);
     if(window==IntPtr.Zero||thread==0||owner!=(uint)pid)return false;
     var again=ReadNativeStartup(process,handle);if(again==null||again.Engine!=state.Engine||!NativeStartupAdvanceAllowed(again.Phase,again.WindowMask,again.Pause,again.LoadSlot,attempt.Count,(now-attempt.First).TotalMilliseconds))return false;
     uint scan=MapVirtualKeyEx((uint)Keys.Space,4,GetKeyboardLayout(thread)),down=NativeKeyFlags(Keys.Space,scan,false),up=NativeKeyFlags(Keys.Space,scan,true);if(down==0||up==0)return false;
     attempt.Last=now;attempt.Count++;bool pressed=PostNativeKey(window,0x100,new IntPtr((int)Keys.Space),new IntPtr(unchecked((int)down)));bool released=PostNativeKey(window,0x101,new IntPtr((int)Keys.Space),new IntPtr(unchecked((int)up)));return pressed&&released;
    }finally{CloseHandle(handle);}
   }
  }catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}catch(System.ComponentModel.Win32Exception){return false;}
 }
 public static int NativeStartupPhase(int pid){
  if(pid<=0)return 0;try{using(var process=Process.GetProcessById(pid)){
   if(!process.ProcessName.Equals("scummvm",StringComparison.OrdinalIgnoreCase))return 0;
   IntPtr handle=OpenProcess(0x410,false,(uint)pid);if(handle==IntPtr.Zero)return 0;
   try{var state=ReadNativeStartup(process,handle);return state==null?0:state.Phase;}finally{CloseHandle(handle);}
  }}catch(ArgumentException){return 0;}catch(InvalidOperationException){return 0;}catch(System.ComponentModel.Win32Exception){return 0;}
 }
 static string NativeStartupMessage(int candidates,int phase,bool german){
  if(candidates>1)return german?"Mehrere unterstützte World-of-Xeen-Startprozesse gefunden. Die Verbindung ist nicht eindeutig; bitte nur die gewünschte Partie geöffnet lassen.":"Multiple supported World of Xeen startup processes found. The connection is ambiguous; keep only the intended session open.";
  if(candidates!=1)return null;
  if(phase==3)return german?"Der Würfelbildschirm der World-of-Xeen-Charaktererstellung ist geöffnet.":"The World of Xeen character creation screen is open.";
  if(phase==4)return german?"Das Charakterregister von World of Xeen ist geöffnet. WhereAreWe wartet auf die Rückkehr zur Karte.":"The World of Xeen character roster is open. WhereAreWe waits for you to return to the map.";
  if(phase!=1)return null;
  return german?"World of Xeen wurde in ScummVM erkannt.\r\n\r\nDas Spiel befindet sich in der Startphase oder im Hauptmenü; noch keine Gruppe ist geladen. Bitte im Spiel einen Spielstand auswählen. Die normale Karten-/Charakteranbindung beginnt erst mit gültiger Gruppe und Karte. Die Erkennung selbst sendet keine Starttasten. Die optionale Einleitungsautomatik endet am Titelmenü; kein Spielstand wird automatisch ausgewählt.":"World of Xeen was detected in ScummVM.\r\n\r\nThe game is in its startup phase or main menu; no party is loaded. Select a save in the game. Normal map/character attachment requires a valid party and map. No startup keys are sent by recognition itself. Optional intro automation stops at the title menu; no save is selected automatically.";
 }
 public static string DescribeNativeStartup(bool german){
  int phase,pid;
  int candidates=FindNativeStartup(out phase,out pid);
  return DescribeNativeStartup(candidates,phase,pid,german);
 }
 static int FindNativeStartup(out int phase,out int pid)
 {
  int candidates=0;
  phase=0;pid=0;
  foreach(var process in Process.GetProcessesByName("scummvm"))using(process)
  {
   int current=NativeStartupPhase(process.Id);
   // A loaded game is also a competing session, even when the startup
   // status itself has nothing to report for that process.
   if(current==0)continue;
   candidates++;phase=current;pid=process.Id;
  }
  return candidates;
 }
 static string DescribeNativeStartup(int candidates,int phase,int pid,bool german)
 {
  byte[] roll;
  return DescribeNativeCreationSnapshot(candidates,phase,pid,german,out roll);
 }
 static string DescribeNativeCreationSnapshot(int candidates,int phase,int pid,bool german,out byte[] roll)
 {
  roll=null;
  string message=NativeStartupMessage(candidates,phase,german);
  if(candidates!=1||phase!=3)return message;
  roll=NativeCreationRollForProcess(pid);
  if(roll==null)return message+(german?
   "\r\n\r\nDie Würfelwerte sind momentan nicht verfügbar. Schließe gegebenenfalls die Attributauswahl im Spiel und klicke auf „Aktualisieren“.":
   "\r\n\r\nThe rolled attributes are currently unavailable. Finish the attribute selection in the game if it is open, then click Refresh.");
  string format=german
   ?"Kraft: {0}, Intellekt: {1}, Persönlichkeit: {2}, Ausdauer: {3}, Tempo: {4}, Genauigkeit: {5}, Glück: {6}"
   :"Might: {0}, Intellect: {1}, Personality: {2}, Endurance: {3}, Speed: {4}, Accuracy: {5}, Luck: {6}";
  string attributes=String.Format(format,Array.ConvertAll(roll,value=>(object)value));
  return message+"\r\n\r\n"+attributes+"\r\n"+NativeCreationPointSummary(roll,german)+"\r\n\r\n"+NativeCreationClasses(roll,german);
 }
 // Original MM45 chart, indexed by the rolled value from 3 to 18.
 static readonly int[] NativeCreationWeights={1,1,1,1,1,1,1,1,1,1,1,3,6,10,15,21};
 static int? NativeCreationWeightedTotal(byte[] roll)
 {
  if(roll==null||roll.Length!=7)return null;
  int total=0;
  foreach(byte value in roll)
  {
   if(value<3||value>18)return null;
   total+=NativeCreationWeights[value-3];
  }
  return total;
 }
 static byte[] NativeCreationEditPlan(byte[] roll,int attribute,int delta,int? budget)
 {
  if(!budget.HasValue||!NativeCreationWeightedTotal(roll).HasValue||attribute<0||attribute>=roll.Length||
     (delta!=-1&&delta!=1))return null;
  int value=roll[attribute]+delta;
  if(value<3||value>18)return null;
  var edited=(byte[])roll.Clone();
  edited[attribute]=(byte)value;
  return NativeCreationWeightedTotal(edited)<=budget?edited:null;
 }
 static string NativeCreationPointSummary(byte[] roll,bool german)
 {
  int total=0;
  foreach(byte value in roll)total+=value;
  var weighted=NativeCreationWeightedTotal(roll);
  string points=weighted.HasValue?weighted.Value.ToString():german?"– (Wert über 18)":"– (value above 18)";
  return german?"Summe: "+total+" · Gewichtete Punkte: "+points:
   "Total: "+total+" · Weighted points: "+points;
 }
 static string NativeCreationClasses(byte[] roll,bool german)
 {
  string[] names=german
   ?new[]{"Ritter","Paladin","Schütze","Kleriker","Zauberer","Dieb","Ninja","Barbar","Druide","Waldläufer"}
   :new[]{"Knight","Paladin","Archer","Cleric","Sorcerer","Robber","Ninja","Barbarian","Druid","Ranger"};
  var allowed=NativeCreationClassFlags(roll);
  var choices=new List<string>();
  for(int i=0;i<allowed.Length;i++)if(allowed[i])choices.Add(names[i]);
  return (german?"Verfügbare Klassen: ":"Available classes: ")+
     (choices.Count==0?(german?"keine":"none"):String.Join(", ",choices));
 }
 static byte[] NativeCreationRollForProcess(int pid)
 {
  try
  {
   using(var process=Process.GetProcessById(pid))
   {
    if(!process.ProcessName.Equals("scummvm",StringComparison.OrdinalIgnoreCase))return null;
    IntPtr handle=OpenProcess(0x410,false,(uint)pid);
    if(handle==IntPtr.Zero)return null;
    try{return ReadNativeCreationRoll(process,handle,ReadNativeStartup(process,handle));}
    finally{CloseHandle(handle);}
   }
  }
  catch(ArgumentException){return null;}
  catch(InvalidOperationException){return null;}
  catch(System.ComponentModel.Win32Exception){return null;}
 }
 public static object GetNativeCharCreationInfo(object hacker)
 {
  if(!IsScumm(hacker))return null;
  int phase,pid;
  if(FindNativeStartup(out phase,out pid)!=1||phase!=3)return null;
  var attached=(Process)Field("m_processGame").GetValue(hacker);
  if(attached==null||attached.Id!=pid)return null;
  byte[] roll=NativeCreationRollForProcess(pid);
  if(roll==null)return null;
  return new WhereAreWe.MM345CharCreationInfo{
   AttributesOriginal=roll,
   AttributesModified=(byte[])roll.Clone()
  };
 }
 static int[] NativeCreationRestorePlan(byte[] current,byte[] target)
 {
  if(current==null||target==null||current.Length!=7||target.Length!=7)return null;
  if(Array.Exists(current,value=>value<3||value>21)||Array.Exists(target,value=>value<3||value>21))return null;
  var working=(byte[])current.Clone();
  var plan=new System.Collections.Generic.List<int>();
  for(int i=0;i<working.Length;i++)
  {
   if(working[i]==target[i])continue;
   int other=Array.IndexOf(working,target[i],i+1);
   if(other<0)return null;
   plan.Add(i);
   plan.Add(other);
   working[other]=working[i];
   working[i]=target[i];
  }
  return plan.ToArray();
 }
 static bool SendNativeCreationAction(int expectedPid,byte[] expectedRoll,int source,int destination,out byte[] previousRoll)
 {
  return SendNativeCreationActionCore(expectedPid,expectedRoll,source,destination,false,out previousRoll);
 }
 static bool SendNativeCreationActionCore(int expectedPid,byte[] expectedRoll,int source,int destination,bool allowEqual,out byte[] previousRoll)
 {
  previousRoll=null;
  bool swap=source>=0;
  if(swap?(source>=7||destination<0||destination>=7||source==destination):(source!=-1||destination!=-1))return false;
  int phase,pid;
  if(expectedPid<=0||expectedRoll==null||expectedRoll.Length!=7||FindNativeStartup(out phase,out pid)!=1||phase!=3||pid!=expectedPid)return false;
  try
  {
   using(var process=Process.GetProcessById(pid))
   {
    IntPtr handle=OpenProcess(0x410,false,(uint)pid);
    if(handle==IntPtr.Zero)return false;
    try
    {
     var before=ReadNativeStartup(process,handle);
     long dialogAddress;
     byte[] roll=FindNativeCreationRoll(process,handle,before,out dialogAddress);
     if(roll==null||!SameBytes(roll,expectedRoll)||swap&&!allowEqual&&roll[source]==roll[destination])return false;
     process.Refresh();
     var window=process.MainWindowHandle;
     uint owner;
     uint thread=GetWindowThreadProcessId(window,out owner);
     if(window==IntPtr.Zero||thread==0||owner!=(uint)pid)return false;
     // Attribute mnemonics are selected by the game's language, independently of mapper UI.
     const string germanKeys="KIPATGL",englishKeys="MIPESAL";
     string keys=process.MainWindowTitle.IndexOf("(DOS/German)",StringComparison.OrdinalIgnoreCase)>=0?germanKeys:
                 process.MainWindowTitle.IndexOf("(DOS/English)",StringComparison.OrdinalIgnoreCase)>=0?englishKeys:null;
     if(swap&&keys==null)return false;
     var after=ReadNativeStartup(process,handle);
     if(!NativeCreationRollAvailable(after)||after.Mode!=before.Mode||
        after.Engine!=before.Engine||after.Party!=before.Party||after.WindowMask!=before.WindowMask)return false;
     var currentRoll=NativeCreationRollAt(handle,dialogAddress,process.MainModule.BaseAddress.ToInt64()+NativeCreationVtable,before.Engine);
     if(currentRoll==null||!SameBytes(roll,currentRoll))return false;
     if(!PostNativeCreationKey(window,thread,swap?(Keys)keys[source]:Keys.Space))return false;
     if(swap)
     {
      for(int attempt=0;attempt<20;attempt++)
      {
       System.Threading.Thread.Sleep(25);
       after=ReadNativeStartup(process,handle);
       if(after==null||after.Phase!=3||after.Pause!=0||after.LoadSlot!=-1||
          after.Engine!=before.Engine||after.Party!=before.Party)return false;
       if(after.Mode!=86||(after.WindowMask&(1UL<<26))==0)continue;
       if(GetWindowThreadProcessId(window,out owner)!=thread||owner!=(uint)pid||
          !PostNativeCreationKey(window,thread,(Keys)keys[destination]))return false;
       previousRoll=roll;
       return true;
      }
      return false;
     }
     previousRoll=roll;
     return true;
    }
    finally{CloseHandle(handle);}
   }
  }
  catch(ArgumentException){return false;}
  catch(InvalidOperationException){return false;}
  catch(System.ComponentModel.Win32Exception){return false;}
 }
 static bool PostNativeCreationKey(IntPtr window,uint thread,Keys key)
 {
  uint scan=MapVirtualKeyEx((uint)key,4,GetKeyboardLayout(thread));
  uint down=NativeKeyFlags(key,scan,false),up=NativeKeyFlags(key,scan,true);
  if(down==0||up==0)return false;
  var input=new IntPtr((int)key);
  bool pressed=PostNativeKey(window,0x100,input,new IntPtr(unchecked((int)down)));
  bool released=PostNativeKey(window,0x101,input,new IntPtr(unchecked((int)up)));
  return pressed&&released;
 }
 static byte[] NativeCreationRollAt(IntPtr handle,long address,long vtable,long engine)
 {
  var before=new byte[0x26];
  var after=new byte[before.Length];
  if(Pointer(handle,address)!=vtable||Pointer(handle,address+8)!=engine||
     !Read(handle,address+0x130,before)||!Read(handle,address+0x130,after)||!SameBytes(before,after)||
     Pointer(handle,address)!=vtable||Pointer(handle,address+8)!=engine)return null;
  return DecodeNativeCreationRoll(before);
 }
 static byte[] DecodeNativeCreationRoll(byte[] data)
 {
  if(data==null||data.Length!=0x26)return null;
  var values=new byte[7];
  for(int i=0;i<values.Length;i++)
  {
   int value=I(data,i*4);
   if(value<3||value>21)return null;
   values[i]=(byte)value;
  }
  return SameBytes(data,EncodeNativeCreationRoll(values))?values:null;
 }
 static byte[] EncodeNativeCreationRoll(byte[] values)
 {
  if(values==null||values.Length!=7||Array.Exists(values,value=>value<3||value>21))return null;
  var bytes=new byte[0x26];
  for(int i=0;i<values.Length;i++)bytes[i*4]=values[i];
  var allowed=NativeCreationClassFlags(values);
  for(int i=0;i<allowed.Length;i++)bytes[28+i]=allowed[i]?(byte)1:(byte)0;
  return bytes;
 }
 static bool[] NativeCreationClassFlags(byte[] values)
 {
  int might=values[0], intellect=values[1], personality=values[2], endurance=values[3],
      speed=values[4], accuracy=values[5], luck=values[6];
  // CreateCharacterDialog::checkClass, in the engine's class enum order.
  return new[]{
   might>=15,
   might>=13&&personality>=13&&endurance>=13,
   intellect>=13&&accuracy>=13,
   personality>=13,
   intellect>=13,
   luck>=13,
   speed>=13&&accuracy>=13,
   endurance>=15,
   intellect>=15&&personality>=15,
   intellect>=12&&personality>=12&&endurance>=12&&speed>=12
  };
 }
 static byte[] ReadNativeCreationRoll(Process process,IntPtr handle,NativeStartupSnapshot before)
 {
  long dialogAddress;
  return FindNativeCreationRoll(process,handle,before,out dialogAddress);
 }
 static byte[] FindNativeCreationRoll(Process process,IntPtr handle,NativeStartupSnapshot before,out long dialogAddress)
 {
  dialogAddress=0;
  if(!NativeCreationRollAvailable(before))return null;
  long vtable=process.MainModule.BaseAddress.ToInt64()+NativeCreationVtable;
  long image=process.MainModule.BaseAddress.ToInt64();
  const long creationReturn=0x24ecba0;
  long activeDialog=ReadNativeWindowFrame(process,handle,creationReturn,
      delegate(IntPtr context,long sp,long stack,long end)
      {
       long dialog=System.Runtime.InteropServices.Marshal.ReadInt64(context,216);
       // execute saved the caller's R12 four slots below its return address.
       if(sp<stack+40||sp>end||Pointer(handle,sp-8)!=image+creationReturn||
          Pointer(handle,sp-40)!=dialog)return 0;
       return dialog;
      });
  if(activeDialog>0)
  {
   var anchored=NativeCreationRollAt(handle,activeDialog,vtable,before.Engine);
   var current=ReadNativeStartup(process,handle);
   if(anchored!=null&&NativeCreationRollAvailable(current)&&current.Mode==before.Mode&&
      current.Engine==before.Engine&&current.Party==before.Party&&current.WindowMask==before.WindowMask)
   {
    dialogAddress=activeDialog;
    return anchored;
   }
  }
  const int MiB=1024*1024;
  // The engine and dialog can land in different allocations. A range
  // near the engine is insufficient when Windows lays out the heaps differently.
  long cursor=0,candidate=0;
  int remaining=384*MiB;
  byte[] values=null;
  var chunk=new byte[256*1024];
  for(int queries=0;queries<8192&&remaining>0;queries++)
  {
   ShopMemoryRegion region;
   if(VirtualQueryEx(handle,new IntPtr(cursor),out region,new UIntPtr((uint)Marshal.SizeOf(typeof(ShopMemoryRegion))))==UIntPtr.Zero)break;
   long start=region.Base.ToInt64(),end=start+(long)region.Size.ToUInt64();
   if(end<=cursor)return null;
   if(region.State!=0x1000||(region.Type!=0x20000&&region.Type!=0x40000)||(region.Protect&0x101)!=0||(region.Protect&0xcc)==0)
   {cursor=end;continue;}
   long address=Math.Max(start,cursor);
   int length=(int)Math.Min(Math.Min(end-address,remaining),chunk.Length);
   cursor=address+length;remaining-=length;
   UIntPtr read;
   if(!ReadProcessMemory(handle,new IntPtr(address),chunk,new UIntPtr((uint)length),out read)||read.ToUInt64()!=(ulong)length)continue;
   for(int i=0;i+8<=length;i+=8)
   {
    if(chunk[i]!=(byte)vtable||BitConverter.ToInt64(chunk,i)!=vtable)continue;
    var roll=NativeCreationRollAt(handle,address+i,vtable,before.Engine);
    if(roll==null)continue;
    if(candidate!=0)return null;
    candidate=address+i;values=roll;
   }
  }
  if(candidate==0)return null;
  var after=ReadNativeStartup(process,handle);
  if(!NativeCreationRollAvailable(after)||after.Mode!=before.Mode||after.Engine!=before.Engine||
     after.Party!=before.Party||after.WindowMask!=before.WindowMask)return null;
  var repeated=NativeCreationRollAt(handle,candidate,vtable,before.Engine);
  if(repeated==null||!SameBytes(values,repeated))return null;
  dialogAddress=candidate;
  return repeated;
 }
 static bool NativeCreationRollAvailable(NativeStartupSnapshot state)
 {
  // Xeen leaves mode 86 after a successful swap and mode 5 after cancel.
  // Window 26 is enabled only while the swap target is being selected.
  return state!=null&&state.Phase==3&&state.Pause==0&&state.LoadSlot==-1&&
     (state.WindowMask&(1UL<<26))==0;
 }
}}
