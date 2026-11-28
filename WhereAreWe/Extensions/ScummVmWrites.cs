using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using WhereAreWe;

namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool WriteProcessMemory(IntPtr handle,IntPtr address,byte[] buffer,UIntPtr length,out UIntPtr written);
        sealed class Change {public long Address;public byte[] Before,After,Expected;public Change(long address,byte[] after){Address=address;After=after;}}
        static readonly object WriteLock=new object();
        static bool WritesEnabled()
        {
            var type=typeof(MemoryHacker).Assembly.GetType("WhereAreWe.Properties.Settings");
            return (bool)type.GetProperty("EnableMemoryWrite").GetValue(type.GetProperty("Default").GetValue(null,null),null);
        }
        static bool SameBytes(byte[] left,byte[] right)
        {if(left.Length!=right.Length)return false;for(int i=0;i<left.Length;i++)if(left[i]!=right[i])return false;return true;}
        static bool Put(IntPtr handle,Change change,byte[] value)
        {UIntPtr written;return WriteProcessMemory(handle,new IntPtr(change.Address),value,new UIntPtr((uint)value.Length),out written)&&written.ToUInt64()==(ulong)value.Length;}
        // Native edits are explicit field transactions; DOS pointers remain blocked.
        // Every transaction journals the old bytes before the first mutation.
        static bool Commit(object hacker,State state,string action,List<Change> changes,Func<bool> guard=null)
        {return CommitWithStepGuard(hacker,state,action,changes,guard==null?(Func<int,bool>)null:step=>guard());}
        static bool CommitWithStepGuard(object hacker,State state,string action,List<Change> changes,Func<int,bool> stepGuard)
        {
            if(state==null||!WritesEnabled()||changes.Count==0)return false;
            lock(WriteLock)
            {
                var process=(Process)Field("m_processGame").GetValue(hacker);
                IntPtr handle=OpenProcess(0x438,false,(uint)process.Id);if(handle==IntPtr.Zero)return false;
                int applied=0;string journal=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ScummVM-Aenderungen.tsv");
                try
                {
                    var current=Snapshot(process,handle);
                    if(current==null||current.Party!=state.Party||current.Characters!=state.Characters||current.MapAddress!=state.MapAddress||current.Map!=state.Map||current.Side!=state.Side)return false;
                    var lines=new List<string>();string id=Guid.NewGuid().ToString("N");
                    if(stepGuard!=null&&!stepGuard(0))return false;
                    foreach(var change in changes)
                    {
                        change.Before=new byte[change.After.Length];if(!Read(handle,change.Address,change.Before))return false;
                        if(change.Expected!=null&&!SameBytes(change.Before,change.Expected))return false;
                        lines.Add(id+"\t"+DateTime.UtcNow.ToString("o")+"\t"+process.Id+"\t"+action+"\t"+change.Address.ToString("X")+"\t"+Convert.ToBase64String(change.Before)+"\t"+Convert.ToBase64String(change.After));
                    }
                    File.AppendAllLines(journal,lines);
                    foreach(var change in changes)
                    {
                        if(stepGuard!=null&&!stepGuard(applied))throw new IOException("Native dialog changed during edit");
                        var before=new byte[change.Before.Length];
                        if(!Read(handle,change.Address,before)||!SameBytes(before,change.Before))throw new IOException("Game state changed during edit");
                        applied++;if(!Put(handle,change,change.After))throw new IOException("Native write incomplete");
                        var check=new byte[change.After.Length];if(!Read(handle,change.Address,check)||!SameBytes(check,change.After))throw new IOException("Native write verification failed");
                    }
                    File.AppendAllText(journal,id+"\tCOMMIT"+Environment.NewLine);return true;
                }
                catch
                {
                    bool restored=true;
                    for(int i=applied-1;i>=0;i--)restored=Put(handle,changes[i],changes[i].Before)&&restored;
                    try{File.AppendAllText(journal,"ROLLBACK\t"+(restored?"OK":"FAILED")+Environment.NewLine);}catch{}
                    return false;
                }
                finally{CloseHandle(handle);}
            }
        }
        public static bool SetScalar(object hacker,string field,ulong value)
        {
            var s=Current(hacker);if(s==null||value>uint.MaxValue)return false;int offset;
            switch(field)
            {
                case "SetPartyGold":offset=5856;break;
                case "SetPartyGems":offset=5860;break;
                case "SetBankGold":offset=5864;break;
                case "SetBankGems":offset=5868;break;
                case "SetPartyFood":if(value>65535)return false;offset=5816;break;
                case "SetYear":if(value>65535)return false;offset=5808;break;
                case "SetDay":if(value>99)return false;offset=5804;break;
                case "SetTime":if(value>1439)return false;offset=5812;break;
                default:return false;
            }
            return Commit(hacker,s,field,new List<Change>{new Change(s.Party+offset,BitConverter.GetBytes((uint)value))});
        }
        public static bool SetClock(object hacker,int year,int day,int minutes)
        {
            var s=Current(hacker);if(s==null||year<0||year>65535||day<0||day>99||minutes<0||minutes>1439)return false;
            return Commit(hacker,s,"SetClock",new List<Change>{new Change(s.Party+5804,BitConverter.GetBytes(day)),new Change(s.Party+5808,BitConverter.GetBytes(year)),new Change(s.Party+5812,BitConverter.GetBytes(minutes))});
        }
        public static bool SetPosition(object hacker,object location)
        {return SetPositionInContext(hacker,location,null);}
        static bool SetPositionInContext(object hacker,object location,State expected)
        {
            var s=Current(hacker);if(s==null||!(location is Point)||!Global.Cheats)return false;var point=(Point)location;
            if(expected!=null&&!SameScriptContext(expected,s))return false;
            if(!PositionOnCurrentMap(s,point))return false;
            var bytes=new byte[4];Buffer.BlockCopy(BitConverter.GetBytes((short)point.X),0,bytes,0,2);Buffer.BlockCopy(BitConverter.GetBytes((short)point.Y),0,bytes,2,2);
            // Matches this build's Xeen Debugger::cmdPos, including _stepped (RVA 0x24cd640).
            return Commit(hacker,s,"SetLocation",new List<Change>{new Change(s.Party+0x47c,bytes),new Change(s.Party+0x284a,new byte[]{1})});
        }
        static bool PositionOnCurrentMap(State state,Point point)
        {
            var grid=ReadMapGrid(state);
            return grid!=null&&point.X>=0&&point.X<grid.Size.Width&&point.Y>=0&&point.Y<grid.Size.Height;
        }
        static bool ValidBeaconDestination(object location,int map)
        {if(!(location is Point)||map<1||map>511||(map&255)==0)return false;var point=(Point)location;return point.X>=0&&point.Y>=0&&point.X<32&&point.Y<32;}
        public static bool SetBeaconNative(object hacker,object location,int map)
        {return SetBeaconInContext(hacker,location,map,null);}
        static bool SetBeaconInContext(object hacker,object location,int map,State expected)
        {
            if(!WritesEnabled()||!ValidBeaconDestination(location,map))return false;
            var s=Current(hacker);if(s==null)return false;
            if(expected!=null&&!SameScriptContext(expected,s))return false;
            Point point=(Point)location;
            if(map==(s.Map|(s.Side<<8)))
            {
                if(!PositionOnCurrentMap(s,point))return false;
            }
            else
            {
                string gamePath=ResolveXeenDataDirectory(AppDomain.CurrentDomain.BaseDirectory,MirrorGameLanguage(hacker).GetValueOrDefault());
                if(gamePath!=null)
                {
                    Size dimensions=ArchiveMapDimensions(ReadInitialXeenArchive(gamePath,map>>8),map&255);
                    if(point.X>=dimensions.Width||point.Y>=dimensions.Height)return false;
                }
            }
            // Preserve the original first Archer/Sorcerer/Druid/Ranger choice.
            // Unlike the legacy pair of writes, map/coordinates/side form one transaction.
            var classes=new byte[s.Count];int selected=-1;byte[] original=null;
            for(int i=0;i<s.Count;i++)
            {
                var row=PackCharacter(s,i);if(row==null)return false;classes[i]=row[19];
                if(selected<0&&(row[19]==2||row[19]==4||row[19]==8||row[19]==9)){selected=i;original=row;}
            }
            if(selected<0)return false;
            var edited=(byte[])original.Clone();var beacon=new MMBeacon(map,(Point)location);var bytes=beacon.GetBytes();
            if(bytes.Length!=3)return false;
            Buffer.BlockCopy(bytes,0,edited,MM45.Offsets.Beacon,bytes.Length);edited[MM45.Offsets.BeaconSide]=(byte)beacon.Side;
            var changes=new List<Change>();if(!PlanCharacter(s,selected,original,edited,changes))return false;
            if(changes.Count==0)return true;
            return Commit(hacker,s,"SetBeacon",changes,delegate {
                var count=new byte[4];if(!Read(s.Handle,s.Party+0x283c,count)||I(count,0)!=s.Count||Pointer(s.Handle,s.Party+0x2840)!=s.Characters)return false;
                for(int i=0;i<classes.Length;i++){var value=new byte[4];if(!Read(s.Handle,s.Characters+i*1144+52,value)||I(value,0)!=classes[i])return false;}
                return true;
            });
        }
        public static bool ChangeCartography(object hacker,object location,int toggle)
        {
            var s=Current(hacker);if(s==null||!(location is Point))return false;var point=(Point)location;
            long tile;int index;if(!NativeTile(s,point.X,point.Y,out tile,out index))return false;
            long address=tile+3536+index;var old=new byte[1];if(!Read(s.Handle,address,old))return false;
            byte value;switch((Toggle)toggle){case Toggle.Set:value=1;break;case Toggle.Reset:value=0;break;case Toggle.Toggle:value=(byte)(old[0]==0?1:0);break;default:return false;}
            var change=new Change(address,new byte[]{value});
            if((Toggle)toggle==Toggle.Toggle)change.Expected=old;
            return Commit(hacker,s,"ToggleCartography",new List<Change>{change});
        }
        static List<Item> NativeInventoryItems(byte[] row,bool equipped)
        {
            var items=UnpackNativeBackpack(row);if(items==null)return null;
            return items.FindAll(delegate(Item item){int slot=item.MemoryIndex;return (slot<27&&row[166+slot*4+3]!=0)==equipped;});
        }
        static byte[] NativeBackpackRow(byte[] before,List<Item> incoming,bool removeEquipped)
        {
            if(before==null||incoming==null)return null;
            var packed=new MM45BackpackBytes();
            if(!removeEquipped)foreach(var item in NativeInventoryItems(before,true))if(!packed.Add(item))return null;
            foreach(var item in incoming)if(!(item is MM45Item)||!packed.Add(item))return null;
            var after=(byte[])before.Clone();Buffer.BlockCopy(packed.GetBytes(),0,after,166,144);return after;
        }
        static bool NativeInventoryUnchanged(State state,int character,byte[] before)
        {var now=PackCharacter(state,character);return now!=null&&SameBytes(now,before);}
        public static int SetBackpackNative(object hacker,int character,object value,bool removeEquipped)
        {
            var state=Current(hacker);if(state==null||!WritesEnabled())return (int)SetBackpackResult.InvalidHacker;
            if(character<0||character>=state.Count)return (int)SetBackpackResult.InvalidPosition;
            var items=value as List<Item>;if(items==null)return (int)SetBackpackResult.LoadCharFailure;
            var before=PackCharacter(state,character);var after=NativeBackpackRow(before,items,removeEquipped);
            if(after==null)return (int)SetBackpackResult.InsufficientSpace;
            var changes=new List<Change>();if(!PlanCharacter(state,character,before,after,changes))return (int)SetBackpackResult.LoadCharFailure;
            bool verified=false;Func<bool> guard=delegate(){return verified||(verified=NativeInventoryUnchanged(state,character,before));};
            return (changes.Count==0?guard():Commit(hacker,state,"SetBackpack",changes,guard))?(int)SetBackpackResult.Success:(int)SetBackpackResult.LoadCharFailure;
        }
        public static bool TradeBackpacksNative(object hacker,int first,int second)
        {
            var state=Current(hacker);if(state==null||!WritesEnabled()||first<0||second<0||first>=state.Count||second>=state.Count)return false;
            var a=PackCharacter(state,first);var b=PackCharacter(state,second);if(a==null||b==null)return false;
            if(first==second)return true;
            var nextA=NativeBackpackRow(a,NativeInventoryItems(b,false),false);
            var nextB=NativeBackpackRow(b,NativeInventoryItems(a,false),false);if(nextA==null||nextB==null)return false;
            var changes=new List<Change>();if(!PlanCharacter(state,first,a,nextA,changes)||!PlanCharacter(state,second,b,nextB,changes))return false;
            // Check the initial rows once, before Commit captures its per-field
            // preconditions. Later guard calls must permit our own partial writes.
            bool verified=false;Func<bool> guard=delegate(){return verified||(verified=NativeInventoryUnchanged(state,first,a)&&NativeInventoryUnchanged(state,second,b));};
            // Validate both complete plans before writing either character.
            // Commit journals and rolls back both sides as one transaction.
            return changes.Count==0?guard():Commit(hacker,state,"TradeBackpacks",changes,guard);
        }
        public static object Cartography(object hacker)
        {
            var s=Current(hacker);if(s==null)return null;var grid=ReadMapGrid(s);if(grid==null)return null;
            var bytes=PackGridCartography(grid);
            var result=new MM45MapCartography();result.MapIndex=s.Map+256*s.Side;result.SetBytes(bytes,grid.Size);return result;
        }
    }
}
