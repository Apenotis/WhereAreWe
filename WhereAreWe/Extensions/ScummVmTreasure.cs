using System;using System.Collections.Generic;using System.Text;using System.Reflection;using WhereAreWe;
namespace WhereAreWe.Extended {
 public static partial class ScummVmBridge {
  sealed class TreasureWindowSession {public bool Active;}
  static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MainForm,TreasureWindowSession> TreasureWindows=new System.Runtime.CompilerServices.ConditionalWeakTable<MainForm,TreasureWindowSession>();
  public static void MaintainNativeTreasureWindow(object value){
   var main=value as MainForm;if(main==null)return;var hacker=main.Hacker;if(hacker==null||!IsScumm(hacker))return;
   var session=TreasureWindows.GetOrCreateValue(main);var settingsType=typeof(MemoryHacker).Assembly.GetType("WhereAreWe.Properties.Settings");var settings=settingsType.GetProperty("Default").GetValue(null,null);
   bool enabled=(bool)settingsType.GetProperty("ShowEncounters").GetValue(settings,null)&&(bool)settingsType.GetProperty("ShowTreasureWindow").GetValue(settings,null);
   bool active=TreasureNative(hacker)!=null;
   var form=typeof(MainForm).GetField("m_formEncounters",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(main) as EncounterForm;
   var panel=form==null?null:typeof(EncounterForm).GetField("ctlTreasure",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form) as System.Windows.Forms.Control;
   if((session.Active||panel!=null&&panel.Visible)&&(!active||!enabled)){
    var state=hacker.GetGameState();var ui=ReadNativeUiSelection(hacker);if(form!=null&&!form.IsDisposed&&(state==null||!state.InCombat||!enabled||ui!=null&&!ui.BattleDialog))form.Hide();
   }session.Active=active&&enabled;
  }
  sealed class NativeTreasureResults:SearchResults {
   public byte[] Snapshot;public bool CombatReward;
   public override byte[] Bytes {get{return (byte[])Snapshot.Clone();}}
   public override string ContainerString
   {
    get { return CombatReward ? Local("Kampfbeute", "Combat loot") : Local("Gefundene Beute", "Treasure found"); }
   }

   public override string HeaderString
   {
    get { return CombatReward ? Local("Fund nach dem Kampf – Verteilung im Spiel", "Combat rewards are distributed in-game")
      : Local("Fund im geöffneten Spieldialog", "Treasure shown in the current game dialog"); }
   }

   public override string ContentsString
   {
    get
    {
     var text = new StringBuilder();
     if (Gold > 0)
      text.AppendLine(Gold + Local(" Gold", " gold"));
     if (Gems > 0)
      text.AppendLine(Gems + Local(" Edelsteine", " gems"));
     foreach (var item in Items)
      text.AppendLine(GermanUi.IsGerman ? GermanUi.Translate(item.DescriptionString) : item.DescriptionString);
     return text.ToString();
    }
   }

   private static string Local(string german, string english)
   {
    return GermanUi.IsGerman ? german : english;
   }
   public override int CompareTo(SearchResults other){var native=other as NativeTreasureResults;return native!=null&&CombatReward==native.CombatReward&&SameBytes(Snapshot,native.Snapshot)?0:1;}
  }
  // Party and Treasure constructors: RVA23d8600 /23d7ce0, exact inspected build.
  static SearchResults ConvertNativeTreasure(byte[] data,long address){
   if(data==null||data.Length!=0x2b0||address<=0||address>long.MaxValue-0x2b0||data[0x2a0]>1)return null;
   int gold=I(data,0x2a8),gems=I(data,0x2a4);if(gold<0||gems<0)return null;
   var result=new NativeTreasureResults{Gold=gold,Gems=gems,Items=new List<Item>(),Snapshot=(byte[])data.Clone()};
   var types=new[]{ItemType.Weapon,ItemType.Armor,ItemType.Accessory,ItemType.Miscellaneous};
   for(int category=0;category<4;category++){
    int offset=(3-category)*160;if(BitConverter.ToInt64(data,0x280+category*8)!=address+offset)return null;
    for(int slot=0;slot<10;slot++){
     int at=offset+slot*16;uint id=BitConverter.ToUInt32(data,at+4);if(id==0)continue;
     int material=I(data,at),frame=I(data,at+12);if(id>255||material<0||material>255||frame<0||frame>255)return null;
     var packed=new[]{(byte)material,(byte)id,data[at+8],(byte)frame};
     // Native getItemName uses material for misc, id for other categories.
     // Script/quest item numbering starts at82; legacy quest indices at1.
     int nameIndex=category==3?material:(int)id;
     try{var item=nameIndex>=82?MM45Item.Create(ItemType.Quest,nameIndex-81):MM45Item.Create(packed,types[category],0);if(item==null)return null;result.Items.Add(item);}catch(ArgumentException){return null;}
    }
   }return result;
  }
  static bool IsNativeTreasureDialog(NativeUiSelection ui){return ui!=null&&ui.GameMode==0&&ui.Mode==7&&ui.PrimaryDialog&&!ui.BattleDialog&&!ui.Inventory&&!ui.CharacterInfo&&!ui.SpellList&&ui.LocationAction<0;}
  static bool IsNativeCombatTreasureDialog(NativeUiSelection ui,CombatSnapshot combat){
   if(ui==null||combat==null||ui.GameMode!=0||ui.Mode!=2||combat.GameMode!=0||combat.Mode!=2||combat.CombatMode!=2||!ui.PrimaryDialog||ui.BattleDialog||ui.Inventory||ui.CharacterInfo||ui.SpellList||ui.SpellTarget||ui.SpellElement||ui.SpellMessage||ui.TownPortal||ui.InputActive||ui.LocationAction>=0||combat.Attackers==null||combat.Attackers.Length!=26)return false;
   foreach(int index in combat.Attackers)if(index!=-1)return false;return true;
  }
  sealed class TreasureReadSession {public State Context;public byte[] IdleWeapons,BeforeWeapons,Sword;public bool Dialog;}
  static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,TreasureReadSession> TreasureReads=new System.Runtime.CompilerServices.ConditionalWeakTable<object,TreasureReadSession>();
  static bool SameTreasureContext(State a,State b){return a!=null&&b!=null&&a.Handle==b.Handle&&a.Party==b.Party&&a.Characters==b.Characters&&a.Count==b.Count&&a.MapAddress==b.MapAddress&&a.Map==b.Map&&a.Side==b.Side&&a.X==b.X&&a.Y==b.Y;}
  static byte[] ReadTreasureWeapons(State s){
   var packed=new byte[s.Count*36];for(int c=0;c<s.Count;c++){
    long inventory=s.Characters+c*1144+776;var header=new byte[24];if(!Read(s.Handle,inventory,header)||I(header,12)!=9)return null;
    long address=BitConverter.ToInt64(header,16);var first=new byte[144];var second=new byte[144];if(address==0||!Read(s.Handle,address,first)||!Read(s.Handle,address,second)||!SameBytes(first,second)||Pointer(s.Handle,inventory+16)!=address)return null;
    for(int slot=0;slot<9;slot++){int at=slot*16,p=c*36+slot*4;int material=I(first,at),id=I(first,at+4),frame=I(first,at+12);if(material<0||material>255||id<0||id>255||frame<0||frame>255)return null;packed[p]=(byte)material;packed[p+1]=(byte)id;packed[p+2]=first[at+8];packed[p+3]=(byte)frame;}
   }return packed;
  }
  static int SwordCount(byte[] weapons,byte[] sword){int count=0;if(weapons!=null)for(int n=0;n+4<=weapons.Length;n+=4)if(weapons[n]==sword[0]&&weapons[n+1]==34&&weapons[n+2]==sword[2])count++;return count;}
  static SearchResults RetainReceivedSword(SearchResults value,TreasureReadSession session,byte[] weapons){
   var result=value as NativeTreasureResults;if(result==null)return null;
   foreach(MM45Item item in result.Items)if(item.Base.Type==ItemType.Weapon&&item.Base.Index==34){session.Sword=(byte[])item.GetMemoryBytes().Clone();return result;}
   if(weapons!=null&&session.Sword!=null&&session.BeforeWeapons!=null&&SwordCount(weapons,session.Sword)>SwordCount(session.BeforeWeapons,session.Sword)){
    result.Items.Add(MM45Item.Create(session.Sword,ItemType.Weapon,0));var bytes=new byte[result.Snapshot.Length+4];Buffer.BlockCopy(result.Snapshot,0,bytes,0,result.Snapshot.Length);Buffer.BlockCopy(session.Sword,0,bytes,result.Snapshot.Length,4);result.Snapshot=bytes;
   }return result;
  }
  // Read-only display API. Battle rewards require the closed combat window,
  // actual fund window and an empty attacker set, never just pending treasure.
  public static object TreasureNative(object hacker){
   if(!IsScumm(hacker))return null;var s=Current(hacker);var ui=ReadNativeUiSelection(hacker);
   bool combatReward=ui!=null&&ui.Mode==2&&IsNativeCombatTreasureDialog(ui,ReadCombat(hacker));
   var session=TreasureReads.GetOrCreateValue(hacker);
   if(!SameTreasureContext(s,session.Context)){session.Context=s;session.IdleWeapons=session.BeforeWeapons=session.Sword=null;session.Dialog=false;}
   if(s==null||!IsNativeTreasureDialog(ui)&&!combatReward){
    session.BeforeWeapons=session.Sword=null;session.Dialog=false;session.IdleWeapons=null;
    if(s!=null&&ui!=null&&ui.GameMode==0&&ui.Mode==1&&!ui.PrimaryDialog&&!ui.Inventory&&!ui.CharacterInfo&&!ui.SpellList&&ui.LocationAction<0){var idle=ReadTreasureWeapons(s);if(SameTreasureContext(s,Current(hacker)))session.IdleWeapons=idle;}
    return null;
   }
   var first=new byte[0x2b0];var second=new byte[0x2b0];
   if(!Read(s.Handle,s.Party+0x2860,first)||!Read(s.Handle,s.Party+0x2860,second)||!SameBytes(first,second)){session.BeforeWeapons=session.Sword=null;return null;}
   var weapons=ReadTreasureWeapons(s);
   var current=Current(hacker);var verify=ReadNativeUiSelection(hacker);
   bool verifyCombat=verify!=null&&verify.Mode==2&&IsNativeCombatTreasureDialog(verify,ReadCombat(hacker));
   if(!SameTreasureContext(s,current)||combatReward!=verifyCombat||!IsNativeTreasureDialog(verify)&&!verifyCombat){session.BeforeWeapons=session.Sword=null;return null;}
   if(!session.Dialog){session.BeforeWeapons=session.IdleWeapons??weapons;session.Sword=null;session.Dialog=true;}
   var result=RetainReceivedSword(ConvertNativeTreasure(first,s.Party+0x2860),session,weapons) as NativeTreasureResults;if(result!=null)result.CombatReward=combatReward;return result==null||result.IsEmpty?null:result;
  }
 }
}
