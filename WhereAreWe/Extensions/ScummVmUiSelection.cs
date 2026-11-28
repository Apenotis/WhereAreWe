using System;
using System.Diagnostics;
using WhereAreWe;

namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        // ABI evidence and live 0/1/4 selection checks: NATIVE-UI-SELECTION.md.
        // Window facts distinguish inventory from the native interactive mode.
        sealed class NativeUiSelection
        {
            public int Mode,GameMode,Highlighted,ActiveIndex,LocationAction,SpellCaster,TravelSpell;
            public bool CharacterInfo,Inventory,PrimaryDialog,SpellList,CanCast,SpellTarget,SpellElement,SpellCasterCanCast,SpellMessage,TownPortal,InputActive,BattleDialog,Dismiss;
        }
        static NativeUiSelection ReadNativeUiSelection(object hacker)
        {
            var s=Current(hacker);if(s==null)return null;
            var process=(Process)Field("m_processGame").GetValue(hacker);
            long reference=Pointer(s.Handle,process.MainModule.BaseAddress.ToInt64()+0x6802c60),engine=Pointer(s.Handle,reference);
            if(engine==0||Pointer(s.Handle,engine+0xe0)!=s.Party)return null;
            long ui=Pointer(s.Handle,engine+0xc8),windows=Pointer(s.Handle,engine+0x120),combat=Pointer(s.Handle,engine+0xa8),locations=Pointer(s.Handle,engine+0xd0);
            var modes=new byte[8];var selected=new byte[4];var windowHeader=new byte[16];
            if(ui==0||windows==0||combat==0||locations==0||!Read(s.Handle,engine+0x128,modes)||!Read(s.Handle,ui+0x2b30,selected)||!Read(s.Handle,windows,windowHeader))return null;
            int mode=I(modes,0),gameMode=I(modes,4),highlight=I(selected,0),count=I(windowHeader,4);
            long array=BitConverter.ToInt64(windowHeader,8);if(count!=42||array==0||gameMode!=0)return null;
            var flags=new bool[42];var flag=new byte[1];
            foreach(int index in new[]{2,6,10,15,16,20,24,25,29,30,31})
            {if(!Read(s.Handle,array+index*0x148+0x140,flag)||flag[0]>1)return null;flags[index]=flag[0]!=0;}
            long location=Pointer(s.Handle,locations);int action=-1;
            if(location!=0){var actionBytes=new byte[4];if(!Read(s.Handle,location+0x64,actionBytes))return null;action=I(actionBytes,0);if(action<0||action>13)return null;}
            var inputFlag=new byte[1];if(!Read(s.Handle,engine+0x130,inputFlag)||inputFlag[0]>1)return null;
            var result=new NativeUiSelection {Mode=mode,GameMode=gameMode,Highlighted=highlight,ActiveIndex=-1,SpellCaster=-1,LocationAction=action,InputActive=inputFlag[0]!=0,
                CharacterInfo=flags[24],Inventory=flags[29]&&flags[30],PrimaryDialog=flags[10],SpellList=flags[25],SpellTarget=flags[16],SpellElement=flags[15],SpellMessage=flags[6],TownPortal=flags[20],BattleDialog=flags[2],Dismiss=flags[31]};
            if(highlight>=0&&highlight<s.Count&&(result.CharacterInfo||result.Inventory||result.PrimaryDialog||result.SpellList||mode==2))
            {
                result.ActiveIndex=highlight;
                // Character information opened during combat addresses the combat
                // display order. Resolve that pointer back into the active party.
                var combatMode=new byte[4];if(!Read(s.Handle,combat+0x13d0,combatMode))return null;
                if((mode==2||mode==10)&&I(combatMode,0)==2)
                {
                    var header=new byte[24];if(!Read(s.Handle,combat,header))return null;
                    int combatSize=I(header,12);long pointers=BitConverter.ToInt64(header,16);
                    if(combatSize<0||combatSize>8||highlight>=combatSize||pointers==0)result.ActiveIndex=-1;
                    else
                    {
                        long character=Pointer(s.Handle,pointers+highlight*8),delta=character-s.Characters;
                        result.ActiveIndex=delta>=0&&delta%1144==0&&delta/1144<s.Count?(int)(delta/1144):-1;
                    }
                }
            }
            long spellOwner=0;byte[] originalCasterFlags=null,originalCasterClass=null;int phase=NativeSpellDialogPhase(result);
            bool ownerDialog=phase==2||phase==3||phase==4||(mode==1||mode==3)&&result.SpellMessage&&result.InputActive;
            if(ownerDialog){
                // Native target/element cancellation passes Combat::_oldCharacter
                // (+13e8) to addSpellCost: RVAs24bec40 /24bf100.
                spellOwner=Pointer(s.Handle,combat+0x13e8);result.SpellCaster=ResolveNativeSpellCaster(s.Characters,s.Count,spellOwner);
                if(result.SpellCaster>=0){originalCasterFlags=new byte[2];originalCasterClass=new byte[4];if(!Read(s.Handle,spellOwner+764,originalCasterFlags)||originalCasterFlags[0]>1||!Read(s.Handle,spellOwner+52,originalCasterClass))return null;result.SpellCasterCanCast=originalCasterFlags[0]!=0;result.TravelSpell=ClassifyNativeTravelSpell(I(originalCasterClass,0),unchecked((sbyte)originalCasterFlags[1]));}
            }
            var verify=new byte[4];
            if(result.ActiveIndex>=0)
            {
                // _hasSpells is already part of the verified character packer.
                var caster=new byte[1];if(!Read(s.Handle,s.Characters+result.ActiveIndex*1144+764,caster)||caster[0]>1)return null;
                result.CanCast=caster[0]!=0;
            }
            if(Pointer(s.Handle,reference)!=engine||Pointer(s.Handle,engine+0xc8)!=ui||Pointer(s.Handle,engine+0x120)!=windows||Pointer(s.Handle,windows+8)!=array||Pointer(s.Handle,locations)!=location||!Read(s.Handle,ui+0x2b30,verify)||I(verify,0)!=highlight)return null;
            var verifyModes=new byte[8];if(!Read(s.Handle,engine+0x128,verifyModes)||!SameBytes(modes,verifyModes))return null;
            foreach(int index in new[]{2,6,10,15,16,20,24,25,29,30,31})if(!Read(s.Handle,array+index*0x148+0x140,flag)||flag[0]>1||(flag[0]!=0)!=flags[index])return null;
            if(!Read(s.Handle,engine+0x130,flag)||flag[0]!=inputFlag[0])return null;
            if(ownerDialog&&Pointer(s.Handle,combat+0x13e8)!=spellOwner)return null;
            if(originalCasterFlags!=null){var finalFlags=new byte[2];var finalClass=new byte[4];if(!Read(s.Handle,spellOwner+764,finalFlags)||!Read(s.Handle,spellOwner+52,finalClass)||!SameBytes(finalFlags,originalCasterFlags)||!SameBytes(finalClass,originalCasterClass))return null;}
            var verifyPartyCount=new byte[4];if(Pointer(s.Handle,engine+0xe0)!=s.Party||Pointer(s.Handle,s.Party+0x2840)!=s.Characters||!Read(s.Handle,s.Party+0x283c,verifyPartyCount)||I(verifyPartyCount,0)!=s.Count)return null;
            return result;
        }
        static int ResolveNativeSpellCaster(long characters,int count,long caster){if(characters<=0||count<1||count>8||caster<characters)return -1;long delta=caster-characters;return delta%1144==0&&delta/1144<count?(int)(delta/1144):-1;}
        public static int NativeSpellCaster(object hacker){if(!IsScumm(hacker))return -1;var ui=ReadNativeUiSelection(hacker);return ui==null||NativeSpellDialogPhase(ui)<2?-1:ui.SpellCaster;}
        static int ClassifyNativeTravelSpell(int characterClass,int selected){if(selected<0||selected>=39)return 0;int index=characterClass==1||characterClass==3?selected:characterClass==2||characterClass==4?39+selected:characterClass==8||characterClass==9?78+selected:-1;return index==(int)MM45SpellIndex.Teleport?5:index==(int)MM45SpellIndex.TownPortal?4:0;}
        static bool IsNativeSpellSelection(NativeUiSelection ui)
        {
            if(ui==null||ui.GameMode!=0||ui.LocationAction>=0||ui.ActiveIndex<0||ui.Inventory||ui.CharacterInfo||ui.Dismiss||ui.SpellTarget||ui.SpellElement||ui.TownPortal||ui.SpellMessage||!ui.PrimaryDialog)return false;
            // CastSpell opens window 10 in MODE_3. Both character switching
            // and "New" restore the previous interactive/combat mode; the
            // primary dialog and highlighted character remain open afterward.
            return ui.Mode==3||ui.Mode==1||ui.Mode==2&&ui.BattleDialog;
        }
        static int NativeSpellDialogPhase(NativeUiSelection ui)
        {
            if(ui==null||ui.GameMode!=0||ui.LocationAction>=0||ui.Inventory||ui.CharacterInfo||ui.Dismiss||ui.SpellTarget&&ui.SpellElement)return 0;
            if(ui.TownPortal)return ui.Mode==-1&&!ui.SpellTarget&&!ui.SpellElement&&!ui.SpellList&&!ui.SpellMessage?4:0;
            if(ui.SpellTarget||ui.SpellElement)return ui.Mode==3&&!ui.SpellList&&!ui.SpellMessage?(ui.SpellTarget?2:3):0;
            if(ui.SpellMessage)return (ui.Mode==1||ui.Mode==3)&&ui.InputActive&&!ui.SpellList&&ui.TravelSpell==5?5:0;
            return IsNativeSpellSelection(ui)?1:0;
        }
        public static string NativeSpellDialog(object hacker)
        {
            if(!IsScumm(hacker))return null;
            return NativeSpellDialogLabel(NativeSpellDialogPhase(ReadNativeUiSelection(hacker)),false);
        }
        static string NativeSpellDialogLabel(int phase,bool german)
        {
            switch(phase)
            {
                case 1:return german?"Zauber auswählen":"Spell selection";
                case 2:return german?"Zauberziel auswählen":"Spell target";
                case 3:return german?"Zauberelement auswählen":"Spell element";
                case 4:return german?"Stadtportalziel auswählen":"Town portal";
                case 5:return german?"Teleportentfernung eingeben":"Teleport distance";
                default:return null;
            }
        }
        public static int SelectedCharacterNative(object hacker)
        {if(!IsScumm(hacker))return -2;var ui=ReadNativeUiSelection(hacker);return ui==null?-1:ui.ActiveIndex;}
        static MainState NativeLocationMain(int action)
        {
            switch(action)
            {
                case 0:return MainState.Bank;
                case 1:return MainState.Shop;
                case 2:return MainState.MageGuild;
                case 3:return MainState.Tavern;
                case 4:return MainState.Temple;
                case 5:return MainState.Training;
                default:return MainState.Unknown;
            }
        }
        public static bool SetShopItemNative(object hacker,object value)
        {
            var target=hacker as MM45MemoryHacker;var item=value as ShopItem;
            if(target==null||item==null||!(item.Item is MM45Item))return false;
            var s=Current(target);var ui=ReadNativeUiSelection(target);
            if(s==null||ui==null)return false;
            long offset=item.Offset;var memory=target.Memory;
            if(ui.LocationAction==1)
            {
                var current=((MM45Item)item.Item).GetMemoryBytes();
                return current.Length==4&&WriteCurrentShopItem(target,s,offset-memory.CurrentStoreWeapons,current,item);
            }
            // Only persistent stock entries, aligned to their four-byte record.
            bool cloud=offset>=memory.CloudsideStore1&&offset<=memory.CloudsideStore1+572&&(offset-memory.CloudsideStore1)%4==0;
            bool dark=offset>=memory.DarksideStore1&&offset<=memory.DarksideStore1+572&&(offset-memory.DarksideStore1)%4==0;
            if(!cloud&&!dark)return false;
            var bytes=((MM45Item)item.Item).GetMemoryBytes();long written;
            return bytes.Length==4&&WriteVirtual(s.Handle,(ulong)(Marker+offset),bytes,4,out written)&&written==4;
        }
        public static void ApplyNativeUiSelection(object hacker,object value)
        {
            var state=value as MM45GameState;if(state==null)return;var ui=ReadNativeUiSelection(hacker);
            if(ui==null||state.States==null||state.States.Length<2||state.States[0]!=ui.Mode||state.States[1]!=ui.GameMode)return;
            var locationMain=NativeLocationMain(ui.LocationAction);
            if(locationMain!=MainState.Unknown)
            {state.Main=locationMain;state.OriginalMain=state.Main;state.InShop=ui.LocationAction==1;}
            if(ui.Dismiss){state.Main=state.OriginalMain=MainState.Dismiss;return;}
            if(state.States.Length>2&&state.States[2]==2&&(ui.CharacterInfo||ui.Inventory||ui.PrimaryDialog||ui.SpellList))state.InCombat=true;
            if(ui.Inventory&&(ui.Mode==1||ui.Mode==2||ui.Mode==10))
            {
                state.Main=MainState.Inventory;state.OriginalMain=state.Main;state.Inspecting=true;
                // The selected item category is a local ItemsDialog variable;
                // do not invent Weapons/Armor/Accessories/Miscellaneous here.
                state.Subscreen=Subscreen.InventoryMain;
            }
            else if(ui.Mode==10&&ui.CharacterInfo)
            {state.Main=MainState.CharacterScreen;state.OriginalMain=state.Main;state.Inspecting=true;state.Subscreen=Subscreen.Character;}
            if(IsNativeSpellSelection(ui)&&state.Location!=null)
            {
                state.Main=MainState.SelectSpell;state.OriginalMain=state.Main;state.Inspecting=false;
                state.IsCaster=new bool[state.Location.NumChars];if(ui.ActiveIndex<state.IsCaster.Length)state.IsCaster[ui.ActiveIndex]=ui.CanCast;
            }
            if(ui.ActiveIndex>=0)
            {
                state.ActingPosition=state.ActingCharAddress=ui.ActiveIndex;
                if(ui.LocationAction<0&&(ui.PrimaryDialog||ui.SpellList))state.ActingCaster=ui.ActiveIndex;
            }
            int spellPhase=NativeSpellDialogPhase(ui);
            if(spellPhase>=2&&ui.SpellCaster>=0&&state.Location!=null){
                state.ActingPosition=state.ActingCharAddress=state.ActingCombatChar=state.ActingCaster=ui.SpellCaster;state.IsCaster=new bool[state.Location.NumChars];if(ui.SpellCaster<state.IsCaster.Length)state.IsCaster[ui.SpellCaster]=ui.SpellCasterCanCast;
                // The legacy API has one parameter/target-selection state.
                // Keep native target vs element detail in NativeSpellDialog.
                state.Main=spellPhase==4?MainState.SelectTownPortal:MainState.SelectSpellTarget;state.OriginalMain=state.Main;state.Inspecting=false;
            }
        }
        public static void ApplyNativePartySelection(object hacker,object value)
        {
            var party=value as MM45PartyInfo;if(party==null)return;
            int selected=SelectedCharacterNative(hacker);if(selected>=0&&selected<party.NumChars)party.ActingChar=(byte)selected;
            var ui=ReadNativeUiSelection(hacker);
            if(ui!=null&&ui.ActiveIndex>=0&&ui.ActiveIndex<party.NumChars&&ui.LocationAction<0&&(ui.PrimaryDialog||ui.SpellList))party.ActingCaster=(byte)ui.ActiveIndex;
            if(ui!=null&&NativeSpellDialogPhase(ui)>=2&&ui.SpellCaster>=0&&ui.SpellCaster<party.NumChars)party.ActingChar=party.ActingCombatChar=party.ActingCaster=(byte)ui.SpellCaster;
        }
    }
}

