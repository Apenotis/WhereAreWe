using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using WhereAreWe;
namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        sealed class NativeWideInfoItem:MM45GameInfoItem
        {
            public NativeWideInfoItem(GameInfoItem original,int value):base(original.Description,value,checked((int)original.Offsets.First),DataType.Int32,0,GameInfoItem.ShowStyle.Visible){}
        }
        sealed class NativeGameInfo:MM45GameInfo
        {
            public object Owner;public int[] Counters;
            public NativeGameInfo(MM45MemoryHacker hacker,byte[] map,byte[] party,int[] counters):base(hacker,map,party){Owner=hacker;Counters=(int[])counters.Clone();}
            public override List<GameInfoItem> GetPartyItems()
            {
                var items=base.GetPartyItems();string[] names={"Levitate","Blessed","Heroism","Holy Bonus","Power Shield","Light"};
                for(int i=0;i<items.Count;i++)for(int n=0;n<names.Length;n++)
                    if(items[i].Description==names[n]&&Convert.ToInt32(items[i].Value)!=Counters[n])items[i]=new NativeWideInfoItem(items[i],Counters[n]);
                return items;
            }
        }
        public static bool UpdateNativeGameInfoView(object value,object data,bool force)
        {
            var control=value as MM345GameInformationControl;var info=data as NativeGameInfo;if(control==null||info==null)return false;
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;var type=typeof(MM345GameInformationControl);var field=type.GetField("m_lastInfo",flags);var old=field.GetValue(control) as NativeGameInfo;
            if(!force&&old!=null&&ReferenceEquals(old.Owner,info.Owner)&&SameBytes(old.Bytes,info.Bytes)&&SameCounters(old.Counters,info.Counters))return true;
            var party=(GameInfoListView)type.GetField("glvParty",flags).GetValue(control);party.UpdateUI(info.GetPartyItems());party.ShowItemToolTips=true;
            foreach(ListViewItem row in party.Items)row.ToolTipText=row.Tag is NativeWideInfoItem
                ? (GermanUi.IsGerman ? "Vollständiger Wert. Änderungen sind im Fenster für aktive Effekte möglich."
                    : "Full value. You can edit it in the Active Effects window.")
                : "";
            ((GameInfoListView)type.GetField("glvMisc",flags).GetValue(control)).UpdateUI(info.GetMiscItems());
            ((GameInfoListView)type.GetField("glvMap",flags).GetValue(control)).UpdateUI(info.GetMapItems());field.SetValue(control,info);return true;
        }
        static bool SameCounters(int[] a,int[] b)
        {if(a==null||b==null||a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;}
        public static void ApplyNativeInfoMenu(object value)
        {
            var list=value as GameInfoListView;if(list==null)return;
            var menu=(ToolStripMenuItem)typeof(GameInfoListView).GetField("miInfoEdit",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(list);
            menu.ToolTipText="";
            if(list.FocusedItem==null||!(list.FocusedItem.Tag is NativeWideInfoItem))return;
            menu.Enabled=false;
            menu.ToolTipText = GermanUi.IsGerman ? "Diesen Wert im Fenster für aktive Effekte bearbeiten."
                : "Edit this value in the Active Effects window.";
        }
        static string NativeEffectSummary(MMActiveEffects effects)
        {
            var tags=EffectTagsNative(effects,(int)GameNames.MightAndMagic45) as Dictionary<MMEffects,MMEffectTag>;var active=new List<string>();
            if(tags!=null)foreach(var tag in tags.Values)if(tag.Enabled)active.Add(tag.EffectText+(tag.Value!=0?" ("+tag.Value+")":""));
            return active.Count==0?GermanUi.Translate("Active Effects: None"):GermanUi.Translate("Active Effects: ")+string.Join(", ",active.ToArray());
        }
    }
}
