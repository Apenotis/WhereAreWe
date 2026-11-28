using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        // The untouched map defaults are inside the six embedded initial-save
        // resources of the installed CC archive, not in the user's .CUR file.
        static readonly ushort[] InitialSaveResources={0x2a0c,0x2a1c,0x2a2c,0x2a3c,0x284c,0x2a5c};
        sealed class BaseMob
        {public byte[] Bytes,Sprites;public List<byte[]> Monsters=new List<byte[]>();}
        static string ResolveXeenDataDirectory(string programDirectory,bool english=false)
        {
            try
            {
                var settings = Properties.Settings.Default;
                string directory = english ? settings.XeenEnglishDataDirectory : settings.XeenDataDirectory;
                if (english && String.IsNullOrWhiteSpace(directory))
                    directory = settings.XeenDataDirectory;
                if (String.IsNullOrWhiteSpace(directory))
                {
                    var profile = new FileInfo(Path.Combine(programDirectory, "ScummVM.gamepath"));
                    if (profile.Exists && profile.Length > 4096)
                        return null;
                    directory = profile.Exists ? File.ReadAllText(profile.FullName).Trim() : "";
                }
                if(Path.IsPathRooted(directory))
                {
                    string root=Path.GetPathRoot(directory);
                    if(root.Length<3)return null;
                }
                string path=Path.GetFullPath(Path.Combine(programDirectory,directory));
                return HasXeenDataArchives(path)?path:null;
            }
            catch(IOException){return null;}
            catch(UnauthorizedAccessException){return null;}
            catch(ArgumentException){return null;}
            catch(NotSupportedException){return null;}
        }
        static bool HasXeenDataArchives(string path)
        {
            return File.Exists(Path.Combine(path,"XEEN.CC"))&&File.Exists(Path.Combine(path,"DARK.CC"));
        }
        static void SetXeenDataDirectory(string dataDirectory,bool english)
        {
            string directory = Path.GetFullPath(dataDirectory);
            if (!HasXeenDataArchives(directory))
                throw new InvalidDataException("Der Ordner muss XEEN.CC und DARK.CC enthalten.");

            var settings = Properties.Settings.Default;
            string setting = english ? nameof(settings.XeenEnglishDataDirectory) : nameof(settings.XeenDataDirectory);
            object previousDirectory = settings[setting];
            settings[setting] = directory;
            try
            {
                settings.Save();
            }
            catch (System.Configuration.ConfigurationErrorsException)
            {
                settings[setting] = previousDirectory;
                throw;
            }
        }

        static string ChooseXeenDataDirectory(Form owner,bool german=true,bool englishGame=false)
        {
            string programDirectory=AppDomain.CurrentDomain.BaseDirectory;
            using(var picker=new FolderBrowserDialog{
                Description=german?"Wähle den World-of-Xeen-Spielordner mit XEEN.CC und DARK.CC.":"Choose the World of Xeen game folder containing XEEN.CC and DARK.CC.",
                SelectedPath=ResolveXeenDataDirectory(programDirectory,englishGame)??"",
                ShowNewFolderButton=false})
            {
                while(picker.ShowDialog(owner)==DialogResult.OK)
                {
                    try
                    {
                        SetXeenDataDirectory(picker.SelectedPath,englishGame);
                        return picker.SelectedPath;
                    }
                    catch(Exception ex)
                    {
                        if(!(ex is InvalidDataException||ex is IOException||ex is UnauthorizedAccessException||ex is ArgumentException||ex is System.Configuration.ConfigurationErrorsException))throw;
                        string detail = ex.Message;
                        if (ex is InvalidDataException && !german)
                            detail = "The folder must contain XEEN.CC and DARK.CC.";
                        if (ex is System.Configuration.ConfigurationErrorsException)
                            detail = german ? "Der Spielordner konnte nicht gespeichert werden." : "The game folder could not be saved.";
                        MessageBox.Show(owner,detail,german?"Xeen-Spielordner":"Xeen game folder",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    }
                }
            }
            return null;
        }
        static ushort CcResourceId(string name)
        {
            var bytes=Encoding.ASCII.GetBytes(name.ToUpperInvariant());if(bytes.Length==0)return 65535;
            int total=bytes[0];for(int i=1;i<bytes.Length;i++)total=((total&0x7f)<<9|((total&0xff80)>>7))+bytes[i];return (ushort)total;
        }
        static byte[] CcEntryBytes(byte[] archive,ushort id,bool encoded)
        {
            if(archive==null||archive.Length<2)return null;int count=BitConverter.ToUInt16(archive,0),indexSize=count*8;
            if(count==0||indexSize>archive.Length-2)return null;var index=new byte[indexSize];
            for(int i=0;i<indexSize;i++){int value=archive[i+2];index[i]=(byte)(((value<<2)|(value>>6))+0xac+i*0x67);}
            for(int i=0;i<count;i++)
            {
                int start=i*8;if(index[start+7]!=0)return null;if(BitConverter.ToUInt16(index,start)!=id)continue;
                int offset=index[start+2]|index[start+3]<<8|index[start+4]<<16,length=BitConverter.ToUInt16(index,start+5);
                if(offset<indexSize+2||offset>archive.Length||length>archive.Length-offset)return null;
                var bytes=new byte[length];for(int j=0;j<length;j++)bytes[j]=(byte)(archive[offset+j]^(encoded?0x35:0));return bytes;
            }
            return null;
        }
        static byte[] ReadInitialXeenArchive(string gamePath,int side)
        {
            try
            {
                if(string.IsNullOrWhiteSpace(gamePath)||!Path.IsPathRooted(gamePath)||side<0||side>1)return null;
                string archivePath=Path.Combine(Path.GetFullPath(gamePath),side==0?"XEEN.CC":"DARK.CC");
                var file=new FileInfo(archivePath);if(!file.Exists||file.Length<2||file.Length>268435456)return null;
                var archive=File.ReadAllBytes(archivePath);
                using(var stream=new MemoryStream())
                {
                    foreach(ushort id in InitialSaveResources){var part=CcEntryBytes(archive,id,true);if(part!=null)stream.Write(part,0,part.Length);}
                    return stream.ToArray();
                }
            }
            catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}catch(ArgumentException){return null;}
        }
        static BaseMob ReadBaseMob(State state,string gamePath)
        {
            if(state.Map<1||state.Map>255)return null;
            return ParseBaseMob(CcEntryBytes(ReadInitialXeenArchive(gamePath,state.Side),
                CcResourceId(MonsterSaveResourceName(state.Map,"mob")),false));
        }
        static bool EndOfMobList(byte[] bytes,int offset)
        {
            return offset+4<=bytes.Length&&bytes[offset]==255&&bytes[offset+2]==255;
        }
        static bool ReadMobList(byte[] bytes,ref int offset,int maxRecords,List<byte[]> records)
        {
            // ScummVM reads a dummy first record for an empty object or monster list.
            if(EndOfMobList(bytes,offset))offset+=4;
            for(int i=0;i<=maxRecords&&offset+4<=bytes.Length;i++,offset+=4)
            {
                if(EndOfMobList(bytes,offset)){offset+=4;return true;}
                if(i==maxRecords)return false;
                if(records==null)continue;
                var row=new byte[4];
                Buffer.BlockCopy(bytes,offset,row,0,4);
                records.Add(row);
            }
            return false;
        }
        static BaseMob ParseBaseMob(byte[] bytes)
        {
            if(bytes==null||bytes.Length<56)return null;
            var result=new BaseMob{Bytes=bytes,Sprites=new byte[16]};
            Buffer.BlockCopy(bytes,16,result.Sprites,0,16);
            int offset=48;
            return ReadMobList(bytes,ref offset,4095,null)&&ReadMobList(bytes,ref offset,107,result.Monsters)?result:null;
        }
        public static byte[] ResetMonsterDefaultsNative(object hacker,string gamePath)
        {if(!IsScumm(hacker))return null;var state=Current(hacker);var mob=state==null?null:ReadBaseMob(state,gamePath);return mob==null?null:(byte[])mob.Bytes.Clone();}
        static bool PlanResetMonsters(object hacker,string gamePath,out CombatSnapshot snapshot,out List<Change> changes,Dictionary<int,NativeCachedMonsterType> restoredTypes)
        {
            snapshot=ReadCombat(hacker);changes=new List<Change>();
            // Resetting in an active encounter could invalidate the combat turn
            // order. Only the ordinary interactive state has been supported.
            if(snapshot==null||snapshot.GameMode!=0||snapshot.Mode!=1)return false;
            var mob=ReadBaseMob(snapshot.PartyState,gamePath);
            if(mob==null||mob.Monsters.Count>snapshot.MonsterCount)return false;
            List<NativeCachedMonsterType> cache=null;
            if(mob.Monsters.Count<snapshot.MonsterCount)
            {
                // The arena replaces the original vector with a generated
                // encounter. It has no original prefix to restore.
                if(mob.Monsters.Count==0||snapshot.PartyState.Side==0&&snapshot.PartyState.Map==85||
                    Array.Exists(snapshot.Attackers,index=>index!=-1))return false;
                cache=ReadNativeMonsterCache(snapshot);
                if(cache==null)return false;
                // Keep the vector and resources owned by ScummVM intact. An
                // appended entry is retired the same way as a removed monster.
                for(int i=mob.Monsters.Count;i<snapshot.MonsterCount;i++)
                {
                    long address=snapshot.MonsterArray+i*72;
                    changes.Add(new Change(address,new byte[]{128,255,128,255}));
                    var inactive=new byte[32];
                    Buffer.BlockCopy(snapshot.MonsterData,i*72+17,inactive,1,3);
                    changes.Add(new Change(address+16,inactive));
                }
            }
            for(int i=0;i<mob.Monsters.Count;i++)
            {
                var row=mob.Monsters[i];int offset=i*72,id=row[2],x=unchecked((sbyte)row[0]),y=unchecked((sbyte)row[1]);
                if(id>=16||mob.Sprites[id]==255||row[3]>3||!ScriptedMonsterReserve(new Point(x,y))&&(x>31||y>31))return false;
                var original=NativeTypeSlot(snapshot,i);
                var resources=original;
                if(id!=I(original,8)||mob.Sprites[id]!=I(original,12))
                {
                    if(mob.Monsters.Count<snapshot.MonsterCount)return false;
                    if(cache==null)cache=ReadNativeMonsterCache(snapshot);
                    var resource=cache==null?null:cache.Find(entry=>entry.Slot==id&&entry.Type==mob.Sprites[id]);
                    if(resource==null)return false;
                    restoredTypes.Add(i,resource);
                    resources=resource.Row;
                }
                long address=snapshot.MonsterArray+offset,descriptor=BitConverter.ToInt64(resources,64);
                var values=new byte[156];if(descriptor==0||!Read(snapshot.PartyState.Handle,descriptor,values))return false;
                int hp=I(values,44),effect=I(values,148);if(hp<1||hp>65535||effect<0||effect>255||BitConverter.ToInt64(resources,48)==0||BitConverter.ToInt64(resources,56)==0)return false;
                var position=new byte[4];Buffer.BlockCopy(BitConverter.GetBytes((short)x),0,position,0,2);Buffer.BlockCopy(BitConverter.GetBytes((short)y),0,position,2,2);
                var state=new byte[32];
                Buffer.BlockCopy(original,17,state,1,3); // alignment padding
                Buffer.BlockCopy(BitConverter.GetBytes(hp),0,state,16,4);
                Buffer.BlockCopy(BitConverter.GetBytes(effect),0,state,20,4);
                Buffer.BlockCopy(BitConverter.GetBytes(effect),0,state,24,4);
                if(!ReferenceEquals(resources,original))
                {
                    var restored=(byte[])resources.Clone();
                    Buffer.BlockCopy(position,0,restored,0,4);
                    // The native map loader starts at a walking frame (0–7).
                    // An edited slot may still carry a frame from the other sprite.
                    Buffer.BlockCopy(state,0,restored,16,state.Length);
                    changes.Add(new Change(address,restored){Expected=original});
                    continue;
                }
                // Apply the state fields together and set the position last.
                // Otherwise the engine can update a newly exposed monster
                // before its HP, attack state and effects have been reset.
                changes.Add(new Change(address+16,state));
                changes.Add(new Change(address,position));
                if(Pointer(snapshot.PartyState.Handle,address+64)!=descriptor)return false;
            }
            return Pointer(snapshot.PartyState.Handle,snapshot.PartyState.MapAddress+0x8710)==snapshot.MonsterArray;
        }
        public static bool CanResetMonstersNative(object hacker,string gamePath)
        {CombatSnapshot snapshot;List<Change> changes;return IsScumm(hacker)&&PlanResetMonsters(hacker,gamePath,out snapshot,out changes,new Dictionary<int,NativeCachedMonsterType>());}
        public static bool ResetMonstersFromBaseNative(object hacker,string gamePath)
        {
            if(!IsScumm(hacker)||!WritesEnabled())return false;CombatSnapshot snapshot;List<Change> changes;
            var restoredTypes=new Dictionary<int,NativeCachedMonsterType>();
            if(!PlanResetMonsters(hacker,gamePath,out snapshot,out changes,restoredTypes))return false;
            var replacements=new Dictionary<int,byte[]>();
            foreach(var pair in restoredTypes)replacements.Add(pair.Key,pair.Value.Row);
            return changes.Count==0||Commit(hacker,snapshot.PartyState,"ResetMonstersFromOriginalArchive",changes,delegate
            {
                if(!CheckMonsterLayout(snapshot,false,replacements))return false;
                foreach(var resource in restoredTypes.Values)
                    if(!NativeCachedMonsterStillCurrent(resource))return false;
                return true;
            });
        }
        public static bool ResetMonstersExactNative(object hacker)
        {
            string path=ResolveXeenDataDirectory(AppDomain.CurrentDomain.BaseDirectory,MirrorGameLanguage(hacker).GetValueOrDefault());
            return path!=null&&ResetMonstersFromBaseNative(hacker,path);
        }
    }
}
