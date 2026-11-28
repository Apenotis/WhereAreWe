using System;using System.Diagnostics;using System.Windows.Forms;using System.Reflection;using WhereAreWe;
namespace WhereAreWe.Extended {public static partial class ScummVmBridge {
 static MM45Spell CanonicalNativeSpell(MM45Spell spell){MM45Spell canonical;return spell!=null&&MM45.Spells.TryGetValue(spell.Index,out canonical)&&canonical.InternalIndex==spell.InternalIndex?canonical:null;}
 // Combat indices refer to a separate pointer array, not the roster order.
 // Snapshot this order again before every key; never switch actors in combat.
 static int NativeSpellTurnActor(byte[] order,int turn,long characters,int count){
  if(order==null||order.Length==0||order.Length%8!=0||order.Length>64||characters<=0||count<1||count>6||turn<0||turn>=order.Length/8)return -1;
  int seen=0,actor=-1;
  for(int i=0;i<order.Length/8;i++){
   long pointer=BitConverter.ToInt64(order,i*8);if(pointer<characters)return -1;
   long delta=pointer-characters;if(delta%1144!=0||delta/1144>=count)return -1;
   int index=(int)(delta/1144);if((seen&(1<<index))!=0)return -1;seen|=1<<index;
   if(i==turn)actor=index;
  }
  return actor;
 }
 sealed class NativeSpellTurnSnapshot {public State PartyState;public long Combat,Pointers;public int Turn,Actor;public byte[] Order;}
 static NativeSpellTurnSnapshot ReadNativeSpellTurn(object hacker,int actor){
  var ui=ReadNativeUiSelection(hacker);
  if(ui==null||!ui.BattleDialog||!ui.PrimaryDialog||ui.GameMode!=0||(ui.Mode!=2&&ui.Mode!=3)||ui.ActiveIndex!=actor||!ui.CanCast||ui.InputActive)return null;
  var combat=ReadCombat(hacker);if(combat==null||combat.GameMode!=0||combat.CombatMode!=2||(combat.Mode!=2&&combat.Mode!=3))return null;
  int count=I(combat.Data,0xc);long pointers=BitConverter.ToInt64(combat.Data,0x10);
  if(count<1||count>6||pointers<=0)return null;var order=new byte[count*8];var again=new byte[order.Length];
  if(!Read(combat.PartyState.Handle,pointers,order)||NativeSpellTurnActor(order,combat.Turn,combat.PartyState.Characters,combat.PartyState.Count)!=actor)return null;
  var last=ReadCombat(hacker);
  if(last==null||!SameReadContext(combat.PartyState,last.PartyState,true)||last.Combat!=combat.Combat||last.Turn!=combat.Turn||last.CombatMode!=2||last.Mode!=combat.Mode||last.GameMode!=0||I(last.Data,0xc)!=count||BitConverter.ToInt64(last.Data,0x10)!=pointers||!Read(last.PartyState.Handle,pointers,again)||!SameBytes(order,again))return null;
  return new NativeSpellTurnSnapshot{PartyState=last.PartyState,Combat=last.Combat,Pointers=pointers,Turn=last.Turn,Actor=actor,Order=order};
 }
 static bool NativeSpellTurnUnchanged(NativeSpellTurnSnapshot before,NativeSpellTurnSnapshot after){
  return before!=null&&after!=null&&SameReadContext(before.PartyState,after.PartyState,true)&&before.Combat==after.Combat&&before.Pointers==after.Pointers&&before.Turn==after.Turn&&before.Actor==after.Actor&&SameBytes(before.Order,after.Order);
 }
 static int NativeSpellCastCost(byte[] caster,uint gems,MM45Spell value){return NativeSpellCastCostForMode(caster,gems,value,false);}
 static bool NativeSpellCombatPermitted(MM45Spell spell)
 {
  // These IDs are the explicit MODE_COMBAT exclusions in Xeen Spells::castSpell.
  switch((int)spell.InternalIndex)
  {
   case 19: // Enchant Item
   case 21: // Etherealize
   case 40: // Jump
   case 44: // Lloyd's Beacon
   case 66: // Super Shelter
   case 69: // Teleport
   case 71: // Town Portal
   case 75: // Wizard Eye
    return false;
   default:
    return spell.When!=SpellWhen.NonCombatAnywhere&&spell.When!=SpellWhen.NonCombatLand;
  }
 }
 static int NativeSpellCastCostForMode(byte[] caster,uint gems,MM45Spell value,bool combat){
  var spell=CanonicalNativeSpell(value);if(caster==null||caster.Length!=1144||spell==null||spell.Cost==null||(!combat&&spell.When==SpellWhen.CombatAnywhere)||(combat&&!NativeSpellCombatPermitted(spell))||caster[764]!=1||I(caster,1100)<=0)return -1;
  var known=new byte[39];Buffer.BlockCopy(caster,716,known,0,39);if(NativeSpellSelectionPlan(I(caster,52),known,(int)spell.Index)==null)return -1;
  int worst=-1;for(int i=0;i<16;i++){int condition=I(caster,1028+i*4);if(condition<0)return -1;if(condition!=0)worst=i;}
  if(worst==8||worst>=11&&worst<=15)return -1;
  long level=Math.Max(0L,(long)I(caster,116)+I(caster,120));
  if(level==0||spell.Cost.SpellPoints<0||spell.Cost.Gems<0||gems<(uint)spell.Cost.Gems)return -1;
  long cost=(long)spell.Cost.SpellPoints*(spell.Cost.PerLevel?level:1L);
  return cost<=int.MaxValue&&I(caster,1104)>=cost?(int)cost:-1;
 }
 static Keys NativeSpellCastKey(bool? english){
  return !english.HasValue?Keys.None:english.Value?Keys.C:Keys.Z;
 }
 static bool ReadNativeCastPreparation(object hacker,int actor,MM45Spell spell,out State state,out byte[] caster,out byte[] gems,out NativeUiSelection ui,out NativeSpellTurnSnapshot turn){
  state=Current(hacker);caster=null;gems=null;ui=null;turn=null;
  if(state==null||actor<0||actor>=state.Count||NativeSpellCastKey(MirrorGameLanguage(hacker))==Keys.None)return false;
  ui=ReadNativeUiSelection(hacker);if(!NativeSpellStartReady(ui,actor))return false;
  if(ui.BattleDialog)
  {
   turn=ReadNativeSpellTurn(hacker,actor);
   if(turn==null||!SameReadContext(state,turn.PartyState,true))return false;
  }
  caster=new byte[1144];gems=new byte[4];
  return Read(state.Handle,state.Characters+actor*1144,caster)&&Read(state.Handle,state.Party+5860,gems)&&NativeSpellCastCostForMode(caster,BitConverter.ToUInt32(gems,0),spell,ui.BattleDialog)>=0;
 }
 // True means exactly one cast key was enqueued; the game remains authoritative
 // for restrictions/effect success. Never retry or answer a target dialog here.
 public static bool CastNativeSpell(object hacker,int actor,object value,byte[] expectedKnown){
  var spell=CanonicalNativeSpell(value as MM45Spell);if(spell==null||expectedKnown==null||expectedKnown.Length!=39)return false;
  State before;byte[] caster,gems;NativeUiSelection entryUi;NativeSpellTurnSnapshot turn;
  if(!ReadNativeCastPreparation(hacker,actor,spell,out before,out caster,out gems,out entryUi,out turn))return false;
  Keys castKey=NativeSpellCastKey(MirrorGameLanguage(hacker));if(castKey==Keys.None)return false;
  bool inBattle=entryUi.BattleDialog;
  var known=new byte[39];Buffer.BlockCopy(caster,716,known,0,39);if(!SameBytes(known,expectedKnown))return false;
  var name=NativeString(before,before.Characters+actor*1144,255);if(name==null)return false;
  if(!SelectNativeSpellInContext(hacker,actor,(int)spell.Index,expectedKnown,before,inBattle,turn))return false;
  int slot=MM45KnownSpells.RawByteIndex(spell);
  return SendNativeKeysGuarded(hacker,new[]{castKey},100,delegate{
   State current;byte[] check,checkGems;NativeUiSelection ui;NativeSpellTurnSnapshot currentTurn;
   if(!ReadNativeCastPreparation(hacker,actor,spell,out current,out check,out checkGems,out ui,out currentTurn)||!SameReadContext(before,current,true)||!SameBytes(gems,checkGems)||!SameNativeSpellName(current,current.Characters+actor*1144,name))return false;
   if(NativeSpellCastKey(MirrorGameLanguage(hacker))!=castKey||!NativeSpellCastReady(ui,actor)||ui.SpellList||check[765]!=slot)return false;
   if(!NativeSpellSelectionContextMatches(inBattle,turn,ui.BattleDialog,currentTurn))return false;
   check[765]=caster[765];return SameBytes(caster,check);
  });
 }
 static bool NativeSpellFormCanCast(SpellReferenceForm form,out int actor,out MM45Spell spell,out byte[] known){
  if(!NativeSpellFormRequest(form,out actor,out spell,out known))return false;
  State state;byte[] caster,gems;NativeUiSelection ui;NativeSpellTurnSnapshot turn;
  return ReadNativeCastPreparation(SpellInputHacker(form),actor,spell,out state,out caster,out gems,out ui,out turn);
 }
 public static bool SendNativeSpellKeys(object value,object tagValue){
  var form=value as SpellReferenceForm;var tag=tagValue as SpellTag;int actor;MM45Spell spell;byte[] known;
  if(form==null||tag==null||!NativeSpellFormCanCast(form,out actor,out spell,out known))return false;
  var requested=tag.Spell as MM45Spell;if(requested==null||requested.Index!=spell.Index||requested.InternalIndex!=spell.InternalIndex)return false;
  return CastNativeSpell(SpellInputHacker(form),actor,spell,known);
 }
 static void ApplyNativeSpellCastMenu(SpellReferenceForm form,bool native){
  var original=typeof(SpellReferenceForm).GetField("miCtxSendSpellKeys",SpellFields).GetValue(form) as ToolStripMenuItem;if(original==null||original.Owner==null)return;
  var item=original.Owner.Items["miExtendedNativeCastSpell"] as ToolStripMenuItem;
  if(item==null){item=new ToolStripMenuItem(){Name="miExtendedNativeCastSpell"};
   item.Click+=delegate{int actor;MM45Spell spell;byte[] known;if(!NativeSpellFormCanCast(form,out actor,out spell,out known)||!CastNativeSpell(SpellInputHacker(form),actor,spell,known))MessageBox.Show(form,
    GermanUi.IsGerman?"Die Übertragung wurde nicht bestätigt. Bitte Spielzustand und Ressourcen prüfen.":"The cast command was not confirmed. Check the current game state and available resources.",
    GermanUi.IsGerman?"ScummVM · Zauber wirken":"ScummVM · Cast spell",MessageBoxButtons.OK,MessageBoxIcon.Information);};
   original.Owner.Items.Insert(original.Owner.Items.IndexOf(original)+1,item);
  }
  item.Text=GermanUi.IsGerman?"Im Spiel wirken (verbraucht Zauberpunkte)":"Cast in game (uses spell points)";
  item.ToolTipText=GermanUi.IsGerman?"Wirkt den ausgewählten bekannten Zauber. Ziel-, Element- und Reiseabfragen bitte im Spiel beantworten.":"Casts the selected known spell. Answer target, element, and travel prompts in the game.";
  item.Visible=native;int selected;MM45Spell requestedSpell;byte[] book;item.Enabled=native&&NativeSpellFormCanCast(form,out selected,out requestedSpell,out book);
 }
}}
