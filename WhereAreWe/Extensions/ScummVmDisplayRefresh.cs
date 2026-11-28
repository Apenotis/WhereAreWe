using System;using System.Diagnostics;using System.Threading;using System.Windows.Forms;using WhereAreWe;
namespace WhereAreWe.Extended {public static partial class ScummVmBridge {
 static readonly object NativeRefreshLock=new object();
 static bool NativeRefreshWindowsReady(ulong mask,bool opened){
  ulong layout=(1UL<<0)|(1UL<<1)|(1UL<<3)|(1UL<<8)|(1UL<<11)|(1UL<<33)|(1UL<<34)|(1UL<<35),dismiss=1UL<<31;
  return (mask&~(layout|dismiss))==0&&((mask&dismiss)!=0)==opened;
 }
 static bool NativeRefreshWindows(object hacker,bool opened){
  var state=Current(hacker);if(state==null)return false;var process=(Process)Field("m_processGame").GetValue(hacker);
  long reference=Pointer(state.Handle,process.MainModule.BaseAddress.ToInt64()+0x6802c60),engine=Pointer(state.Handle,reference),windows=Pointer(state.Handle,engine+0x120);
  var header=new byte[16];if(windows==0||!Read(state.Handle,windows,header)||I(header,4)!=42)return false;long array=BitConverter.ToInt64(header,8);if(array<=0)return false;
  var first=new byte[42*0x148];var second=new byte[first.Length];if(!Read(state.Handle,array,first)||!Read(state.Handle,array,second))return false;ulong mask=0;
  for(int i=0;i<42;i++){byte flag=first[i*0x148+0x140];if(flag>1||flag!=second[i*0x148+0x140])return false;if(flag!=0)mask|=1UL<<i;}
  return NativeRefreshWindowsReady(mask,opened)&&Pointer(state.Handle,reference)==engine&&Pointer(state.Handle,engine+0x120)==windows&&Pointer(state.Handle,windows+8)==array&&SameReadContext(state,Current(hacker),true);
 }
 static bool NativeRefreshUiReady(NativeUiSelection ui,bool opened){
  return ui!=null&&ui.GameMode==0&&ui.Mode==1&&ui.LocationAction<0&&ui.Dismiss==opened&&!ui.PrimaryDialog&&!ui.SpellList&&!ui.Inventory&&!ui.CharacterInfo&&!ui.SpellTarget&&!ui.SpellElement&&!ui.SpellMessage&&!ui.TownPortal&&!ui.InputActive&&!ui.BattleDialog;
 }
 static bool NativeRefreshAreaClear(byte[] monsters,int x,int y){
  if(monsters==null||monsters.Length%72!=0||x<0||x>31||y<0||y>31)return false;
  for(int offset=0;offset<monsters.Length;offset+=72){int hp=I(monsters,offset+32),mx=BitConverter.ToInt16(monsters,offset),my=BitConverter.ToInt16(monsters,offset+2);if(hp<0||hp>65535)return false;if(hp>0&&mx>=0&&mx<32&&my>=0&&my<32&&Math.Max(Math.Abs(mx-x),Math.Abs(my-y))<=3)return false;}
  return true;
 }
 static bool NativeRefreshSnapshot(object hacker,State initial,byte[] characters,byte[] party,bool opened){
  if(!SameReadContext(initial,Current(hacker),true)||!NativeRefreshUiReady(ReadNativeUiSelection(hacker),opened)||!NativeRefreshWindows(hacker,opened))return false;
  var combat=ReadCombat(hacker);if(combat==null||combat.Mode!=1||combat.GameMode!=0||!NativeRefreshAreaClear(combat.MonsterData,initial.X,initial.Y))return false;
  foreach(int attacker in combat.Attackers)if(attacker!=-1)return false;
  var check=new byte[characters.Length];var group=new byte[party.Length];
  return Read(initial.Handle,initial.Characters,check)&&Read(initial.Handle,initial.Party,group)&&SameBytes(characters,check)&&SameBytes(party,group)&&SameReadContext(initial,Current(hacker),true)&&NativeRefreshUiReady(ReadNativeUiSelection(hacker),opened);
 }
 public static bool RefreshNativeConditions(object hacker){
  if(!IsScumm(hacker)||!Monitor.TryEnter(NativeRefreshLock))return false;
  try{
   var initial=Current(hacker);if(initial==null||!NativeRefreshUiReady(ReadNativeUiSelection(hacker),false))return false;
   var characters=new byte[initial.Count*1144];var party=new byte[7880];if(!Read(initial.Handle,initial.Characters,characters)||!Read(initial.Handle,initial.Party,party))return false;
   if(!SendNativeKeysGuarded(hacker,new[]{Keys.D},100,delegate{return NativeRefreshSnapshot(hacker,initial,characters,party,false);}))return false;
   bool opened=false;for(int i=0;i<40;i++){Thread.Sleep(25);if(NativeRefreshUiReady(ReadNativeUiSelection(hacker),true)){opened=true;break;}if(!NativeRefreshUiReady(ReadNativeUiSelection(hacker),false)||!SameReadContext(initial,Current(hacker),true))return false;}
   if(!opened||!SendNativeKeysGuarded(hacker,new[]{Keys.Escape},100,delegate{return NativeRefreshSnapshot(hacker,initial,characters,party,true);}))return false;
   for(int i=0;i<40;i++){Thread.Sleep(25);if(NativeRefreshSnapshot(hacker,initial,characters,party,false))return true;var ui=ReadNativeUiSelection(hacker);if(!NativeRefreshUiReady(ui,true)&&!NativeRefreshUiReady(ui,false))return false;}
   return false;
  }finally{Monitor.Exit(NativeRefreshLock);}
 }
 // The native adapter attaches only after a valid party/map exists. Never run
 // the DOS intro loop or choose a save slot from an unidentified startup UI.
 public static bool SkipNativeIntroductions(object hacker,int timeout){
  if(!IsScumm(hacker)||timeout<=0)return false;var game=GameStateNative(hacker) as MM45GameState;return game!=null&&game.Main==MainState.Adventuring;
 }
}}
