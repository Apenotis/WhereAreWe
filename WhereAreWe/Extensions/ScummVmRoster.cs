using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using WhereAreWe;

namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        const string NativeRosterName="ScummVM-WorldOfXeen.live";
        static readonly ConditionalWeakTable<object,NativeRosterFile> NativeRosters=new ConditionalWeakTable<object,NativeRosterFile>();
        static WeakReference nativeRosterOwner;
        [ThreadStatic] static object modalRosterOwner;
        sealed class RosterSnapshot
        {
            public State Active,Layout;public byte[][] NativeRows,Rows;public int[] ActiveIds;
        }
        static State RosterLayout(State active,long characters)
        {return new State{X=active.X,Y=active.Y,Direction=active.Direction,Map=active.Map,Side=active.Side,Count=30,Party=active.Party,Characters=characters,MapAddress=active.MapAddress,Handle=active.Handle};}
        static RosterSnapshot ReadRoster(object hacker)
        {
            var active=Current(hacker);if(active==null)return null;
            var header=new byte[16];if(!Read(active.Handle,active.Party+7880,header)||I(header,4)!=30||I(header,0)<30||I(header,0)>1024)return null;
            long pointer=BitConverter.ToInt64(header,8);if(pointer==0)return null;
            var snapshot=new RosterSnapshot{Active=active,Layout=RosterLayout(active,pointer),NativeRows=new byte[30][],Rows=new byte[30][],ActiveIds=new int[active.Count]};
            for(int i=0;i<30;i++)
            {var bytes=PackCharacter(snapshot.Layout,i,true);if(bytes==null)return null;snapshot.NativeRows[i]=bytes;snapshot.Rows[i]=(byte[])bytes.Clone();}
            var seen=new HashSet<int>();
            for(int i=0;i<active.Count;i++)
            {
                var idBytes=new byte[4];if(!Read(active.Handle,active.Characters+i*1144+1136,idBytes))return null;
                int id=I(idBytes,0);if(id<0||id>=30||!seen.Add(id))return null;
                var bytes=PackCharacter(active,i);if(bytes==null)return null;snapshot.ActiveIds[i]=id;snapshot.Rows[id]=bytes;
            }
            return snapshot;
        }
        static bool SaveRosterRows(object hacker,Dictionary<int,byte[]> replacements,Dictionary<int,int> remap,string action,RosterSnapshot expected=null)
        {
            if(!WritesEnabled())return false;var snapshot=ReadRoster(hacker);if(snapshot==null)return false;
            if(expected!=null)
            {
                if(snapshot.Active.Handle!=expected.Active.Handle||snapshot.Active.Party!=expected.Active.Party||
                   snapshot.Layout.Characters!=expected.Layout.Characters||snapshot.Active.Count!=expected.Active.Count)return false;
                for(int i=0;i<snapshot.Active.Count;i++)if(snapshot.ActiveIds[i]!=expected.ActiveIds[i])return false;
                for(int i=0;i<30;i++)if(!SameBytes(snapshot.Rows[i],expected.Rows[i]))return false;
            }
            var changes=new List<Change>();
            foreach(var entry in replacements)
            {
                if(entry.Key<0||entry.Key>=30||entry.Value==null||entry.Value.Length!=354)return false;
                if(!PlanCharacter(snapshot.Layout,entry.Key,snapshot.NativeRows[entry.Key],entry.Value,changes))return false;
            }
            for(int i=0;i<snapshot.Active.Count;i++)
            {
                int oldId=snapshot.ActiveIds[i],newId=oldId;
                if(remap!=null&&!remap.TryGetValue(oldId,out newId))return false;
                if(newId<0||newId>=24)return false; // Only the first 24 slots have native portrait resources.
                byte[] desired;
                if(replacements.TryGetValue(newId,out desired))
                {
                    if(desired[0]==0||!PlanCharacter(snapshot.Active,i,PackCharacter(snapshot.Active,i),desired,changes))return false;
                }
                if(newId!=oldId)
                {
                    changes.Add(new Change(snapshot.Active.Characters+i*1144+1136,BitConverter.GetBytes(newId)));
                    // Preserve the original positional-portrait semantics when the roster is reordered.
                    long portrait=Pointer(snapshot.Active.Handle,snapshot.Layout.Characters+newId*1144+1128);
                    if(portrait==0)return false;
                    changes.Add(new Change(snapshot.Active.Characters+i*1144+1128,BitConverter.GetBytes(portrait)));
                }
            }
            var check=new byte[16];if(!Read(snapshot.Active.Handle,snapshot.Active.Party+7880,check)||I(check,4)!=30||BitConverter.ToInt64(check,8)!=snapshot.Layout.Characters)return false;
            return changes.Count==0||Commit(hacker,snapshot.Active,action,changes);
        }
        sealed class NativeRosterCharacter:MM45CharAndBytes
        {
            public NativeRosterCharacter(byte[] bytes,int position):base(bytes,0,position){}
            public override bool Display{get{return Char!=null&&!string.IsNullOrWhiteSpace(Char.Name);}}
        }
        sealed class NativeRosterFile:RosterFile
        {
            readonly object hacker;
            public NativeRosterFile(object owner)
            {hacker=owner;Game=GameNames.MightAndMagic45;FileName=NativeRosterName;Refresh();}
            public override int ExpectedSize{get{return 30*354;}}
            public bool Refresh()
            {
                var snapshot=ReadRoster(hacker);Valid=snapshot!=null;if(!Valid)return false;
                var entries=new List<CharAndBytes>(30);m_bytesRoster=new byte[30*354];
                for(int i=0;i<30;i++){Buffer.BlockCopy(snapshot.Rows[i],0,m_bytesRoster,i*354,354);entries.Add(new NativeRosterCharacter(snapshot.Rows[i],i));}
                Chars=entries;return true;
            }
            public override byte[] LoadCharBytes(int position)
            {
                if(position<0||position>=30)return null;var snapshot=ReadRoster(hacker);if(snapshot==null)return null;
                return (byte[])snapshot.Rows[position].Clone();
            }
            public override int SaveCharBytes(int position)
            {
                if(Chars==null||position<0||position>=Chars.Count)return -1;
                return SaveCharBytes(position,Chars[position].Town,Chars[position].Bytes);
            }
            public override int SaveCharBytes(int position,int town,byte[] bytes)
            {
                if(position<0||position>=30||bytes==null||bytes.Length!=354)return -1;
                if(!SaveRosterRows(hacker,new Dictionary<int,byte[]>{{position,(byte[])bytes.Clone()}},null,"RosterChar-"+position))return -1;
                Refresh();return position;
            }
            public override bool Save(ListView characters)
            {
                if(!WritesEnabled()||characters==null||characters.Items.Count>30)return false;
                var snapshot=ReadRoster(hacker);if(snapshot==null)return false;
                var replacements=new Dictionary<int,byte[]>();var remap=new Dictionary<int,int>();int destination=0;bool moved=false;
                var originalOrder=new List<int>();
                for(int i=0;i<snapshot.Rows.Length;i++)
                    if(new NativeRosterCharacter(snapshot.Rows[i],i).Display)originalOrder.Add(i);
                bool unchanged=characters.Items.Count==originalOrder.Count;
                foreach(ListViewItem item in characters.Items)
                {
                    var entry=item.Tag as CharAndBytes;
                    if(entry==null||entry.Bytes==null||entry.Bytes.Length!=354||entry.Position<0||entry.Position>=30||remap.ContainsKey(entry.Position))return false;
                    if(!SameBytes(entry.Bytes,snapshot.Rows[entry.Position]))return false;
                    unchanged=unchanged&&entry.Position==originalOrder[destination];
                    remap.Add(entry.Position,destination);replacements.Add(destination,(byte[])entry.Bytes.Clone());moved|=entry.Position!=destination;destination++;
                }
                if(unchanged)return true;
                foreach(int id in snapshot.ActiveIds){int mapped;if(!remap.TryGetValue(id,out mapped)||mapped>=24)return false;}
                for(;destination<30;destination++)replacements.Add(destination,new byte[354]);
                if(moved&&MessageBox.Show(
                    GermanUi.IsGerman ? "Die Porträts sind an Plätze in der Charakterliste gebunden. Durch Umsortieren können sich die Porträts ändern. Reihenfolge übernehmen?"
                        : "Portraits are tied to roster slots. Reordering the roster may change the portraits. Apply the new order?",
                    GermanUi.IsGerman ? "Charakterliste umsortieren" : "Reorder character roster",
                    MessageBoxButtons.YesNo,MessageBoxIcon.Exclamation)!=DialogResult.Yes)return false;
                if(!SaveRosterRows(hacker,replacements,remap,"RosterReorder",snapshot))return false;
                return Refresh();
            }
        }
        public static object CurrentRosterNative(object hacker)
        {
            if(!IsScumm(hacker))return null;
            nativeRosterOwner=new WeakReference(hacker);
            return NativeRosters.GetValue(hacker,delegate(object owner){return new NativeRosterFile(owner);});
        }
        public static bool ValidateNativeRoster(object hacker)
        {var roster=CurrentRosterNative(hacker) as NativeRosterFile;return roster!=null&&roster.Refresh();}
        public static object RosterForPath(string path)
        {
            if(string.IsNullOrEmpty(path)||!string.Equals(Path.GetFileName(path),NativeRosterName,StringComparison.OrdinalIgnoreCase))return null;
            var owner=modalRosterOwner??(nativeRosterOwner==null?null:nativeRosterOwner.Target);
            if(owner==null||!IsScumm(owner))return null;
            var roster=CurrentRosterNative(owner) as NativeRosterFile;return roster!=null&&roster.Refresh()?roster:null;
        }
        public static bool ShowNativeRoster(object owner)
        {
            var main=owner as IMain;if(main==null||main.Hacker==null||!IsScumm(main.Hacker))return false;
            var hacker=main.Hacker;
            if(!ValidateNativeRoster(hacker))return true;
            using(var form=new EditRosterForm())
            {
                form.RosterFilePath=NativeRosterName;
                NativeViewState view;
                var mapper=owner as MainForm;
                bool german=mapper!=null&&NativeViews.TryGetValue(mapper,out view)&&view.German;
                foreach(Control label in form.Controls.Find("label1",true))label.Text=german?"Partie":"Session";
                foreach(Control browse in form.Controls.Find("btnBrowse",true))browse.Enabled=false;
                foreach(Control filename in form.Controls.Find("tbFilename",true))
                    if(filename is TextBox)
                    {
                        ((TextBox)filename).ReadOnly=true;
                        filename.AccessibleName=german?"Laufende ScummVM-Partie":"Running ScummVM session";
                    }
                form.Text=german?"ScummVM-Charakterliste":"ScummVM character roster";
                if(!WritesEnabled())
                {
                    foreach(var control in form.Controls.Find("lvCharacters",true))
                    {
                        var list=control as ListView;
                        if(list==null)continue;
                        list.AllowDrop=false;
                        list.HeaderStyle=ColumnHeaderStyle.Nonclickable;
                    }
                    form.Text+=german?" (schreibgeschützt)":" (read-only)";
                }
                object priorOwner=modalRosterOwner;
                modalRosterOwner=hacker;
                try{form.ShowDialog(owner as IWin32Window);}
                finally{modalRosterOwner=priorOwner;}
            }
            return true;
        }
        static List<Item> UnpackNativeBackpack(byte[] character)
        {
            if(character==null||character.Length!=354)return null;
            var bytes=new byte[144];Buffer.BlockCopy(character,166,bytes,0,144);var backpack=new MM45BackpackBytes(bytes);var result=new List<Item>();int index=0;
            foreach(byte[,] rows in backpack.All)
                for(int i=0;i<9;i++,index++)if(rows[i,0]!=0||rows[i,1]!=0)
                {var item=MM45Item.Create(bytes,backpack.GetType(rows),index*4);item.MemoryIndex=index;result.Add(item);}
            return result;
        }
        public static object GetNativeRosterBackpack(object hacker,int position)
        {var roster=CurrentRosterNative(hacker) as NativeRosterFile;return roster==null?null:UnpackNativeBackpack(roster.LoadCharBytes(position));}
        public static int SetNativeRosterBackpack(object hacker,int position,object value)
        {
            if(position<0||position>=30)return (int)SetBackpackResult.InvalidPosition;
            var roster=CurrentRosterNative(hacker) as NativeRosterFile;if(roster==null)return (int)SetBackpackResult.InvalidFile;
            var items=value as List<Item>;if(items==null)return (int)SetBackpackResult.LoadCharFailure;
            var backpack=MM45BackpackBytes.Create(items);if(backpack.ItemCount!=items.Count)return (int)SetBackpackResult.InsufficientSpace;
            var bytes=roster.LoadCharBytes(position);if(bytes==null)return (int)SetBackpackResult.LoadCharFailure;
            Buffer.BlockCopy(backpack.GetBytes(),0,bytes,166,144);
            return roster.SaveCharBytes(position,1,bytes)>=0?(int)SetBackpackResult.Success:(int)SetBackpackResult.LoadCharFailure;
        }
        static byte[] InventoryTemplate()
        {
            var resources=typeof(MemoryHacker).Assembly.GetType("WhereAreWe.Properties.Resources");
            var property=resources.GetProperty("MM45InventoryChar",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
            var bytes=property==null?null:property.GetValue(null,null) as byte[];return bytes==null?null:(byte[])bytes.Clone();
        }
        public static int StoreNativeRosterBag(object hacker,object value)
        {
            var bag=value as ItemBag;var snapshot=ReadRoster(hacker);if(bag==null||snapshot==null||!WritesEnabled())return 0;
            var queues=new Dictionary<ItemType,Queue<Item>>{{ItemType.Weapon,new Queue<Item>()},{ItemType.Armor,new Queue<Item>()},{ItemType.Accessory,new Queue<Item>()},{ItemType.Miscellaneous,new Queue<Item>()}};
            foreach(Item item in bag.Items)
            {var native=item as MM45Item;if(native==null||!queues.ContainsKey(native.Base.Type))return 0;queues[native.Base.Type].Enqueue(item);}
            var activeIds=new HashSet<int>(snapshot.ActiveIds);var replacements=new Dictionary<int,byte[]>();int stored=0;
            for(int position=29;position>=0;position--)
            {
                if(activeIds.Contains(position))continue;
                var row=snapshot.Rows[position];var character=MM45Character.Create(row,0,null,true);
                bool inventory=character!=null&&string.Equals(character.Name,"Inventory",StringComparison.OrdinalIgnoreCase);
                bool empty=row[0]==0;if(!inventory&&!empty)continue;
                var items=new List<Item>();foreach(var queue in queues.Values)for(int i=0;i<9&&queue.Count>0;i++)items.Add(queue.Dequeue());
                if(items.Count==0&&!inventory)continue;
                var after=empty?InventoryTemplate():(byte[])row.Clone();if(after==null||after.Length!=354)return 0;
                var backpack=MM45BackpackBytes.Create(items);if(backpack.ItemCount!=items.Count)return 0;
                Buffer.BlockCopy(backpack.GetBytes(),0,after,166,144);replacements.Add(position,after);stored+=items.Count;
            }
            foreach(var queue in queues.Values)if(queue.Count>0)return 0;
            if(replacements.Count==0)return 0;
            if(!SaveRosterRows(hacker,replacements,null,"RosterBag"))return 0;
            var roster=CurrentRosterNative(hacker) as NativeRosterFile;if(roster!=null)roster.Refresh();return stored;
        }
        public static int NativeRosterCount(object hacker)
        {var snapshot=ReadRoster(hacker);return snapshot==null?0:30;}
    }
}
