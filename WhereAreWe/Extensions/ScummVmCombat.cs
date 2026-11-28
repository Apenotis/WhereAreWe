using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using WhereAreWe;

namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        // Exact inspected x64 build only. Engine mode and native combat state are
        // independent of the legacy DOS screen-state bytes.
        sealed class CombatSnapshot
        {
            public State PartyState;public long Engine,Combat,MonsterArray;public int Mode,GameMode,CombatMode,Turn,MonsterSide;
            public byte[] Data,MonsterData;public int[] Attackers;public int MonsterCount;
        }
        static CombatSnapshot ReadCombat(object hacker)
        {
            var s=Current(hacker);if(s==null)return null;
            var process=(Process)Field("m_processGame").GetValue(hacker);
            long reference=Pointer(s.Handle,process.MainModule.BaseAddress.ToInt64()+0x6802c60),engine=Pointer(s.Handle,reference);
            if(engine==0||Pointer(s.Handle,engine+0xe0)!=s.Party)return null;
            long combat=Pointer(s.Handle,engine+0xa8);var modes=new byte[8];var data=new byte[0x1464];var header=new byte[16];var side=new byte[4];
            if(combat==0||!Read(s.Handle,engine+0x128,modes)||!Read(s.Handle,combat,data)||!Read(s.Handle,s.MapAddress+0x8708,header)||!Read(s.Handle,s.MapAddress+0x8688,side))return null;
            int count=I(header,4),monsterSide=I(side,0);long monsters=BitConverter.ToInt64(header,8);
            if(count<0||count>107||monsterSide<0||monsterSide>1||count>0&&monsters==0)return null;
            var monsterData=new byte[count*72];if(count>0&&!Read(s.Handle,monsters,monsterData))return null;
            if(Pointer(s.Handle,reference)!=engine||Pointer(s.Handle,engine+0xd8)!=s.MapAddress||Pointer(s.Handle,s.MapAddress+0x8710)!=monsters)return null;
            var result=new CombatSnapshot {PartyState=s,Engine=engine,Combat=combat,Mode=I(modes,0),GameMode=I(modes,4),CombatMode=I(data,0x13d0),Turn=I(data,0x25c),MonsterSide=monsterSide,Data=data,MonsterData=monsterData,MonsterCount=count,MonsterArray=monsters,Attackers=new int[26]};
            for(int i=0;i<26;i++){int index=I(data,0xa8+i*4);if(index< -1||index>=count)return null;result.Attackers[i]=index;}
            var modesAgain=new byte[8];var headerAgain=new byte[16];var sideAgain=new byte[4];
            var dataAgain=new byte[data.Length];var monstersAgain=new byte[monsterData.Length];
            if(!Read(s.Handle,engine+0x128,modesAgain)||!Read(s.Handle,s.MapAddress+0x8708,headerAgain)||!Read(s.Handle,s.MapAddress+0x8688,sideAgain)||!Read(s.Handle,combat,dataAgain)||monstersAgain.Length>0&&!Read(s.Handle,monsters,monstersAgain))return null;
            if(!SameCombatRead(result,Current(hacker),modesAgain,headerAgain,sideAgain,dataAgain,monstersAgain))return null;
            if(Pointer(s.Handle,reference)!=engine||Pointer(s.Handle,engine+0xa8)!=combat||Pointer(s.Handle,engine+0xd8)!=s.MapAddress||Pointer(s.Handle,s.MapAddress+0x8710)!=monsters)return null;
            return result;
        }
        static bool SameCombatRead(CombatSnapshot first,State last,byte[] modes,byte[] header,byte[] side,byte[] data,byte[] monsters)
        {
            return first!=null&&SameReadContext(first.PartyState,last,true)&&modes!=null&&modes.Length==8&&I(modes,0)==first.Mode&&I(modes,4)==first.GameMode&&header!=null&&header.Length==16&&I(header,4)==first.MonsterCount&&BitConverter.ToInt64(header,8)==first.MonsterArray&&side!=null&&side.Length==4&&I(side,0)==first.MonsterSide&&data!=null&&monsters!=null&&SameBytes(first.Data,data)&&SameBytes(first.MonsterData,monsters);
        }
        static MM45GameState ConvertNativeGameState(object hacker,CombatSnapshot snapshot)
        {
            var result=new MM45GameState {Main=MainState.Unknown,OriginalMain=MainState.Unknown,Location=(LocationInformation)Location(hacker),ActingPosition=-1,ActingCharAddress=-1,ActingCaster=-1,ActingCombatChar=-1,Subscreen=Subscreen.Unknown,ReadTime=DateTime.Now};
            if(snapshot==null){result.States=new int[0];return result;}
            result.States=new[]{snapshot.Mode,snapshot.GameMode,snapshot.CombatMode,snapshot.Turn};
            // Other numeric modes are deliberately Unknown: the same ScummVM mode
            // is shared by several inventory, spell, shop and scripted dialogs.
            if(snapshot.GameMode==0)
            {
                switch(snapshot.Mode)
                {
                    case 0:result.Main=MainState.Opening;break;
                    case 1:result.Main=MainState.Adventuring;break;
                    case 2:result.Main=MainState.Combat;result.InCombat=true;break;
                    case 5:result.Main=MainState.Rest;break;
                    case 10:result.Main=MainState.CharacterScreen;result.Inspecting=true;break;
                }
            }
            else if(snapshot.GameMode==1)result.Main=MainState.Opening;
            else if(snapshot.GameMode==2)result.Main=MainState.MainMenu;
            if(result.InCombat)
            {
                int size=I(snapshot.Data,0xc);long pointers=BitConverter.ToInt64(snapshot.Data,0x10);
                if(size>=0&&size<=8&&snapshot.Turn>=0&&snapshot.Turn<size)
                {
                    long character=Pointer(snapshot.PartyState.Handle,pointers+snapshot.Turn*8);
                    long delta=character-snapshot.PartyState.Characters;
                    if(delta>=0&&delta%1144==0&&delta/1144<snapshot.PartyState.Count)
                        result.ActingPosition=result.ActingCharAddress=result.ActingCombatChar=(int)(delta/1144);
                }
            }
            result.OriginalMain=result.Main;ApplyNativeUiSelection(hacker,result);return result;
        }
        public static object GameStateNative(object hacker)
        {if(!IsScumm(hacker))return null;return ConvertNativeGameState(hacker,ReadCombat(hacker));}
        public static int MainStateNative(object hacker)
        {return !IsScumm(hacker)?-1:(int)((MM45GameState)GameStateNative(hacker)).Main;}
        static byte[] NativeString(State s,long address,int maximum)
        {
            var header=new byte[16];if(!Read(s.Handle,address,header))return null;int length=I(header,0);long pointer=BitConverter.ToInt64(header,8);
            if(length<0||length>maximum||length>0&&pointer==0)return null;var bytes=new byte[length];return length==0||Read(s.Handle,pointer,bytes)?bytes:null;
        }
        static byte[] NativeMonsterDescriptor(State s,long address,out string name)
        {
            name=null;var b=new byte[200];if(address==0||!Read(s.Handle,address,b))return null;
            var nameBytes=NativeString(s,address,255);var voc=NativeString(s,address+160,255);if(nameBytes==null||voc==null)return null;
            name=Encoding.GetEncoding(850).GetString(nameBytes);
            if(s.German)name=DecodeNativeGermanText(name);
            using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream))
            {
                var shortName=new byte[16];Buffer.BlockCopy(nameBytes,0,shortName,0,Math.Min(nameBytes.Length,15));w.Write(shortName);
                w.Write((uint)I(b,40));w.Write((ushort)I(b,44));
                for(int offset=48;offset<=60;offset+=4)w.Write((byte)I(b,offset));
                w.Write((ushort)I(b,64));
                for(int offset=68;offset<=120;offset+=4)w.Write((byte)I(b,offset));
                w.Write((ushort)I(b,124));w.Write((byte)I(b,128));w.Write((byte)I(b,132));w.Write(b[136]);
                for(int offset=140;offset<=152;offset+=4)w.Write((byte)I(b,offset));
                var shortVoc=new byte[9];Buffer.BlockCopy(voc,0,shortVoc,0,Math.Min(voc.Length,9));w.Write(shortVoc);
                var packed=stream.ToArray();if(packed.Length!=60)throw new InvalidOperationException("Native monster descriptor packing length");return packed;
            }
        }
        static MM345MonsterCondition NativeMonsterCondition(int damageType)
        {
            switch(damageType){case 7:case 13:return MM345MonsterCondition.Asleep;case 15:return MM345MonsterCondition.Hypnotized;default:return MM345MonsterCondition.Good;}
        }
        static string NativeMonsterStatusText(int state,bool german)
        {
            switch(state){case 0:return german?"Normal":"Normal";case 7:return german?"Schlafend":"Asleep";case 12:return german?"Tierbeherrschung":"Beast Master";case 13:return german?"Drachenschlaf":"Dragon Sleep";case 15:return german?"Hypnotisiert":"Hypnotized";default:return (german?"Nativer Zustand ":"Native state ")+state;}
        }
        static bool NativeMonsterConditionValue(int previous,MM345MonsterCondition requested,out int value)
        {
            value=previous;if(requested==NativeMonsterCondition(previous))return true;
            switch(requested){case MM345MonsterCondition.Good:value=0;return true;case MM345MonsterCondition.Asleep:value=7;return true;case MM345MonsterCondition.Hypnotized:value=15;return true;default:return false;}
        }
        sealed class NativeMonster:MM45Monster
        {
            public bool German;
            public int NativeStatus;
            public int? RequestedNativeStatus;
            public State NativeOrigin;public byte[] NativeOriginRow;public long NativeOriginArray;public int NativeOriginCount,NativeOriginIndex;
            public NativeMonster(int index,byte[] bytes,MM45Side side):base(index,bytes,0,side){}
            bool DistinctStatus {get{return NativeStatus!=0&&NativeStatus!=7&&NativeStatus!=15;}}
            public override string OneLineDescription {get{return base.OneLineDescription+(DistinctStatus?" ["+NativeMonsterStatusText(NativeStatus,German)+"]":"");}}
            public override string GetMultiLineDescription(bool active){var text=base.GetMultiLineDescription(active);if(!active||!DistinctStatus)return text;return text.Replace("Condition: "+MM345Monster.ConditionString(MM345Condition)+"\r\n",(German?"Zustand: ":"Condition: ")+NativeMonsterStatusText(NativeStatus,German)+"\r\n");}
            public override byte[] GetBytes(){var bytes=base.GetBytes();if(German){var name=Encoding.GetEncoding(850).GetBytes(EncodeNativeGermanText(Name));Array.Clear(bytes,0,16);Buffer.BlockCopy(name,0,bytes,0,Math.Min(15,name.Length));}return bytes;}
            // Legacy IsAlive only checks x/y < 32 and therefore treats native
            // signed removal coordinates (-128,-128) as living monsters.
            public override bool IsAlive {get{return !Killed&&CurrentHP>0&&Position.X>=0&&Position.Y>=0&&Position.X<32&&Position.Y<32;}}
            public override Monster Clone(){var copy=new NativeMonster(Index,GetBytes(),Side){German=German,NativeStatus=NativeStatus,RequestedNativeStatus=RequestedNativeStatus,NativeOrigin=NativeOrigin,NativeOriginArray=NativeOriginArray,NativeOriginCount=NativeOriginCount,NativeOriginIndex=NativeOriginIndex,NativeOriginRow=NativeOriginRow,Name=Name,AttackVoc=AttackVoc,Position=Position,CurrentHP=CurrentHP,EncounterIndex=EncounterIndex,Active=Active,Killed=Killed,Melee=Melee,NPC=NPC,MM345Condition=MM345Condition};CopyNativeMonsterTypeDraft(this,copy);return copy;}
        }
        static MonsterLocations ConvertNativeMonsters(CombatSnapshot snapshot)
        {
            if(snapshot==null)return null;var s=snapshot.PartyState;var result=new MonsterLocations();
            var raw=new byte[snapshot.MonsterCount*20];var descriptors=new Dictionary<long,MM45Monster>();
            for(int i=0;i<snapshot.MonsterCount;i++)
            {
                int start=i*72;int x=BitConverter.ToInt16(snapshot.MonsterData,start),y=BitConverter.ToInt16(snapshot.MonsterData,start+2),hp=I(snapshot.MonsterData,start+32),sprite=I(snapshot.MonsterData,start+12);
                // ScummVM moves a defeated monster to (+128,+128), unlike the
                // signed (-128,-128) removal coordinates used by legacy edits.
                bool defeatedPosition=x==128&&y==128&&hp==0;
                bool scriptedReserve=ScriptedMonsterReserve(new Point(x,y));
                if((!defeatedPosition&&!scriptedReserve&&(x< -128||x>31||y< -128||y>31))||hp<0||hp>65535||sprite<0||sprite>255)return null;
                long descriptor=BitConverter.ToInt64(snapshot.MonsterData,start+64);MM45Monster template;
                if(!descriptors.TryGetValue(descriptor,out template))
                {
                    string name;var packed=NativeMonsterDescriptor(s,descriptor,out name);if(packed==null)return null;
                    template=new NativeMonster(sprite,packed,(MM45Side)snapshot.MonsterSide){German=s.German};template.Name=name;
                    var voc=NativeString(s,descriptor+160,255);if(voc==null)return null;template.AttackVoc=Encoding.GetEncoding(850).GetString(voc);
                    descriptors.Add(descriptor,template);
                }
                var monster=(MM45Monster)template.Clone();monster.Index=sprite;monster.EncounterIndex=i;monster.Position=new Point(x,y);monster.CurrentHP=hp;
                monster.Killed=x<0||y<0||x>31||y>31||hp==0;
                bool attacking=false,melee=false;
                for(int a=0;a<snapshot.Attackers.Length;a++)if(snapshot.Attackers[a]==i){attacking=true;if(a<3)melee=true;}
                monster.Active=!monster.Killed&&(attacking||snapshot.MonsterData[start+16]!=0);
                monster.Melee=!monster.Killed&&melee;
                monster.MM345Condition=NativeMonsterCondition(I(snapshot.MonsterData,start+20));
                ((NativeMonster)monster).NativeStatus=I(snapshot.MonsterData,start+20);
                BindNativeMonsterOrigin((NativeMonster)monster,snapshot,i);
                result.Monsters.Add(i,monster);
                MonsterPosition position;if(!result.MonsterPositions.TryGetValue(monster.Position,out position)){position=new MonsterPosition(monster.Position,monster,false);result.MonsterPositions.Add(monster.Position,position);}else position.Monsters.Add(monster);
                int r=i*20;raw[r]=(byte)x;raw[r+1]=(byte)y;raw[r+4]=monster.Active?(byte)1:(byte)0;raw[r+6]=(byte)sprite;raw[r+7]=(byte)monster.MM345Condition;raw[r+18]=(byte)hp;raw[r+19]=(byte)(hp>>8);
                // Display comparison signature only, never written to the game.
                // Distinct native statuses can share one legacy condition value.
                Buffer.BlockCopy(BitConverter.GetBytes(((NativeMonster)monster).NativeStatus),0,raw,r+8,4);
            }
            result.MaxEncounterIndex=snapshot.MonsterCount;result.RawBytes=raw;return result;
        }
        public static object MonsterLocationsNative(object hacker)
        {if(!IsScumm(hacker))return null;return ConvertNativeMonsters(ReadCombat(hacker));}
        public static int MonsterCountNative(object hacker)
        {var snapshot=ReadCombat(hacker);return snapshot==null?0:snapshot.MonsterCount;}
        static byte[] NativeMonsterPositionBytes(byte[] rows)
        {
            if(rows==null||rows.Length%72!=0||rows.Length>107*72)return null;
            var result=new byte[rows.Length/72*4];for(int i=0;i<rows.Length/72;i++){
                int x=BitConverter.ToInt16(rows,i*72),y=BitConverter.ToInt16(rows,i*72+2);
                if(!ScriptedMonsterReserve(new Point(x,y))&&(x< -128||x>128||y< -128||y>128||x>31&&x!=128||y>31&&y!=128))return null;
                result[i*4]=unchecked((byte)x);result[i*4+1]=unchecked((byte)y);
            }return result;
        }
        public static object MonsterBytesNative(object hacker)
        {var snapshot=ReadCombat(hacker);return snapshot==null?null:NativeMonsterPositionBytes(snapshot.MonsterData);}
        public static int MonsterSideNative(object hacker)
        {if(!IsScumm(hacker))return -2;var snapshot=ReadCombat(hacker);return snapshot==null?-1:snapshot.MonsterSide;}
        sealed class NativeEncounterInfo:MM45EncounterInfo
        {public override bool InCombat {get{return GameState!=null&&GameState.InCombat;}}public override bool HasTreasure {get{return SearchResults!=null&&!SearchResults.IsEmpty;}}public override string ExtraText {get{return NativeEffectSummary(ActiveEffects);}}}
        public static object EncounterInfoNative(object hacker)
        {
            if(!IsScumm(hacker))return null;var snapshot=ReadCombat(hacker);var monsters=ConvertNativeMonsters(snapshot);if(monsters==null)return null;
            var party=PartyInfo(hacker) as MM45PartyInfo;if(party==null)return null;
            var state=ConvertNativeGameState(hacker,snapshot);var result=new NativeEncounterInfo {Party=party,GameState=state,MaxEncounterIndex=monsters.MaxEncounterIndex,PartyLocation=new Point(snapshot.PartyState.X,snapshot.PartyState.Y),CharsMovedThisRound=new byte[9],MonstersMovedThisRound=new byte[3],ActiveEffects=new MMActiveEffects()};
            result.SetMonsters(monsters.Monsters);
            // _charsGone uses native combat-party positions, not active-party IDs.
            int size=I(snapshot.Data,0xc);long pointers=BitConverter.ToInt64(snapshot.Data,0x10);
            if(state.InCombat&&size>=0&&size<=8)
            {
                for(int i=0;i<size;i++)
                {
                    long address=Pointer(snapshot.PartyState.Handle,pointers+i*8),delta=address-snapshot.PartyState.Characters;
                    if(delta>=0&&delta%1144==0&&delta/1144<6)result.CharsMovedThisRound[(int)(delta/1144)]=I(snapshot.Data,0x24+i*4)!=0?(byte)1:(byte)0;
                }
                for(int i=0;i<3;i++)if(snapshot.Attackers[i]>=0){result.NumMeleeMonsters++;result.MonstersMovedThisRound[i]=I(snapshot.Data,0x24+(size+i)*4)!=0?(byte)1:(byte)0;result.CharsMovedThisRound[6+i]=result.MonstersMovedThisRound[i];}
            }
            var values=PackParty(snapshot.PartyState);result.ActiveEffects=ReadNativeEffects(snapshot.PartyState,values)??new MMActiveEffects();
            using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
            {writer.Write(monsters.RawBytes);writer.Write(party.Bytes);writer.Write(result.CharsMovedThisRound);writer.Write(snapshot.Mode);writer.Write(snapshot.GameMode);writer.Write(snapshot.CombatMode);writer.Write(snapshot.Turn);writer.Write(snapshot.Data,0xa8,104);var effects=ActiveEffectsBytesNative(result.ActiveEffects) as byte[];if(effects!=null)writer.Write(effects);result.AllBytes=stream.ToArray();}
            result.SearchResults=TreasureNative(hacker) as SearchResults;if(result.HasTreasure)result.NumTotalMonsters=0;
            return result;
        }
        sealed class EffectField
        {
            public MMEffects Effect;public string Name;public int Packed,Width,EditWidth,Counter;public bool Boolean;
            public EffectField(MMEffects effect,string name,int packed,int width=1,bool boolean=false,int counter=-1){Effect=effect;Name=name;Packed=packed;Width=width;Boolean=boolean;Counter=counter;EditWidth=counter>=0?2:width;}
        }
        // Adapter-only tags: no legacy effect is repurposed and no original enum
        // member changes. The native writer handles these before legacy offsets.
        public const MMEffects NativeClairvoyance=(MMEffects)0x4000;
        public const MMEffects NativeHeroism=(MMEffects)0x4001;
        static readonly EffectField[] EffectFields={
            new EffectField(MMEffects.Levitate,"Levitate",18,1,false,0),new EffectField(MMEffects.WaterWalk,"Walk on Water",22,1,true),
            new EffectField(MMEffects.WizardEyeBool,"Wizard Eye",20,1,true),new EffectField(MMEffects.LightBool,"Light",620,2,false,5),
            new EffectField(MMEffects.Bless,"Bless",23,1,false,1),new EffectField(MMEffects.PowerShield,"Power Shield",24,1,false,4),new EffectField(MMEffects.HolyBonus,"Holy Bonus",25,1,false,3),
            new EffectField(MMEffects.ProtFire,"Prot: Fire",624,2),new EffectField(MMEffects.ProtElectric,"Prot: Electric",626,2),
            new EffectField(MMEffects.ProtCold,"Prot: Cold",628,2),new EffectField(MMEffects.ProtPoison,"Prot: Poison",630,2),
            new EffectField(NativeClairvoyance,"Clairvoyance",21,1,true),new EffectField(NativeHeroism,"Heroism",26,1,false,2)};
        sealed class NativeActiveEffects:MMActiveEffects {public byte[] Packed;public int[] Counters;}
        static int NativeEffectAmount(NativeActiveEffects fx,EffectField field)
        {return fx.Counters!=null&&field.Counter>=0&&field.Counter<fx.Counters.Length?fx.Counters[field.Counter]:field.Width==2?(int)BitConverter.ToUInt16(fx.Packed,field.Packed):fx.Packed[field.Packed];}
        static MMActiveEffects ReadNativeEffects(State state,byte[] packed)
        {
            var result=EffectsFromPacked(packed) as NativeActiveEffects;if(result==null)return null;
            var raw=ReadNativeEffectCounters(state);var repeat=ReadNativeEffectCounters(state);
            if(raw==null||repeat==null||!SameBytes(raw,repeat)||raw[0]!=packed[18]||raw[8]!=packed[23]||raw[20]!=packed[26]||raw[16]!=packed[25]||raw[12]!=packed[24]||raw[24]!=packed[620]||raw[25]!=packed[621])return null;
            int[] counters=ReadEffectCounters(raw);if(counters==null)return null;
            result.Counters=counters;result.Levitate=counters[0]!=0;result.Bless=counters[1]!=0;result.HolyBonus=counters[3];result.PowerShield=counters[4]!=0;result.LightFactors=counters[5];result.LightBool=counters[5]!=0;return result;
        }
        static byte[] ReadNativeEffectCounters(State state)
        {
            var near=new byte[24];var light=new byte[4];if(!Read(state.Handle,state.Party+1160,near)||!Read(state.Handle,state.Party+5820,light))return null;
            var result=new byte[28];Buffer.BlockCopy(near,0,result,0,24);Buffer.BlockCopy(light,0,result,24,4);return result;
        }
        static int[] ReadEffectCounters(byte[] raw)
        {
            if(raw==null||(raw.Length!=24&&raw.Length!=28))return null;var values=raw.Length==24?new[]{I(raw,0),I(raw,8),I(raw,20)}:new[]{I(raw,0),I(raw,8),I(raw,20),I(raw,16),I(raw,12),I(raw,24)};
            foreach(int value in values)if(value<0)return null;return values;
        }
        public static object ActiveEffectsBytesNative(object value)
        {
            var fx=value as NativeActiveEffects;if(fx==null)return null;
            using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
            {foreach(var field in EffectFields)writer.Write(NativeEffectAmount(fx,field));return stream.ToArray();}
        }
        static MMActiveEffects EffectsFromPacked(byte[] values)
        {
            if(values==null||values.Length<632)return null;
            return new NativeActiveEffects{Packed=(byte[])values.Clone(),Levitate=values[18]!=0,WaterWalk=values[22]!=0,WizardEyeBool=values[20]!=0,LightBool=BitConverter.ToUInt16(values,620)!=0,
                Bless=values[23]!=0,PowerShield=values[24]!=0,HolyBonus=values[25],LightFactors=BitConverter.ToUInt16(values,620),
                ProtFire=BitConverter.ToUInt16(values,624),ProtElectric=BitConverter.ToUInt16(values,626),ProtCold=BitConverter.ToUInt16(values,628),ProtPoison=BitConverter.ToUInt16(values,630)};
        }
        public static object ActiveEffectsNative(object hacker)
        {if(!IsScumm(hacker))return null;var s=Current(hacker);return s==null?null:ReadNativeEffects(s,PackParty(s));}
        public static object EffectTagsNative(object value,int game)
        {
            if(!nativeSession||(GameNames)game!=GameNames.MightAndMagic45)return null;
            var fx=value as MMActiveEffects??new MMActiveEffects();
            var result=new Dictionary<MMEffects,MMEffectTag>();
            var native=fx as NativeActiveEffects;
            int[] amounts={fx.Levitate?1:0,fx.WaterWalk?1:0,fx.WizardEyeBool?1:0,fx.LightFactors,fx.Bless?1:0,fx.PowerShield?1:0,fx.HolyBonus,fx.ProtFire,fx.ProtElectric,fx.ProtCold,fx.ProtPoison,native==null?0:native.Packed[21],native==null?0:native.Packed[26]};
            for(int i=0;i<EffectFields.Length;i++){var field=EffectFields[i];int amount=native==null?amounts[i]:NativeEffectAmount(native,field);result.Add(field.Effect,new MMEffectTag(field.Effect,GermanUi.Translate(field.Name),amount!=0,field.Boolean?0:amount,field.EditWidth));}
            return result;
        }
        public static bool NativeEffectChoices(object value)
        {
            if(value==null)return false;var main=typeof(HackerBasedForm).GetField("m_main",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value) as IMain;
            if(main==null||main.Hacker==null||!IsScumm(main.Hacker))return false;
            var choices=value.GetType().GetField("m_effects",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value) as Dictionary<MMEffects,MMEffectTag>;if(choices==null)return false;
            var supported=(Dictionary<MMEffects,MMEffectTag>)EffectTagsNative(null,(int)GameNames.MightAndMagic45);
            foreach(var key in new List<MMEffects>(choices.Keys))if(!supported.ContainsKey(key))choices.Remove(key);
            foreach(var pair in supported)if(!choices.ContainsKey(pair.Key))choices.Add(pair.Key,pair.Value);
            var list=(ListView)value.GetType().GetField("lvEffects",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value);
            foreach(ListViewItem item in list.Items){var tag=item.Tag as MMEffectTag;MMEffectTag current;if(tag==null||!choices.TryGetValue(tag.Effect,out current))continue;current.Enabled=item.Checked;if(item.Checked&&current.Value==0)current.Value=1;}
            return true;
        }
        public static bool SetActiveEffectNative(object hacker,object value)
        {
            if(!IsScumm(hacker)||!WritesEnabled())return false;var effect=value as MMEffectTag;if(effect==null)return false;
            EffectField selected=null;foreach(var field in EffectFields)if(field.Effect==effect.Effect)selected=field;if(selected==null||effect.Value<0||effect.Value>(selected.EditWidth==2?65535:255))return false;
            var s=Current(hacker);if(s==null)return false;NativeField native=null;foreach(var field in PartyFields(s))if(field.Packed==selected.Packed)native=field;
            if(native==null)return false;int amount=effect.Enabled?(selected.Boolean?1:Math.Max(1,effect.Value)):0;
            // These legacy tags are switches, although ScummVM stores a duration
            // or strength for some of them. Reapplying an enabled switch preserves it.
            var current=new byte[native.NativeWidth];if(!Read(s.Handle,native.Address,current))return false;
            if(selected.Boolean&&effect.Enabled){foreach(byte part in current)if(part!=0)return true;}
            var bytes=new byte[native.NativeWidth];for(int i=0;i<bytes.Length;i++)bytes[i]=(byte)(amount>>(8*i));
            return Commit(hacker,s,"SetActiveEffect-"+effect.Effect,new List<Change>{new Change(native.Address,bytes)});
        }
        static byte[] NativeEffectEditBytes(MMEffectTag effect,EffectField selected,int width,byte[] current){
            if(effect==null||selected==null||effect.Effect!=selected.Effect||effect.Value<0||effect.Value>(selected.EditWidth==2?65535:255)||current==null||current.Length!=width||(width!=1&&width!=2&&width!=4))return null;
            if(selected.Boolean&&effect.Enabled){foreach(byte part in current)if(part!=0)return (byte[])current.Clone();}
            int amount=effect.Enabled?(selected.Boolean?1:Math.Max(1,effect.Value)):0;var bytes=new byte[width];for(int i=0;i<width;i++)bytes[i]=(byte)(amount>>(8*i));return bytes;
        }
        public static bool SetActiveEffectsNative(object hacker,object value){
            if(!IsScumm(hacker)||!WritesEnabled())return false;var requested=value as Dictionary<MMEffects,MMEffectTag>;if(requested==null||requested.Count>EffectFields.Length)return false;var state=Current(hacker);if(state==null)return false;var fields=PartyFields(state);var changes=new List<Change>();
            foreach(var pair in requested){EffectField selected=null;foreach(var field in EffectFields)if(field.Effect==pair.Key)selected=field;if(selected==null||pair.Value==null||pair.Value.Effect!=pair.Key)return false;NativeField native=null;foreach(var field in fields)if(field.Packed==selected.Packed)native=field;if(native==null)return false;var before=new byte[native.NativeWidth];if(!Read(state.Handle,native.Address,before))return false;var after=NativeEffectEditBytes(pair.Value,selected,native.NativeWidth,before);if(after==null)return false;if(!SameBytes(before,after))changes.Add(new Change(native.Address,after));}
            return changes.Count==0||Commit(hacker,state,"SetActiveEffectsBatch",changes,delegate{return SameReadContext(state,Current(hacker),true);});
        }
        static List<NativeField> MonsterDescriptorFields(long address)
        {
            var fields=new List<NativeField>();FieldMap(fields,16,4,address+40,4);FieldMap(fields,20,2,address+44,4);
            for(int p=22,n=48;p<26;p++,n+=4)FieldMap(fields,p,1,address+n,4);
            FieldMap(fields,26,2,address+64,4);
            for(int p=28,n=68;p<=40;p++,n+=4)FieldMap(fields,p,1,address+n,4);
            // Packed byte 41 has no editable model property. Preserve native _field29.
            FieldMap(fields,42,2,address+124,4);FieldMap(fields,44,1,address+128,4);FieldMap(fields,45,1,address+132,4);
            fields.Add(new NativeField(46,1,address+136,1,false,true));
            FieldMap(fields,47,1,address+140,4);fields.Add(new NativeField(48,1,address+144,4,false,true));
            FieldMap(fields,49,1,address+148,4);FieldMap(fields,50,1,address+152,4);return fields;
        }
        static bool PlanMonsterString(State state,long address,string requested,int maximum,List<Change> changes,bool fontText=false)
        {
            byte[] previous=NativeString(state,address,255);if(previous==null||requested==null)return false;
            if(fontText&&state.German)requested=EncodeNativeGermanText(requested);
            byte[] bytes;try{bytes=Encoding.GetEncoding(850,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback).GetBytes(requested);}catch(EncoderFallbackException){return false;}
            if(SameBytes(previous,bytes))return true;
            if(bytes.Length>maximum||Array.IndexOf(bytes,(byte)0)>=0)return false;
            // Only in-place SSO strings can be edited without invoking C++ allocation
            // and reference-counting. A shared or heap string is never overwritten.
            if(Pointer(state.Handle,address+8)!=address+16)return false;
            var data=new byte[maximum+1];Buffer.BlockCopy(bytes,0,data,0,bytes.Length);
            changes.Add(new Change(address+16,data));changes.Add(new Change(address,BitConverter.GetBytes(bytes.Length)));return true;
        }
        // Mutable HP, positions and animation counters may change through our own
        // transaction. Slot types and resource identities must remain the same.
        static bool SameMonsterLayout(byte[] before,byte[] current,int count)
        {
            return CompareMonsterLayout(before,current,count,null);
        }
        static bool CompareMonsterLayout(byte[] before,byte[] current,int count,Dictionary<int,byte[]> replacements)
        {
            if(count<0||count>107||before==null||current==null||before.Length!=count*72||current.Length!=before.Length)return false;
            for(int row=0;row<count;row++)
            {
                int start=row*72;
                if(MonsterIdentityMatches(before,start,current,start))continue;
                byte[] replacement;
                if(replacements==null||!replacements.TryGetValue(row,out replacement)||!MonsterIdentityMatches(replacement,0,current,start))return false;
            }
            return true;
        }
        static bool MonsterLayoutStillCurrent(CombatSnapshot snapshot,bool allowCombatCleanup)
        {
            return CheckMonsterLayout(snapshot,allowCombatCleanup,null);
        }
        static bool MonsterIdentityMatches(byte[] expected,int expectedOffset,byte[] current,int currentOffset)
        {
            for(int i=8;i<16;i++)if(expected[expectedOffset+i]!=current[currentOffset+i])return false;
            for(int i=48;i<72;i++)if(expected[expectedOffset+i]!=current[currentOffset+i])return false;
            return true;
        }
        static bool CheckMonsterLayout(CombatSnapshot snapshot,bool allowCombatCleanup,Dictionary<int,byte[]> replacements)
        {
            if(snapshot==null)return false;var s=snapshot.PartyState;var header=new byte[16];var modes=new byte[8];var side=new byte[4];
            if(Pointer(s.Handle,snapshot.Engine+0xd8)!=s.MapAddress||Pointer(s.Handle,snapshot.Engine+0xe0)!=s.Party||Pointer(s.Handle,snapshot.Engine+0xa8)!=snapshot.Combat||
                !Read(s.Handle,s.MapAddress+0x8708,header)||I(header,4)!=snapshot.MonsterCount||BitConverter.ToInt64(header,8)!=snapshot.MonsterArray||
                !Read(s.Handle,snapshot.Engine+0x128,modes)||I(modes,4)!=snapshot.GameMode||
                !(allowCombatCleanup?(I(modes,0)==1||I(modes,0)==2):I(modes,0)==snapshot.Mode)||
                !Read(s.Handle,s.MapAddress+0x8688,side)||I(side,0)!=snapshot.MonsterSide)return false;
            var instances=new byte[snapshot.MonsterData.Length];
            return Read(s.Handle,snapshot.MonsterArray,instances)&&CompareMonsterLayout(snapshot.MonsterData,instances,snapshot.MonsterCount,replacements);
        }
        public static bool SetMonsterNative(object hacker,object value)
        {
            return SetMonsterNativeCore(hacker, value, true);
        }

        internal static bool SetExistingMonsterNative(object hacker, MM45Monster value)
        {
            return SetMonsterNativeCore(hacker, value, false);
        }

        private static bool SetMonsterNativeCore(object hacker, object value, bool allowTypeChange)
        {
            if(!IsScumm(hacker)||!WritesEnabled())return false;var monster=value as MM45Monster;if(monster==null)return false;
            var snapshot=ReadCombat(hacker);if(snapshot==null||snapshot.GameMode!=0||monster.EncounterIndex<0||monster.EncounterIndex>=snapshot.MonsterCount||monster.Side!=(MM45Side)snapshot.MonsterSide)return false;
            int start=monster.EncounterIndex*72,sprite=I(snapshot.MonsterData,start+12);long address=snapshot.MonsterArray+start,descriptor=BitConverter.ToInt64(snapshot.MonsterData,start+64);
            if(!NativeMonsterSlotMatches(monster,snapshot))return false;
            if(!NativeMonsterDraftAllowed(hacker,monster,sprite))return false;
            // Type changes require a prepared removed-slot draft with a complete
            // already loaded sprite/attack/descriptor bundle, never a bare ID.
            if (monster.Index != sprite) return allowTypeChange && SetPreparedNativeMonsterType(hacker, monster, snapshot);
            if(monster.CurrentHP<0||monster.CurrentHP>65535)return false;
            var current=ConvertNativeMonsters(snapshot);if(current==null)return false;
            var previous=current.Monsters[monster.EncounterIndex] as MM45Monster;if(previous==null||monster.Active!=previous.Active)return false;
            var changes=new List<Change>();string ignored;var before=NativeMonsterDescriptor(snapshot.PartyState,descriptor,out ignored);if(before==null)return false;
            byte[] after;try{after=monster.GetBytes();}catch{return false;}
            if(after==null||after.Length!=60||BitConverter.ToUInt32(after,16)>int.MaxValue||after[29]>6||after[30]>22||after[33]>6||after[45]>20)return false;
            if(monster.LoopAnimation==(before[48]!=0))after[48]=before[48];
            if(!PlanMonsterString(snapshot.PartyState,descriptor,monster.Name,15,changes,true)||!PlanMonsterString(snapshot.PartyState,descriptor+160,monster.AttackVoc,9,changes))return false;
            var covered=new bool[60];if(!ChangesForFields(before,after,MonsterDescriptorFields(descriptor),covered,changes))return false;
            int oldX=BitConverter.ToInt16(snapshot.MonsterData,start),oldY=BitConverter.ToInt16(snapshot.MonsterData,start+2);
            var grid=ReadMapGrid(snapshot.PartyState);Point normalized;
            if(grid==null||!NormalizeMonsterPosition(monster.Position,new Point(oldX,oldY),monster.CurrentHP,previous.CurrentHP,grid.Size,out normalized))return false;
            int x=normalized.X,y=normalized.Y;
            if(monster.CurrentHP!=previous.CurrentHP)changes.Add(new Change(address+32,BitConverter.GetBytes(monster.CurrentHP)));
            // Publish a revived monster's HP before making it visible on the map.
            if(x!=oldX||y!=oldY)
            {var position=new byte[4];Buffer.BlockCopy(BitConverter.GetBytes((short)x),0,position,0,2);Buffer.BlockCopy(BitConverter.GetBytes((short)y),0,position,2,2);changes.Add(new Change(address,position));}
            int oldDamageType=I(snapshot.MonsterData,start+20);
            int condition;if(!NativeMonsterRequestedCondition(oldDamageType,monster,out condition))return false;
            if(condition!=oldDamageType)
            {
                changes.Add(new Change(address+20,BitConverter.GetBytes(condition)));
            }
            if(Pointer(snapshot.PartyState.Handle,snapshot.PartyState.MapAddress+0x8710)!=snapshot.MonsterArray||Pointer(snapshot.PartyState.Handle,address+64)!=descriptor)return false;
            return changes.Count==0||Commit(hacker,snapshot.PartyState,"SetMonster-"+monster.EncounterIndex,changes,delegate {
                var count=new byte[4];var identity=new byte[4];
                return MonsterLayoutStillCurrent(snapshot,false)&&NativeMonsterOriginMatches(monster,Current(hacker),snapshot.MonsterArray,snapshot.MonsterCount)&&(!((monster is NativeMonster&&((NativeMonster)monster).RequestedNativeStatus.HasValue)||condition!=oldDamageType)||NativeMonsterStatusStillCurrent(snapshot,monster.EncounterIndex,oldDamageType))&&Read(snapshot.PartyState.Handle,snapshot.PartyState.MapAddress+0x870c,count)&&I(count,0)==snapshot.MonsterCount&&
                    Pointer(snapshot.PartyState.Handle,snapshot.PartyState.MapAddress+0x8710)==snapshot.MonsterArray&&Pointer(snapshot.PartyState.Handle,address+64)==descriptor&&
                    Read(snapshot.PartyState.Handle,address+12,identity)&&I(identity,0)==sprite;
            });
        }
        static bool ScriptedMonsterReserve(Point position)
        {
            return position.X==33&&position.Y==33||position.X==100&&position.Y==100||position.X==-128&&position.Y==8;
        }
        static bool RemovedMonsterPosition(Point point)
        {return ScriptedMonsterReserve(point)||point.X==point.Y&&(point.X==-128||point.X==128||point.X==65408);}
        static bool NormalizeMonsterPosition(Point requested,Point previous,int hp,int previousHp,Size size,out Point result)
        {
            result=requested;
            if(ScriptedMonsterReserve(requested))return requested==previous;
            if(RemovedMonsterPosition(requested))
            {result=ScriptedMonsterReserve(previous)||RemovedMonsterPosition(previous)&&hp==previousHp?previous:new Point(-128,-128);return true;}
            return requested.X>=0&&requested.Y>=0&&requested.X<size.Width&&requested.Y<size.Height;
        }
        static Control MonsterEditorControl(object form,string name)
        {return form.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form) as Control;}
        sealed class MonsterEditorOriginal
        {
            public Dictionary<Control,bool> Enabled=new Dictionary<Control,bool>();
            public Dictionary<Control,string> Tips=new Dictionary<Control,string>();
            public decimal X,Y;public bool SummaryLayoutBound,SummaryLayoutBusy;
        }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form,MonsterEditorOriginal> MonsterEditorOriginals=new System.Runtime.CompilerServices.ConditionalWeakTable<Form,MonsterEditorOriginal>();
        public static bool IsNativeMonsterEditor(object value)
        {
            if(!(value is MM345MonsterEditForm))return false;
            var main=typeof(HackerBasedForm).GetField("m_main",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value) as IMain;
            return main!=null&&main.Hacker!=null&&IsScumm(main.Hacker)||value.GetType().GetField("m_monster",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value) is NativeMonster;
        }
        static void MonsterEditorTip(Form form,MonsterEditorOriginal original,ToolTip tips,string name,string message)
        {
            var control=MonsterEditorControl(form,name);
            if(!original.Tips.ContainsKey(control))original.Tips.Add(control,tips.GetToolTip(control));
            tips.SetToolTip(control,message);
        }
        public static void PrepareNativeMonsterEditor(object value)
        {
            var form=value as MM345MonsterEditForm;if(form==null)return;
            MonsterEditorOriginal original;
            if(!IsNativeMonsterEditor(value))
            {
                foreach(string name in new[]{"labelNativeTypeSummary","labelNativeRemovedPosition"}){var extra=form.Controls[name];if(extra!=null)extra.Visible=false;}
                ApplyNativeMonsterTypePicker(form,false);
                ApplyNativeMonsterConditionPicker(form,false);
                var statusLabels=form.Controls.Find("labelNativeMonsterStatus",true);foreach(var label in statusLabels)label.Visible=false;
                if(!MonsterEditorOriginals.TryGetValue(form,out original))return;
                foreach(var pair in original.Enabled)pair.Key.Enabled=pair.Value;
                ((NumericUpDown)MonsterEditorControl(value,"nudLocationX")).Minimum=original.X;
                ((NumericUpDown)MonsterEditorControl(value,"nudLocationY")).Minimum=original.Y;
                ToolTip oldTips;if(OptionsTips.TryGetValue(form,out oldTips))foreach(var pair in original.Tips)oldTips.SetToolTip(pair.Key,pair.Value);
                MonsterEditorOriginals.Remove(form);return;
            }
            original=MonsterEditorOriginals.GetValue(form,delegate(Form owner){return new MonsterEditorOriginal{X=((NumericUpDown)MonsterEditorControl(owner,"nudLocationX")).Minimum,Y=((NumericUpDown)MonsterEditorControl(owner,"nudLocationY")).Minimum};});
            if(!original.SummaryLayoutBound)
            {
                original.SummaryLayoutBound=true;
                EventHandler refreshSummary=delegate
                {
                    var model=form.GetMonsterInfo() as NativeMonster;
                    if(model!=null)NativeMonsterEditorSummary(form,model);
                };
                form.Layout+=delegate{refreshSummary(form,EventArgs.Empty);};
                ((CheckBox)MonsterEditorControl(form,"cbKilled")).CheckedChanged+=refreshSummary;
            }
            ((NumericUpDown)MonsterEditorControl(value,"nudLocationX")).Minimum=-128;
            ((NumericUpDown)MonsterEditorControl(value,"nudLocationY")).Minimum=-128;
            foreach(string name in new[]{"cbActive","rbImmobilized","rbSilenced","rbFeebleMind","comboIndex","tbSearch","btnNext"})
            {var control=MonsterEditorControl(value,name);if(!original.Enabled.ContainsKey(control))original.Enabled.Add(control,control.Enabled);control.Enabled=false;}
            foreach(string name in new[]{"rbGood","rbAsleep","rbHypnotized"}){var control=MonsterEditorControl(value,name);if(!original.Enabled.ContainsKey(control))original.Enabled.Add(control,control.Enabled);control.Enabled=false;}
            {
                var tips=OptionsTips.GetValue(form,delegate(Form owner){var tip=new ToolTip(){ShowAlways=true};owner.Disposed+=delegate{tip.Dispose();};return tip;});
                MonsterEditorTip(form,original,tips,"cbActive","ScummVM verwaltet den Angriffsstatus. Er kann hier angezeigt, aber nicht direkt umgeschaltet werden.");
                foreach(string name in new[]{"rbImmobilized","rbSilenced","rbFeebleMind"})MonsterEditorTip(form,original,tips,name,"Für diesen ursprünglichen Gegnerzustand gibt es noch keine gesicherte ScummVM-Zuordnung.");
                foreach(string name in new[]{"comboIndex","tbSearch","btnNext"})MonsterEditorTip(form,original,tips,name,
                    GermanUi.IsGerman?"Dieser Editor bearbeitet die vorhandene Gegnerart.":"This editor changes the existing monster type's stats.");
                foreach(string name in new[]{"nudCurrentHP","nudLocationX","nudLocationY","cbKilled","rbGood","rbAsleep","rbHypnotized"})MonsterEditorTip(form,original,tips,name,"Diese Änderung betrifft den ausgewählten Gegner.");
                foreach(string name in new[]{"nudCurrentHP","nudLocationX","nudLocationY"})
                    MonsterEditorTip(form,original,tips,name,"Diese Änderung betrifft den ausgewählten Gegner. Zum Aufstellen „Getötet“ abwählen, Kartenkoordinaten und mehr als 0 TP setzen.");
                var native=form.GetType().GetField("m_monster",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form) as NativeMonster;
                if(native!=null)
                {
                    var group=MonsterEditorControl(form,"rbGood").Parent;
                    var label=group.Controls["labelNativeMonsterStatus"] as Label;
                    if(label==null){label=new Label{Name="labelNativeMonsterStatus",AutoSize=false,AutoEllipsis=true,Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom};group.Controls.Add(label);}
                    label.SetBounds(8,group.ClientSize.Height-24,Math.Max(20,group.ClientSize.Width-16),17);
                    label.Text=NativeMonsterStatusText(native.NativeStatus,native.German);label.Visible=true;
                    tips.SetToolTip(label,"Aktueller nativer Zustand: "+NativeMonsterStatusText(native.NativeStatus,true)+". Die Auswahl darüber zeigt die ursprünglichen Zustandsgruppen.");
                }
                if(native!=null&&native.NativeStatus!=0&&native.NativeStatus!=7&&native.NativeStatus!=15)
                    foreach(string name in new[]{"rbGood","rbAsleep","rbHypnotized"})MonsterEditorTip(form,original,tips,name,"Nativer Zustand: "+NativeMonsterStatusText(native.NativeStatus,true)+". Die ursprünglichen Zustandsschalter bilden nicht alle ScummVM-Zustände ab. Unveränderte Auswahl erhält den nativen Wert.");
                foreach(string name in new[]{"tbName","nudMaxHP","nudArmorClass","nudSpeed","nudNumAttacks","nudNumDice","nudDieMax","nudGems","nudExperience","nudDropItem","nudAccuracy","nudDropGold","cbUndead","cbMissile","comboTarget","comboDamageType","comboTouch","nudPhysicalResist","nudElectricResist","nudMagicResist","nudFireResist","nudPoisonResist","nudColdResist","nudEnergyResist"})MonsterEditorTip(form,original,tips,name,"Diese Werte werden von Gegnern derselben Art gemeinsam verwendet. Eine Änderung kann deshalb weitere Gegner dieser Art auf der geladenen Karte betreffen.");
            }
            ApplyNativeMonsterTypePicker(form,false);
            ApplyNativeMonsterConditionPicker(form,true);
        }
        public static void FinishNativeMonsterEditor(object value)
        {
            if(value==null)return;var monster=value.GetType().GetField("m_monster",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value) as NativeMonster;
            if(monster==null)return;NativeMonsterEditorSummary((MM345MonsterEditForm)value,monster);if(!RemovedMonsterPosition(monster.Position))return;
            // Keep the native DTO unchanged. Only the original editor receives
            // its unsigned removal sentinel so its existing checkbox works.
            ((NumericUpDown)MonsterEditorControl(value,"nudLocationX")).Value=65408;
            ((NumericUpDown)MonsterEditorControl(value,"nudLocationY")).Value=65408;
            ((CheckBox)MonsterEditorControl(value,"cbKilled")).Checked=true;
        }
        public static bool KillAllMonstersNative(object hacker)
        {
            if(!IsScumm(hacker)||!WritesEnabled())return false;var snapshot=ReadCombat(hacker);
            if(snapshot==null||snapshot.GameMode!=0||(snapshot.Mode!=1&&snapshot.Mode!=2))return false;
            var changes=new List<Change>();var removed=new byte[]{128,255,128,255};
            for(int i=0;i<snapshot.MonsterCount;i++)
            {
                long address=snapshot.MonsterArray+i*72;
                changes.Add(new Change(address,(byte[])removed.Clone()));
                changes.Add(new Change(address+16,new byte[]{0}));
                changes.Add(new Change(address+20,BitConverter.GetBytes(0)));
                changes.Add(new Change(address+32,BitConverter.GetBytes(0)));
            }
            var attackers=new byte[104];for(int i=0;i<attackers.Length;i++)attackers[i]=255;
            changes.Add(new Change(snapshot.Combat+0xa8,attackers));changes.Add(new Change(snapshot.Combat+0x110,BitConverter.GetBytes(-1)));
            // Do not force engine mode from another thread. Its combat cleanup
            // legitimately writes mode several times, racing transactional readback
            // and rollback. The native loop sees the empty attacker set when its
            // current action/input completes and performs its own cleanup.
            if(Pointer(snapshot.PartyState.Handle,snapshot.PartyState.MapAddress+0x8710)!=snapshot.MonsterArray)return false;
            return Commit(hacker,snapshot.PartyState,"KillAllMonsters",changes,delegate{return MonsterLayoutStillCurrent(snapshot,true);});
        }
        public static bool ResetMonstersNative(object hacker)
        {
            return ResetMonstersExactNative(hacker);
        }
    }
}
