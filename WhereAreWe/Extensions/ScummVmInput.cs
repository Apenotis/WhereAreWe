using System.Reflection;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using WhereAreWe;

namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        [DllImport("user32.dll",EntryPoint="PostMessageW",SetLastError=true)]static extern bool PostNativeKey(IntPtr window,uint message,IntPtr key,IntPtr flags);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
        [DllImport("user32.dll")]static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll")]static extern uint MapVirtualKeyEx(uint key,uint kind,IntPtr layout);
        static bool NativeKeyAllowed(Keys key)
        {return key>=Keys.F1&&key<=Keys.F6||key>=Keys.A&&key<=Keys.Z||key>=Keys.D0&&key<=Keys.D9||key==Keys.Enter||key==Keys.Escape||key==Keys.Back||key==Keys.Tab||key==Keys.Space||key==Keys.OemMinus||key==Keys.OemQuotes||key==Keys.OemQuestion||key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down||key==Keys.Prior||key==Keys.Next;}
        static uint NativeKeyFlags(Keys key,uint scan,bool up)
        {
            if(!NativeKeyAllowed(key)||(scan&255)==0||(scan&255)>127)return 0;
            uint flags=1|((scan&255)<<16);
            // MapVirtualKeyEx can return 4B/4D for arrows without the E0 prefix.
            // Omitting this bit turns them into keypad strafe keys in Xeen.
            if(key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down||key==Keys.Prior||key==Keys.Next||(scan&0xff00)==0xe000)flags|=1u<<24;
            return up?flags|0xc0000000:flags;
        }
        public static bool SendNativeKeys(object hacker,Keys[] keys,int delay)
        {return SendNativeKeysGuarded(hacker,keys,delay,null);}
        static bool SendNativeKeysGuarded(object hacker,Keys[] keys,int delay,Func<bool> guard)
        {
            if(!IsScumm(hacker)||keys==null||keys.Length==0||keys.Length>32||delay<0||delay>250)return false;
            foreach(var key in keys)if(!NativeKeyAllowed(key))return false;
            var context=Current(hacker);if(context==null)return false;
            try
            {
                var process=(Process)Field("m_processGame").GetValue(hacker);
                if(!Supported(process))return false;
                process.Refresh();var window=process.MainWindowHandle;uint owner;
                uint thread=GetWindowThreadProcessId(window,out owner);
                if(window==IntPtr.Zero||thread==0||owner!=(uint)process.Id||process.MainWindowTitle.IndexOf("Xeen",StringComparison.OrdinalIgnoreCase)<0)return false;
                var scans=new uint[keys.Length];var layout=GetKeyboardLayout(thread);
                for(int i=0;i<keys.Length;i++){scans[i]=MapVirtualKeyEx((uint)keys[i],4,layout);if(NativeKeyFlags(keys[i],scans[i],false)==0)return false;}
                for(int i=0;i<keys.Length;i++)
                {
                    if(guard!=null&&!guard())return false;
                    if(process.HasExited||!SameReadContext(context,Current(hacker),false)||GetWindowThreadProcessId(window,out owner)==0||owner!=(uint)process.Id)return false;
                    uint down=NativeKeyFlags(keys[i],scans[i],false),up=NativeKeyFlags(keys[i],scans[i],true);
                    bool pressed=PostNativeKey(window,0x100,new IntPtr((int)keys[i]),new IntPtr(unchecked((int)down)));
                    // Always attempt the matching release, including after a
                    // failed enqueue. Never release modifiers in other apps.
                    bool released=PostNativeKey(window,0x101,new IntPtr((int)keys[i]),new IntPtr(unchecked((int)up)));
                    if(!pressed||!released)return false;
                    if(i+1<keys.Length)Thread.Sleep(Math.Max(30,delay));
                }
                return true;
            }
            catch(InvalidOperationException){return false;}
            catch(System.ComponentModel.Win32Exception){return false;}
        }
        // ScummVM pages are ten entries from the top, including a short final
        // page. The DOSBox plan's bottom-alignment adjustment must not be used.
        static Keys[] NativeSpellSelectionPlan(int characterClass,byte[] known,int spellIndex)
        {
            int start=characterClass==1||characterClass==3?0:characterClass==2||characterClass==4?39:characterClass==8||characterClass==9?78:-1;
            if(start<0||known==null||known.Length!=39||spellIndex<start||spellIndex>=start+39)return null;
            int slot=spellIndex-start,rank=0;
            for(int i=0;i<known.Length;i++){if(known[i]>1)return null;if(i<slot&&known[i]!=0)rank++;}
            if(known[slot]==0)return null;
            var keys=new System.Collections.Generic.List<Keys>();
            for(int i=0;i<4;i++)keys.Add(Keys.Prior);
            for(int i=0;i<rank/10;i++)keys.Add(Keys.Next);
            keys.Add(rank%10==9?Keys.D0:Keys.D1+rank%10);
            keys.Add(Keys.Enter);return keys.ToArray();
        }
        static bool SameNativeSpellName(State state,long character,byte[] expected){var current=NativeString(state,character,255);return current!=null&&expected!=null&&SameBytes(current,expected);}
        static bool NativeSpellStartReady(NativeUiSelection ui,int actor)
        {
            if(actor<0||actor>=6||ui==null||ui.GameMode!=0||ui.LocationAction>=0||ui.Inventory||ui.CharacterInfo||ui.Dismiss||ui.SpellTarget||ui.SpellElement||ui.TownPortal||ui.SpellMessage||ui.InputActive)return false;
            if(ui.BattleDialog)return ui.PrimaryDialog&&(ui.Mode==2||ui.Mode==3)&&ui.ActiveIndex==actor&&ui.CanCast;
            if(!ui.PrimaryDialog)return ui.Mode==1&&ui.ActiveIndex==-1&&!ui.SpellList;
            return (ui.Mode==1||ui.Mode==3)&&ui.ActiveIndex>=0&&(!ui.SpellList||ui.ActiveIndex==actor);
        }
        static bool NativeSpellCastReady(NativeUiSelection ui,int actor)
        {return actor>=0&&ui!=null&&NativeSpellStartReady(ui,actor)&&IsNativeSpellSelection(ui)&&ui.PrimaryDialog&&ui.ActiveIndex==actor&&ui.CanCast&&!ui.InputActive;}
        static bool NativeSpellListReady(NativeUiSelection ui,int actor)
        {return NativeSpellCastReady(ui,actor)&&ui.SpellList;}
        // Open the spell dialog (C), select its actor (F1-F6) and open Neu
        // when needed. These are preparation keys, never the German cast key Z.
        public static bool SelectNativeSpell(object hacker,int actor,int spellIndex,byte[] expectedKnown)
        {return SelectNativeSpellInContext(hacker,actor,spellIndex,expectedKnown,null,null,null);}
        static bool NativeSpellSelectionContextMatches(bool? expectedBattle,NativeSpellTurnSnapshot expectedTurn,bool inBattle,NativeSpellTurnSnapshot turn)
        {
            return !expectedBattle.HasValue||expectedBattle.Value==inBattle&&(!inBattle||NativeSpellTurnUnchanged(expectedTurn,turn));
        }
        static bool SelectNativeSpellInContext(object hacker,int actor,int spellIndex,byte[] expectedKnown,State expectedState,bool? expectedBattle,NativeSpellTurnSnapshot expectedTurn)
        {
            if(!IsScumm(hacker)||expectedKnown==null||expectedKnown.Length!=39)return false;
            expectedKnown=(byte[])expectedKnown.Clone();
            var state=Current(hacker);if(state==null||actor<0||actor>=state.Count||!NativeSpellStartReady(ReadNativeUiSelection(hacker),actor))return false;
            if(expectedState!=null&&!SameReadContext(expectedState,state,true))return false;
            var entryUi=ReadNativeUiSelection(hacker);if(entryUi==null)return false;
            bool inBattle=entryUi.BattleDialog;var turn=inBattle?ReadNativeSpellTurn(hacker,actor):null;if(inBattle&&turn==null)return false;
            if(!NativeSpellSelectionContextMatches(expectedBattle,expectedTurn,inBattle,turn))return false;
            long character=state.Characters+actor*1144;
            var classBytes=new byte[4];var book=new byte[39];var name=NativeString(state,character,255);
            if(name==null||!Read(state.Handle,character+52,classBytes)||!Read(state.Handle,character+716,book)||!SameBytes(book,expectedKnown))return false;
            int characterClass=I(classBytes,0),start=characterClass==1||characterClass==3?0:characterClass==2||characterClass==4?39:78;
            var plan=NativeSpellSelectionPlan(characterClass,book,spellIndex);if(plan==null)return false;
            Func<bool> sameActor=delegate {
                var current=Current(hacker);var checkClass=new byte[4];var checkBook=new byte[39];var hasSpells=new byte[1];
                var ui=ReadNativeUiSelection(hacker);
                return ui!=null&&ui.BattleDialog==inBattle&&(inBattle?NativeSpellTurnUnchanged(turn,ReadNativeSpellTurn(hacker,actor)):ui.Mode!=2)&&SameReadContext(state,current,true)&&Read(state.Handle,character+52,checkClass)&&SameBytes(classBytes,checkClass)&&Read(state.Handle,character+716,checkBook)&&SameBytes(book,checkBook)&&Read(state.Handle,character+764,hasSpells)&&hasSpells[0]==1&&SameNativeSpellName(state,character,name);
            };
            var initialUi=ReadNativeUiSelection(hacker);
            if(!NativeSpellStartReady(initialUi,actor)||!sameActor())return false;
            if(!initialUi.PrimaryDialog){
                if(!SendNativeKeysGuarded(hacker,new[]{Keys.C},100,delegate{var ui=ReadNativeUiSelection(hacker);return sameActor()&&NativeSpellStartReady(ui,actor)&&!ui.PrimaryDialog;}))return false;
                bool opened=false;
                for(int i=0;i<40;i++){
                    Thread.Sleep(30);if(!sameActor())return false;
                    var ui=ReadNativeUiSelection(hacker);if(!NativeSpellStartReady(ui,actor))return false;
                    if(ui.PrimaryDialog){opened=true;break;}
                }
                if(!opened)return false;
            }
            var casterUi=ReadNativeUiSelection(hacker);
            if(!NativeSpellStartReady(casterUi,actor)||!casterUi.PrimaryDialog)return false;
            if(casterUi.ActiveIndex!=actor){
                if(!SendNativeKeysGuarded(hacker,new[]{Keys.F1+actor},100,delegate{var ui=ReadNativeUiSelection(hacker);return sameActor()&&NativeSpellStartReady(ui,actor)&&ui.PrimaryDialog&&!ui.SpellList;}))return false;
                bool switched=false;
                for(int i=0;i<40;i++){
                    Thread.Sleep(30);if(!sameActor())return false;
                    var ui=ReadNativeUiSelection(hacker);if(!NativeSpellStartReady(ui,actor)||!ui.PrimaryDialog)return false;
                    if(ui.ActiveIndex==actor&&ui.CanCast){switched=true;break;}
                }
                if(!switched)return false;
            }
            if(!NativeSpellListReady(ReadNativeUiSelection(hacker),actor)){
                // Only one Neu command. Do not blindly retry an input whose
                // effect could have arrived after the acknowledgement timeout.
                if(!SendNativeKeysGuarded(hacker,new[]{Keys.N},100,delegate{var ui=ReadNativeUiSelection(hacker);return sameActor()&&NativeSpellCastReady(ui,actor)&&!ui.SpellList;}))return false;
                bool opened=false;
                for(int i=0;i<40;i++){
                    Thread.Sleep(30);if(!sameActor())return false;
                    var opening=ReadNativeUiSelection(hacker);
                    if(!NativeSpellCastReady(opening,actor))return false;
                    if(opening.SpellList){opened=true;break;}
                }
                if(!opened)return false;
            }
            if(!SendNativeKeysGuarded(hacker,plan,100,delegate{return sameActor()&&NativeSpellListReady(ReadNativeUiSelection(hacker),actor);}))return false;
            for(int i=0;i<40;i++){
                Thread.Sleep(30);if(!sameActor())return false;
                var ui=ReadNativeUiSelection(hacker);var selected=new byte[1];
                if(NativeSpellCastReady(ui,actor)&&!ui.SpellList&&Read(state.Handle,character+765,selected)&&selected[0]==spellIndex-start)return true;
            }
            return false;
        }
        static readonly BindingFlags SpellFields=BindingFlags.Instance|BindingFlags.NonPublic;
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ToolStripMenuItem,SpellInputLabel> SpellInputLabels=new System.Runtime.CompilerServices.ConditionalWeakTable<ToolStripMenuItem,SpellInputLabel>();
        sealed class SpellInputLabel {public string Text,Tip;}
        static MemoryHacker SpellInputHacker(SpellReferenceForm form)
        {
            var main=typeof(HackerBasedForm).GetField("m_main",SpellFields).GetValue(form) as IMain;
            return main==null?null:main.Hacker;
        }
        static bool NativeSpellFormRequest(SpellReferenceForm form,out int actor,out MM45Spell spell,out byte[] known)
        {
            actor=-1;spell=null;known=null;if(form==null)return false;
            var type=typeof(SpellReferenceForm);var character=type.GetField("m_character",SpellFields).GetValue(form) as MM45Character;
            var tag=type.GetMethod("GetSelectedSpell",SpellFields).Invoke(form,null) as SpellTag;
            var info=type.GetField("m_lastSpellinfo",SpellFields).GetValue(form) as MM45SpellInfo;
            var hacker=SpellInputHacker(form);var state=Current(hacker);
            actor=(int)type.GetField("m_lastChar",SpellFields).GetValue(form);
            spell=tag==null?null:tag.Spell as MM45Spell;
            if(state==null||character==null||spell==null||info==null||info.Game==null||info.Game.Location==null||info.Game.Location.MapIndex!=state.Map+state.Side*256||actor<0||actor>=state.Count)return false;
            var nativeName=NativeString(state,state.Characters+actor*1144,255);
            if(nativeName==null||System.Text.Encoding.GetEncoding(850).GetString(nativeName)!=character.Name)return false;
            known=typeof(KnownSpells).GetField("RawBytes",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(character.Spells) as byte[];
            var nativeClass=new byte[4];var nativeBook=new byte[39];var nativeCaster=new byte[1];
            return known!=null&&Read(state.Handle,state.Characters+actor*1144+764,nativeCaster)&&nativeCaster[0]==1&&Read(state.Handle,state.Characters+actor*1144+52,nativeClass)&&I(nativeClass,0)==(int)character.Class&&Read(state.Handle,state.Characters+actor*1144+716,nativeBook)&&SameBytes(known,nativeBook)&&NativeSpellSelectionPlan(I(nativeClass,0),known,(int)spell.Index)!=null&&NativeSpellStartReady(ReadNativeUiSelection(hacker),actor);
        }
        public static bool HandleNativeSpellPreselection(object value)
        {
            var form=value as SpellReferenceForm;if(form==null)return false;
            var hacker=SpellInputHacker(form);if(!IsScumm(hacker))return false;
            int actor;MM45Spell spell;byte[] known;
            if(!NativeSpellFormRequest(form,out actor,out spell,out known)||!SelectNativeSpell(hacker,actor,(int)spell.Index,known))
                MessageBox.Show(form,
                    GermanUi.IsGerman ? "Die Vorwahl wurde nicht bestätigt. Bitte Charakter, bekannten Zauber und aktuellen Spielzustand prüfen. Andere Spielabfragen bitte zuerst schließen. Es wurde kein Wirkungsbefehl gesendet."
                        : "Spell selection was not confirmed. Check the character, known spell, and current game state. Close any other prompts in the game first. No cast command was sent.",
                    GermanUi.IsGerman ? "ScummVM: Zaubervorwahl" : "ScummVM: Spell selection",
                    MessageBoxButtons.OK,MessageBoxIcon.Information);
            return true;
        }
        public static void ApplyNativeSpellInputMenu(object value)
        {
            var form=value as SpellReferenceForm;if(form==null)return;
            var hacker=SpellInputHacker(form);bool native=hacker!=null&&IsScumm(hacker);
            SetSpellInputAvailability(form,native);
            ApplyNativeSpellCastMenu(form,native);
            if(native){int actor;MM45Spell spell;byte[] known;var item=typeof(SpellReferenceForm).GetField("miCtxSendSpellKeys",SpellFields).GetValue(form) as ToolStripMenuItem;if(item!=null)item.Enabled=NativeSpellFormRequest(form,out actor,out spell,out known);}
        }
        static void SetSpellInputAvailability(object form,bool native)
        {
            var item=form.GetType().GetField("miCtxSendSpellKeys",SpellFields).GetValue(form) as ToolStripMenuItem;
            if(item==null)return;
            var original=SpellInputLabels.GetValue(item,delegate(ToolStripMenuItem key){return new SpellInputLabel{Text=key.Text,Tip=key.ToolTipText};});
            item.Enabled=!native;
            item.Text=native?(GermanUi.IsGerman?"Im Spiel vorwählen (ohne Wirken)":"Preselect in game (without casting)"):original.Text;
            item.ToolTipText=native?(GermanUi.IsGerman
                ?"ScummVM: Wählt den Charakter und den bekannten Zauber im Spiel vor. Schließe vorher andere Spielabfragen."
                :"ScummVM: Preselects the character and known spell in the game. Close other game prompts first."):original.Tip;
        }
    }
}
