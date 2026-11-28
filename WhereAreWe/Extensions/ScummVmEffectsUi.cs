using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using WhereAreWe;
namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        static bool EffectValueEditable(MMEffectTag tag)
        {return tag!=null&&tag.Value>=0&&tag.Value<=(tag.BytesPerValue==2?65535:255);}
        public static bool NativeEffectEditBlocked(object value)
        {
            var control=value as ActiveEffectsControl;if(control==null)return false;
            var main=typeof(HackerBasedUserControl).GetField("m_main",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(control) as IMain;
            if(main==null||main.Hacker==null||!IsScumm(main.Hacker))return false;
            var list=(ListView)typeof(ActiveEffectsControl).GetField("lvActiveEffects",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(control);
            return list.FocusedItem!=null&&!EffectValueEditable(list.FocusedItem.Tag as MMEffectTag);
        }
        public static void ApplyNativeEffectMenu(object value)
        {
            var control=value as ActiveEffectsControl;if(control==null)return;
            var menu=(ToolStripMenuItem)typeof(ActiveEffectsControl).GetField("miActiveEdit",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(control);
            if(NativeEffectEditBlocked(value))
            {
                menu.Enabled=false;
                menu.ToolTipText=GermanUi.IsGerman
                    ? "Dieser Wert wird vollständig angezeigt, überschreitet aber den Zahlenbereich des Editors. Der Effekt kann weiterhin entfernt werden."
                    : "The full value is shown, but it exceeds the editor's range. You can still remove the effect.";
            }
            else menu.ToolTipText="";
        }
        static IMain NativeEffectsMain(ActiveEffectsControl control){var main=control==null?null:typeof(HackerBasedUserControl).GetField("m_main",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(control) as IMain;return main!=null&&main.Hacker!=null&&IsScumm(main.Hacker)?main:null;}
        static MMEffectTag CopyEffectTag(MMEffectTag tag){return tag==null?null:new MMEffectTag(tag.Effect,tag.EffectText,tag.Enabled,tag.Value,tag.BytesPerValue){Index=tag.Index};}
        static Dictionary<MMEffects,MMEffectTag> ActiveEffectChoices(Dictionary<MMEffects,MMEffectTag> tags){var result=new Dictionary<MMEffects,MMEffectTag>();foreach(var pair in tags)if(pair.Value!=null&&pair.Value.Enabled)result.Add(pair.Key,CopyEffectTag(pair.Value));return result;}
        static Dictionary<MMEffects,MMEffectTag> ChangedEffectChoices(Dictionary<MMEffects,MMEffectTag> original,Dictionary<MMEffects,MMEffectTag> selected){
            if(original==null||selected==null)return null;var result=new Dictionary<MMEffects,MMEffectTag>();foreach(var pair in selected){MMEffectTag before;if(pair.Value==null||pair.Key!=pair.Value.Effect||!original.TryGetValue(pair.Key,out before))return null;if(before.Enabled!=pair.Value.Enabled)result.Add(pair.Key,CopyEffectTag(pair.Value));}return result;
        }
        static void FinishNativeEffectAction(ActiveEffectsControl control,IMain main,bool success){
            typeof(ActiveEffectsControl).GetField("m_lastEffects",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(control,null);var fresh=((MM45MemoryHacker)main.Hacker).GetActiveEffects();if(fresh!=null)control.UpdateUI(fresh);
            if(!success)MessageBox.Show(control.FindForm(),
                GermanUi.IsGerman ? "Die Änderung konnte nicht übernommen werden. Die Anzeige wurde aus dem Spiel neu gelesen."
                    : "The change could not be applied. The display has been refreshed from the game.",
                GermanUi.IsGerman ? "ScummVM: Aktive Effekte" : "ScummVM: Active effects",
                MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        public static bool HandleNativeEffectEdit(object value){
            var control=value as ActiveEffectsControl;var main=NativeEffectsMain(control);if(main==null)return false;if(!WritesEnabled()||NativeEffectEditBlocked(control))return true;
            var list=(ListView)typeof(ActiveEffectsControl).GetField("lvActiveEffects",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(control);var tag=list.FocusedItem==null?null:list.FocusedItem.Tag as MMEffectTag;if(tag==null)return true;var proposed=CopyEffectTag(tag);
            using(var dialog=new AttributeEditForm()){dialog.Attribute=tag.BytesPerValue==2?new EditableAttribute((ushort)tag.Value):new EditableAttribute((byte)tag.Value);if(dialog.ShowDialog(control.FindForm())!=DialogResult.OK)return true;proposed.Value=tag.BytesPerValue==2?dialog.Attribute.UShorts[0]:dialog.Attribute.Bytes[0];FinishNativeEffectAction(control,main,SetActiveEffectsNative(main.Hacker,new Dictionary<MMEffects,MMEffectTag>{{proposed.Effect,proposed}}));}return true;
        }
        public static bool HandleNativeEffectRemove(object value){
            var control=value as ActiveEffectsControl;var main=NativeEffectsMain(control);if(main==null)return false;if(!WritesEnabled())return true;var list=(ListView)typeof(ActiveEffectsControl).GetField("lvActiveEffects",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(control);var tag=list.FocusedItem==null?null:list.FocusedItem.Tag as MMEffectTag;if(tag==null)return true;var proposed=CopyEffectTag(tag);proposed.Enabled=false;proposed.Value=0;FinishNativeEffectAction(control,main,SetActiveEffectsNative(main.Hacker,new Dictionary<MMEffects,MMEffectTag>{{proposed.Effect,proposed}}));return true;
        }
        public static bool HandleNativeEffectAdd(object value){
            var control=value as ActiveEffectsControl;var main=NativeEffectsMain(control);if(main==null)return false;if(!WritesEnabled())return true;
            var current=((MM45MemoryHacker)main.Hacker).GetActiveEffects();if(current==null){FinishNativeEffectAction(control,main,false);return true;}var tags=MMEffectTag.GetEffects(current,main.Hacker.Game);var selected=ActiveEffectChoices(tags);
            using(var dialog=new MMEffectsEditForm()){dialog.SetMain(main,WindowType.Effects);dialog.Effects=selected;if(dialog.ShowDialog(control.FindForm())!=DialogResult.OK)return true;var changes=ChangedEffectChoices(tags,dialog.Effects);FinishNativeEffectAction(control,main,changes!=null&&SetActiveEffectsNative(main.Hacker,changes));}return true;
        }
    }
}
