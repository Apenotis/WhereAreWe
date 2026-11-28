using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using WhereAreWe;

namespace WhereAreWe.Extended
{
    // Read-only profile for the inspected x64 ScummVM 2026.4.0 executable.
    // Native RVAs are relative to the ASLR-adjusted module base, never absolute addresses.
    public static partial class ScummVmBridge
    {
        const string Hash="9acc778864ac4964f2366a7b501df3ded8d8c340a786daf0fe40116fe3c688b6";
        const long Marker=0x100000000000;
        sealed class VerifiedProcessProfile
        {
            public readonly string Path;
            public readonly long StartTicks;
            public VerifiedProcessProfile(string path,long startTicks){Path=path;StartTicks=startTicks;}
        }
        static readonly Dictionary<int,VerifiedProcessProfile> verifiedProfiles=new Dictionary<int,VerifiedProcessProfile>();
        static readonly object discoveryLock=new object();
        static DateTime lastSearch;
        static Process found;
        static bool nativeSession;
        public static bool LegacyWritesBlocked(){return nativeSession;}
        static readonly Dictionary<IntPtr,WeakReference> attached=new Dictionary<IntPtr,WeakReference>();
        [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr OpenProcess(uint access,bool inherit,uint id);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool ReadProcessMemory(IntPtr handle,IntPtr address,byte[] buffer,UIntPtr length,out UIntPtr read);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        static FieldInfo Field(string name) {return typeof(MemoryHacker).GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);}
        static bool Read(IntPtr handle,long address,byte[] bytes)
        { UIntPtr read; return address>0 && ReadProcessMemory(handle,new IntPtr(address),bytes,new UIntPtr((uint)bytes.Length),out read) && read.ToUInt64()==(ulong)bytes.Length; }
        static long Pointer(IntPtr h,long address) {var b=new byte[8];return Read(h,address,b)?BitConverter.ToInt64(b,0):0;}
        public static bool IsScumm(object value)
        { try {var p=(Process)Field("m_processGame").GetValue(value);return p!=null && p.ProcessName.Equals("scummvm",StringComparison.OrdinalIgnoreCase);}catch{return false;} }
        static bool Supported(Process p)
        {
            string path=p.MainModule.FileName;
            long started=p.StartTime.ToUniversalTime().Ticks;
            int pid=p.Id;
            lock(verifiedProfiles)
            {
                VerifiedProcessProfile existing;
                if(verifiedProfiles.TryGetValue(pid,out existing)&&path==existing.Path&&started==existing.StartTicks)return true;
            }
            using(var s=File.OpenRead(path))using(var sha=SHA256.Create())
                if(BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant()!=Hash)return false;
            lock(verifiedProfiles)
            {
                if(verifiedProfiles.Count>=16)verifiedProfiles.Clear();
                verifiedProfiles[pid]=new VerifiedProcessProfile(path,started);
            }
            return true;
        }
        static Process Find(bool refresh=false)
        {
            lock(discoveryLock)return SearchNativeGame(refresh);
        }
        static Process SearchNativeGame(bool refresh)
        {
            if(!refresh&&(DateTime.UtcNow-lastSearch).TotalSeconds<1) return found;
            lastSearch=DateTime.UtcNow; found=null;
            Process startup=null,playable=null;int nativeCandidates=0;
            foreach(var p in Process.GetProcessesByName("scummvm"))
            {
                try
                {
                    if(p.MainWindowTitle.IndexOf("World of Xeen",StringComparison.OrdinalIgnoreCase)<0 || !Supported(p))continue;
                    nativeCandidates++;
                    if(nativeCandidates>1)return null;
                    startup=p;
                    IntPtr h=OpenProcess(0x410,false,(uint)p.Id);
                    try { if(h!=IntPtr.Zero && Snapshot(p,h)!=null)playable=p; }
                    finally {if(h!=IntPtr.Zero)CloseHandle(h);}
                }catch { }
            }
            if(playable==null&&startup!=null)AdvanceNativeStartup(startup.Id);
            found=playable;
            return found;
        }
        public static int KnownGame() {return Find()==null?-1:(int)GameNames.MightAndMagic45;}
        public static bool CanReconnectNativeGame(object owner)
        {
            var main=owner as IMain;
            if(main==null||main.Hacker==null||main.Hacker.Game!=GameNames.MightAndMagic45)return false;
            int phase,pid;
            if(FindNativeStartup(out phase,out pid)!=1||phase!=2)return false;
            var candidate=Find();
            return candidate!=null&&candidate.Id==pid&&!candidate.HasExited;
        }
        public static void Bootstrap()
        {
            var type=typeof(MemoryHacker).Assembly.GetType("WhereAreWe.Properties.Settings");
            var settings=type.GetProperty("Default").GetValue(null,null);
            var autosave=type.GetProperty("AutoSaveFile");
            if((string)autosave.GetValue(settings,null)=="%TEMP%\\WhereAreWe-autosave.waw")autosave.SetValue(settings,"%TEMP%\\WhereAreWe-Extended-autosave.waw",null);
            if(Find()==null)return;
            type.GetProperty("WizardRun").SetValue(settings,true,null);
            type.GetProperty("Game").SetValue(settings,GameNames.MightAndMagic45,null);
        }
        public static bool TryAttach(object value)
        {
            var hacker=value as MemoryHacker;
            if(hacker==null || hacker.Game!=GameNames.MightAndMagic45)return false;
            var p=Find(true);if(p==null)return false;
            IntPtr h=OpenProcess(0x410,false,(uint)p.Id);if(h==IntPtr.Zero)return false;
            IntPtr previous=(IntPtr)Field("m_handleGame").GetValue(value);if(previous!=IntPtr.Zero)CloseHandle(previous);
            // Synthetic unmapped region prevents DOS-oriented reads from interpreting native C++ objects.
            Field("m_processGame").SetValue(value,p);
            Field("m_handleGame").SetValue(value,h);
            Field("m_block").SetValue(value,new MemoryBlock((ulong)Marker,1048576));
            Field("m_offsetFoundBlock").SetValue(value,(uint)0);
            Field("m_bInitSuccess").SetValue(value,true);
            hacker.DOSBoxWindow=p.MainWindowHandle;
            lock(attached)attached[h]=new WeakReference(value);
            nativeSession=true;
            return true;
        }
        public static bool IsBridgeHandle(IntPtr handle)
        {
            lock(attached)
            {
                WeakReference reference;if(!attached.TryGetValue(handle,out reference))return false;
                var target=reference.Target;
                if(target!=null&&(IntPtr)Field("m_handleGame").GetValue(target)==handle&&IsScumm(target))return true;
                attached.Remove(handle);return false;
            }
        }
        sealed class State { public int X,Y,Direction,Map,Side,Count; public long Party,Characters,MapAddress,FileManager; public IntPtr Handle; public bool German; }
        static State Snapshot(Process p,IntPtr h)
        {
            long image=p.MainModule.BaseAddress.ToInt64();
            long reference=Pointer(h,image+0x6802c60), engine=Pointer(h,reference);
            long party=Pointer(h,engine+0xe0),files=Pointer(h,engine+0xc0);
            var position=new byte[12];var side=new byte[4];var count=new byte[4];
            if(party==0||files==0||!Read(h,party+0x478,position)||!Read(h,files,side)||!Read(h,party+0x283c,count))return null;
            var s=new State {Direction=BitConverter.ToInt32(position,0),X=BitConverter.ToInt16(position,4),Y=BitConverter.ToInt16(position,6),Map=BitConverter.ToInt32(position,8),Side=BitConverter.ToInt32(side,0),Count=BitConverter.ToInt32(count,0)};
            if(s.Direction<0||s.Direction>3||s.X<0||s.X>31||s.Y<0||s.Y>31||s.Map<1||s.Map>255||s.Side<0||s.Side>1||s.Count<1||s.Count>8)return null;
            // Re-read the engine pointer to reject an unload/map transition during sampling.
            if(Pointer(h,reference)!=engine || Pointer(h,engine+0xe0)!=party)return null;
            s.Party=party;s.FileManager=files;s.Characters=Pointer(h,party+0x2840);s.MapAddress=Pointer(h,engine+0xd8);s.Handle=h;
            s.German=p.MainWindowTitle.IndexOf("/German",StringComparison.OrdinalIgnoreCase)>=0;
            if(s.Characters==0||s.MapAddress==0)return null;
            var header=new byte[28];var runtimeId=new byte[4];
            if(!Read(h,s.MapAddress+8+3072,header)||!Read(h,s.MapAddress+8+3808,runtimeId)||I(header,0)!=s.Map||I(runtimeId,0)!=s.Map)return null;
            var dimensions=NativeMapSize(I(header,4),I(header,8),I(header,20),I(header,24));
            if(s.X>=dimensions.Width||s.Y>=dimensions.Height)return null;
            var verifyPosition=new byte[12];var verifySide=new byte[4];var verifyCount=new byte[4];
            if(!Read(h,party+0x478,verifyPosition)||!Read(h,files,verifySide)||!Read(h,party+0x283c,verifyCount)||!SameBytes(position,verifyPosition)||!SameBytes(side,verifySide)||!SameBytes(count,verifyCount)||Pointer(h,reference)!=engine||Pointer(h,engine+0xc0)!=files||Pointer(h,engine+0xd8)!=s.MapAddress||Pointer(h,party+0x2840)!=s.Characters)return null;
            return s;
        }
        static State Current(object hacker)
        {
            try {return Snapshot((Process)Field("m_processGame").GetValue(hacker),(IntPtr)Field("m_handleGame").GetValue(hacker));}catch{return null;}
        }
        public static object Location(object hacker)
        {
            if(!IsScumm(hacker))return null;
            var s=Current(hacker);if(s==null)return LocationInformation.Empty;
            var location=new LocationInformation(new Point(s.X,s.Y));
            location.MapIndex=s.Map+256*s.Side;location.NumChars=(byte)s.Count;
            location.Facing=new[]{Direction.Up,Direction.Right,Direction.Down,Direction.Left}[s.Direction];
            var map=PackMap(s);
            location.LightDistance=ReadNativeLightDistance(s,map);
            var nativeHacker=(MM45MemoryHacker)hacker;location.Town=nativeHacker.IsTown(location.MapIndex);location.InInn=nativeHacker.IsInn(location.MapIndex,location.PrimaryCoordinates);
            location.CanUseBag=(nativeHacker.IsTown(location.MapIndex,true)||Global.Cheats)&&!location.InInn;
            return location;
        }
        public static object GameState(object hacker){return GameStateNative(hacker);}
        public static int MapIndex(object hacker) {if(!IsScumm(hacker))return -2;var s=Current(hacker);return s==null?-1:s.Map+256*s.Side;}
        public static int Side(object hacker) {if(!IsScumm(hacker))return -2;var s=Current(hacker);return s==null?0:s.Side;}
        public static int NumChars(object hacker) {if(!IsScumm(hacker))return -2;var s=Current(hacker);return s==null?0:s.Count;}
        public static int Explored(object hacker,int x,int y)
        {
            if(!IsScumm(hacker))return -1;var s=Current(hacker);long tile;int index;if(s==null||!NativeTile(s,x,y,out tile,out index))return 0;
            var flag=new byte[1];return Read(s.Handle,tile+3536+index,flag)&&flag[0]!=0?1:0;
        }
        static int I(byte[] bytes,int offset) {return BitConverter.ToInt32(bytes,offset);}
        static void Byte(BinaryWriter w,byte[] b,int offset) {w.Write(unchecked((byte)I(b,offset)));}
        static void Pair(BinaryWriter w,byte[] b,int offset) {Byte(w,b,offset);Byte(w,b,offset+4);}
        static byte[] PackCharacter(State s,int index,bool allowEmpty=false)
        {
            var b=new byte[1144];if(!Read(s.Handle,s.Characters+index*1144,b))return null;
            int length=I(b,0);if(length<0||(!allowEmpty&&length<1)||length>15||I(b,40)>2||I(b,44)>4||I(b,52)>9)return null;
            var name=new byte[16];if(!Read(s.Handle,BitConverter.ToInt64(b,8),name))return null;
            using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream))
            {
                w.Write(name);for(int n=40;n<56;n+=4)Byte(w,b,n);
                for(int n=56;n<112;n+=8)Pair(w,b,n);
                Byte(w,b,112);Pair(w,b,116);Byte(w,b,124);Byte(w,b,128);
                for(int n=0;n<18;n++)Byte(w,b,132+n*4);
                for(int n=0;n<64;n++)w.Write((byte)(n==9?I(b,204+n*4):(I(b,204+n*4)!=0?1:0)|(I(b,204+(n+64)*4)!=0?16:0)));
                w.Write(b,716,39);Byte(w,b,756);w.Write((byte)BitConverter.ToInt16(b,760));w.Write((byte)BitConverter.ToInt16(b,762));
                w.Write(b[764]);w.Write(b[765]);Byte(w,b,768);
                for(int category=0;category<4;category++)
                {
                    int inventory=776+category*48;
                    if(I(b,inventory+12)!=9)return null;
                    var items=new byte[144];if(!Read(s.Handle,BitConverter.ToInt64(b,inventory+16),items))return null;
                    for(int item=0;item<9;item++)
                    {int n=item*16;Byte(w,items,n);Byte(w,items,n+4);w.Write(items[n+8]);Byte(w,items,n+12);}
                }
                Byte(w,b,976);for(int n=980;n<1028;n+=8)Pair(w,b,n);
                for(int n=0;n<16;n++)Byte(w,b,1028+n*4);
                w.Write((ushort)I(b,1092));Byte(w,b,1096);w.Write((short)I(b,1100));w.Write((short)I(b,1104));
                w.Write((ushort)I(b,1108));w.Write((uint)I(b,1112));Byte(w,b,1116);Byte(w,b,1120);
                var packed=stream.ToArray();if(packed.Length!=354)throw new InvalidDataException("Character packing length");return packed;
            }
        }
        public static object PartyInfo(object hacker)
        {
            if(!IsScumm(hacker))return null;
            var s=Current(hacker);if(s==null)return null;
            var bytes=new byte[s.Count*354+1];
            for(int i=0;i<s.Count;i++) {var packed=PackCharacter(s,i);if(packed==null)return null;Buffer.BlockCopy(packed,0,bytes,i*354,354);}
            var bless=new byte[4];if(Read(s.Handle,s.Party+0x490,bless))bytes[bytes.Length-1]=(byte)BitConverter.ToInt32(bless,0);
            var info=new MM45PartyInfo(bytes,(byte)s.Count,byte.MaxValue);info.ActingCaster=byte.MaxValue;
            var state=GameStateNative(hacker) as MM45GameState;
            if(state!=null&&state.ActingCharAddress>=0&&state.ActingCharAddress<s.Count)info.ActingChar=info.ActingCombatChar=(byte)state.ActingCharAddress;
            ApplyNativePartySelection(hacker,info);
            return info;
        }
        static void Bits(BinaryWriter w,byte[] data,int start,int count)
        {
            // The original WhereAreWe flag accessors number each packed byte
            // from its most significant bit; native ScummVM stores one byte per flag.
            for(int offset=0;offset<count;offset+=8)
            {
                int value=0;
                for(int bit=0;bit<8&&offset+bit<count;bit++)
                    if(data[start+offset+bit]!=0)value|=0x80>>bit;
                w.Write((byte)value);
            }
        }
        static void Shop(BinaryWriter w,byte[] data,int side)
        {
            for(int category=0;category<4;category++)for(int item=0;item<9;item++)for(int slot=0;slot<4;slot++)
            {int n=1188+(category*72+side*36+slot*9+item)*16;Byte(w,data,n);Byte(w,data,n+4);w.Write(data[n+8]);Byte(w,data,n+12);}
        }
        static byte[] PackParty(State s)
        {
            var b=new byte[7880];if(!Read(s.Handle,s.Party,b))return null;
            using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream))
            {
                w.Write((byte)s.Count);w.Write((byte)s.Count);
                for(int i=0;i<8;i++) {var id=new byte[4];w.Write(i<s.Count&&Read(s.Handle,s.Characters+i*1144+1136,id)?(byte)I(id,0):(byte)255);}
                w.Write((byte)s.Direction);w.Write((byte)s.X);w.Write((byte)s.Y);w.Write((byte)s.Map);w.Write(new byte[3]);
                Byte(w,b,1156);Byte(w,b,1160);w.Write(b,1164,4);for(int n=1168;n<=1184;n+=4)Byte(w,b,n);
                Shop(w,b,0);w.Write((ushort)b[5796]);w.Write((ushort)b[5797]);w.Write((ushort)b[5798]);
                for(int n=5800;n<=5852;n+=4)w.Write((ushort)I(b,n));
                for(int n=5856;n<=5872;n+=4)w.Write((uint)I(b,n));w.Write(b[5876]);
                Bits(w,b,5877,256);Bits(w,b,6133,256);Bits(w,b,6389,128);Bits(w,b,6518,60);
                for(int i=0;i<85;i++)Byte(w,b,6580+i*4);
                Shop(w,b,1);for(int i=0;i<30;i++)Bits(w,b,6920+i*32,32);
                var result=stream.ToArray();if(result.Length!=1528)throw new InvalidDataException("Party packing length");return result;
            }
        }
        static byte[] PackMap(State s)
        {
            var b=new byte[3816];if(!Read(s.Handle,s.MapAddress+8,b)||I(b,3072)!=s.Map)return null;
            return PackMapData(b,s.Side,0);
        }
        static byte[] PackMapData(byte[] b,int side,int quad)
        {
            using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream))
            {
                for(int n=3072;n<=3096;n+=4)w.Write((ushort)I(b,n));
                for(int n=3100;n<3228;n+=4)Byte(w,b,n);
                Byte(w,b,3228);w.Write((byte)BitConverter.ToInt16(b,3232));
                for(int n=3236;n<3268;n+=4)Byte(w,b,n);
                w.Write((byte)BitConverter.ToInt16(b,3234));Byte(w,b,3268);Byte(w,b,3272);Byte(w,b,3276);
                for(int start=3280;start<=3536;start+=256)
                    for(int offset=0;offset<256;offset+=8){int value=0;for(int bit=0;bit<8;bit++)if(b[start+offset+bit]!=0)value|=1<<(7-bit);w.Write((byte)value);}
                w.Write((byte)side);w.Write((byte)quad);
                var result=stream.ToArray();if(result.Length!=126)throw new InvalidDataException("Map packing length");return result;
            }
        }
        public static object GameInfo(object hacker)
        {
            if(!IsScumm(hacker))return null;var s=Current(hacker);if(s==null)return null;
            var party=PackParty(s);var map=PackMap(s);if(party==null||map==null)return null;
            var effects=ReadNativeEffects(s,party) as NativeActiveEffects;if(effects==null||effects.Counters==null||effects.Counters.Length!=6)return null;
            return new NativeGameInfo((MM45MemoryHacker)hacker,map,party,effects.Counters);
        }
        sealed class NativeQuestInfo : MM45QuestInfo
        {
            public override BasicQuest[] GetQuests()
            {
                var quests = base.GetQuests();
                foreach (var objective in Bark.MainObjectives)
                    if (objective.Description == "Set the dial to 3" &&
                        objective.Location == new Point(8, 7))
                        objective.Location = new Point(15, 3);
                return quests;
            }
        }
        public static object QuestInfo(object hacker)
        {
            return QuestInfoForCharacter(hacker,-1);
        }
        public static object QuestInfoForCharacter(object hacker,int selectedCharacter)
        {
            var context=Current(hacker);
            if(context==null)return null;
            var party=PartyInfo(hacker) as MM45PartyInfo;var game=GameInfo(hacker) as MM45GameInfo;
            if(party==null||game==null||party.NumChars==0)return null;
            var result=new NativeQuestInfo();
            var files=CreateNativeQuestFileInfo(hacker);
            var freshParty=PartyInfo(hacker) as MM45PartyInfo;var freshGame=GameInfo(hacker) as MM45GameInfo;
            if(!SameReadContext(context,Current(hacker),false)||freshParty==null||freshGame==null||!SameBytes(party.QuestBytes,freshParty.QuestBytes)||!SameBytes(game.Party.GetQuestRelatedBytes(),freshGame.Party.GetQuestRelatedBytes()))return null;
            // ScummVM can leave the active character unset outside a character dialog.
            int questCharacter=selectedCharacter>=0&&selectedCharacter<party.NumChars
                ?selectedCharacter
                :party.ActingChar<party.NumChars?party.ActingChar:0;
            result.SetQuests(new MM45QuestData(party,game,files),questCharacter);result.MapIndex=context.Map+256*context.Side;
            using(var stream=new MemoryStream())
            {var mapKey=BitConverter.GetBytes(result.MapIndex);stream.Write(mapKey,0,mapKey.Length);stream.WriteByte((byte)questCharacter);var chars=party.QuestBytes;var flags=game.Party.GetQuestRelatedBytes();var facts=files.GetBytes();stream.Write(chars,0,chars.Length);stream.Write(flags,0,flags.Length);stream.Write(facts,0,facts.Length);var disks=NativeQuestDiskSignature(files);if(disks!=null)stream.Write(disks,0,disks.Length);result.Bytes=stream.ToArray();}
            return result;
        }
        public static object PartyPosition(object hacker)
        {if(!IsScumm(hacker))return null;var s=Current(hacker);return s==null?Global.NullPoint:new Point(s.X,s.Y);}
        public static object MapInfoBytes(object hacker)
        {if(!IsScumm(hacker))return null;var s=Current(hacker);return s==null?null:PackMap(s);}
        public static object CurrentMapBytes(object hacker)
        {
            if(!IsScumm(hacker))return null;var s=Current(hacker);if(s==null)return null;
            return CombinedMapBytes(s);
        }
        static bool startupSettingsSaveFailed;
        public static void SaveStartupSettings(SettingsBase settings)
        {
            try
            {
                settings.Save();
                startupSettingsSaveFailed=false;
            }
            catch (ConfigurationErrorsException)
            {
                // Only the automatic startup save is allowed to fail without a modal dialog.
                startupSettingsSaveFailed=true;
            }
        }
        static string NativeConnectionMessage(object hacker,bool german,out bool connected)
        {
            connected=hacker!=null&&IsScumm(hacker)&&Current(hacker)!=null;
            string message=!connected?(german?"Keine unterstützte World-of-Xeen-Partie gefunden.\r\n\r\nWorld of Xeen in ScummVM starten, die Warnmeldung bestätigen und einen Spielstand laden. Dieser Adapter wurde für die geprüfte ScummVM-2026.4.0-x64-Datei erstellt.":"No supported World of Xeen session found. Start the game, confirm its warning and load a save. This adapter targets the inspected ScummVM 2026.4.0 x64 executable."):
                (german?"World of Xeen in ScummVM ist verbunden.\r\n\r\nDer Mapper liest Karte, Position, Erkundung, Gruppe, Gegner, Inventare, Händlerbestände und Aufgabenstatus. Bearbeitungen der laufenden Partie folgen der Schreibfreigabe.\r\n\r\nZusätzliche Gegner aus einer Spielstandkopie erscheinen beim Laden des neuen Slots. Der Charaktererstellungsassistent zeigt die gewürfelten Werte und kann im geöffneten Würfelbildschirm einen Neuwurf auslösen.":"World of Xeen is connected.\r\n\r\nThe mapper reads the map, position, exploration, party, monsters, inventories, shop stock and quest progress. Edits to the running game follow the memory-write setting.\r\n\r\nAdditional monsters from a save copy appear after loading the new slot. The character creation assistant displays rolled attributes and can reroll while the roll screen is open.");
            if(!connected)
            {
                if(Find()!=null)
                    message=german?"World of Xeen läuft in ScummVM. Dieses WhereAreWe-Fenster hat noch keine Verbindung zur Partie.":"World of Xeen is running in ScummVM. This WhereAreWe window is not connected to the session yet.";
                else
                {
                    var startup=DescribeNativeStartup(german);
                    if(startup!=null)message=startup;
                }
            }
            if(startupSettingsSaveFailed)
                message+=german?"\r\n\r\nDie Einstellungen konnten beim Start nicht gespeichert werden. Der Mapper läuft mit den geladenen Einstellungen weiter.":
                    "\r\n\r\nThe settings could not be saved at startup. The mapper continues with the loaded settings.";
            return message;
        }
        public static void AttachUi(object value,bool german)
        {
            var form=value as Form;if(form==null)return;
            AttachNativeView(value as MainForm,german);
            if(german)
            {
                var notes=form.Controls.Find("tbNote",true);
                if(notes.Length==1&&notes[0] is TextBox)
                    ((TextBox)notes[0]).ScrollBars=ScrollBars.Vertical;
                var mode=typeof(MainForm).GetField("tscMode",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form) as ToolStripComboBox;
                if(mode!=null)
                {
                    GermanUi.LocalizeObject(mode);
                    mode.ComboBox.Format+=delegate(object sender,ListControlConvertEventArgs e)
                    {
                        switch(Convert.ToString(e.ListItem))
                        {
                            case "Play": e.Value="Spielen"; break;
                            case "Line": e.Value="Linie"; break;
                            case "Key": e.Value="Tastatur"; break;
                            case "None": e.Value="Kein Modus"; break;
                        }
                    };
                    int width=mode.Width;
                    foreach(object item in mode.Items)
                        width=Math.Max(width,TextRenderer.MeasureText(mode.ComboBox.GetItemText(item),mode.Font).Width+SystemInformation.VerticalScrollBarWidth+8);
                    mode.Width=width;
                }
            }
            foreach(Control control in form.Controls)
            {
                var menu=control as MenuStrip;if(menu==null)continue;
                var root=new ToolStripMenuItem("ScummVM");root.Name="miExtendedScummVM";
                var status=new ToolStripMenuItem(german?"Verbindungsstatus":"Connection status");
                status.Click+=delegate {
                    var activeMain=form as IMain;
                    var hacker=activeMain==null?null:activeMain.Hacker;
                    bool connected;
                    string message=NativeConnectionMessage(hacker,german,out connected);
                    bool? englishGame=MirrorGameLanguage(hacker);
                    if(ResolveXeenDataDirectory(AppDomain.CurrentDomain.BaseDirectory,englishGame.GetValueOrDefault())==null)
                        message+=german?"\r\n\r\nSpielarchive fehlen. Wähle unter Hilfe > ScummVM > Xeen-Spielordner wählen den Ordner mit XEEN.CC und DARK.CC.":
                            "\r\n\r\nGame archives are missing. Under Help > ScummVM > Choose Xeen game folder, select the folder containing XEEN.CC and DARK.CC.";
                    else if(connected&&!englishGame.HasValue)
                        message+=german?"\r\n\r\nFür die Spielsprache dieser Partie ist die automatische Eingabe am Reisespiegel derzeit nicht geprüft.":
                            "\r\n\r\nAutomatic travel-mirror input is currently unverified for this game's language.";
                    else if(connected&&GetMirrorCatalog(englishGame.GetValueOrDefault())==null)
                        message+=german?"\r\n\r\nDie ausgewählten Spielarchive passen nicht zum geprüften Reisespiegel-Zielkatalog.":
                            "\r\n\r\nThe selected game archives do not match the verified travel-mirror catalog.";
                    string shopAction=null;
                    if(connected)
                    {
                        var shopUi=ReadNativeUiSelection(activeMain.Hacker);
                        if(shopUi!=null&&shopUi.LocationAction==1&&shopUi.Inventory)
                        {var searchTime=Stopwatch.StartNew();for(int attempt=0;attempt<64&&shopAction==null&&searchTime.ElapsedMilliseconds<750;attempt++)shopAction=NativeShopAction(activeMain.Hacker);}
                    }
                    if(shopAction!=null){string label=shopAction;if(german){switch(shopAction){case "Buy":label="Kaufen";break;case "Sell":label="Verkaufen";break;case "Identify":label="Identifizieren";break;case "Repair":label="Reparieren";break;}}message+=(german?"\r\n\r\nAktuelle Händleraktion: ":"\r\n\r\nCurrent shop action: ")+label;}
                    if(shopAction!=null&&activeMain!=null){int category=NativeShopCategory(activeMain.Hacker);if(category>=0)message+=(german?"\r\nAktuelle Händlerkategorie: ":"\r\nCurrent shop category: ")+(german?new[]{"Waffen","Rüstungen","Zubehör","Verschiedenes"}:new[]{"Weapons","Armor","Accessories","Miscellaneous"})[category];}
                    if(connected)
                    {
                        var spellUi=ReadNativeUiSelection(hacker);
                        int phase=NativeSpellDialogPhase(spellUi);
                        string label=NativeSpellDialogLabel(phase,german);
                        if(label!=null)
                        {
                            message+=(german?"\r\n\r\nAktueller Zauberdialog: ":"\r\n\r\nCurrent spell dialog: ")+label;
                            int caster=phase>=2?spellUi.SpellCaster:-1;
                            var casterState=caster>=0?Current(hacker):null;
                            var character=casterState==null||caster>=casterState.Count?null:PackCharacter(casterState,caster);
                            if(character!=null)
                                message+=(german?"\r\nZaubernder Charakter: ":"\r\nSpell caster: ")+Encoding.GetEncoding(850).GetString(character,0,16).TrimEnd('\0');
                        }
                    }
                    MessageBox.Show(form,message,"ScummVM",MessageBoxButtons.OK,MessageBoxIcon.Information);
                };
                root.DropDownItems.Add(status);
                var gameData=new ToolStripMenuItem(german?"Xeen-Spielordner wählen…":"Choose Xeen game folder…"){Name="miScummVmGameData"};
                gameData.Click+=delegate{ChooseXeenDataDirectory(form,german,MirrorGameLanguage((form as IMain)?.Hacker).GetValueOrDefault());};
                root.DropDownItems.Add(gameData);
                root.DropDownItems.Add(new ToolStripMenuItem(german?"Native Änderungen gemäß Schreib-Einstellung":"Native edits follow the write setting"){Enabled=false});
                var help=new ToolStripMenuItem(german?"Deutsche Hilfe öffnen":"Open English help");
                help.Click+=delegate {string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,german?"Hilfe.de.html":"Help.en.html");if(File.Exists(file))Process.Start(new ProcessStartInfo(file){UseShellExecute=true});};
                root.DropDownItems.Add(help);
                var functions=new ToolStripMenuItem(german?"Funktionen des Originals – Übersicht":"Original feature coverage");
                functions.Click+=delegate {string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,german?"Funktionen.de.html":"Help.en.html");if(File.Exists(file))Process.Start(new ProcessStartInfo(file){UseShellExecute=true});};
                root.DropDownItems.Add(functions);
                ToolStripMenuItem helpMenu=null;
                foreach(ToolStripItem item in menu.Items)if(item.Name=="menuHelp")helpMenu=item as ToolStripMenuItem;
                if(helpMenu==null)menu.Items.Add(root);else helpMenu.DropDownItems.Add(root);
                break;
            }
        }
        sealed class NativeOptionsState {public bool Native;}
        static readonly ConditionalWeakTable<object,NativeOptionsState> OptionsSessions=new ConditionalWeakTable<object,NativeOptionsState>();
        static readonly ConditionalWeakTable<Form,ToolTip> OptionsTips=new ConditionalWeakTable<Form,ToolTip>();
        public static void RememberOptionsMain(object value)
        {var main=value as IMain;if(main!=null)OptionsSessions.GetValue(value,delegate(object key){return new NativeOptionsState();}).Native=main.Hacker!=null&&IsScumm(main.Hacker);}
        public static void AfterVisitedOptionsReset(object value)
        {
            var form=value as OptionsForm;if(form==null||!form.ResetAllVisited)return;
            var main=typeof(HackerBasedForm).GetField("m_main",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value) as IMain;
            NativeOptionsState session;
            if(main==null||!(main.Hacker!=null?IsScumm(main.Hacker):OptionsSessions.TryGetValue(main,out session)&&session.Native))return;
            var controls=form.Controls.Find("cbUseInGameCartography",true);
            if(controls.Length==1)((CheckBox)controls[0]).Checked=false;
        }
        public static void AfterVisitedSheetReset(object value)
        {
            var settings = Properties.Settings.Default;
            if (!settings.UsesScummVm || !settings.UseInGameCartography)
                return;
            settings.UseInGameCartography = false;
            if (!TrySaveCartographySettings(settings))
            {
                bool german = GermanUi.IsGerman;
                string message=german
                    ?"Die Karte wurde zurückgesetzt. Die Einstellung gilt für dieses Fenster, konnte aber nicht für den nächsten Start gespeichert werden."
                    :"The map was reset. The setting applies to this window but could not be saved for the next launch.";
                MessageBox.Show(value as Form,message,"WhereAreWe",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }
        static bool TrySaveCartographySettings(ApplicationSettingsBase settings)
        {
            try {settings.Save();return true;}
            catch(ConfigurationErrorsException){return false;}
        }
        public static void ApplyOptions(object value)
        {
            var form = value as OptionsForm;
            if (form == null || !Properties.Settings.Default.UsesScummVm)
                return;
            bool german = GermanUi.IsGerman;
            var tips=OptionsTips.GetValue(form,delegate(Form owner){var tooltip=new ToolTip(){ShowAlways=true};owner.Disposed+=delegate{tooltip.Dispose();};return tooltip;});
            var pending=new Stack<Control>();pending.Push(form);
            while(pending.Count>0)
            {
                var control=pending.Pop();foreach(Control child in control.Controls)pending.Push(child);
                if (!german)
                {
                    if (control.Name == "cbShowActiveSquares" || control.Name == "cbShowActiveEncountersOnly")
                    {
                        control.Enabled = false;
                        tips.SetToolTip(control, "Active script squares and their encounter filter are unavailable in World of Xeen. Your saved preference is retained.");
                    }
                    if (control.Name == "cbRefreshDOSBox")
                    {
                        control.Text = "Refresh game portraits after condition changes";
                        tips.SetToolTip(control, "Redraws the party portraits after healing a condition during free exploration. The dismiss dialog is briefly opened and closed without dismissing anyone.");
                    }
                    if (control.Name == "cbShowOnlyDetectableMonsters")
                    {
                        control.Text = "Show only monsters within three squares";
                        tips.SetToolTip(control, "Filters monsters by distance. Walls and detection spells do not affect this filter.");
                    }
                    if (control.Name == "cbDoubleClickSpellSendsKeys")
                        tips.SetToolTip(control, "Double-click a known spell while the in-game spell dialog is open to cast it. Answer any additional prompts in the game. Outside the spell dialog, double-click shows spell information.");
                    if (control.Name == "btnResetVisited" || control.Name == "cbUseInGameCartography")
                        tips.SetToolTip(control, "Resetting visited squares turns off the import of the game's existing exploration data. Turn the import back on to display the full in-game exploration history. The reset does not erase the game's exploration data.");
                    if (control.Name == "cbSkipIntroductions")
                        control.Enabled = true;
                    continue;
                }
                if(control.Name=="cbHideScriptMonsters")tips.SetToolTip(control,"ScummVM: Verwendet die ursprüngliche kartenspezifische Zuordnung skriptgesteuerter Monster. Dies ist kein Filter für den aktuellen Aktivierungszustand eines Skripts.");
                if(control.Name=="cbCureAllHPWithConditions")tips.SetToolTip(control,"ScummVM: „Alle heilen“ nutzt die bekannten Zauber des ausgewählten Heilers gegen Schlaf, Schwäche, Gift, Krankheit, Lähmung und Versteinerung. Es verbraucht dessen Zauberpunkte und gegebenenfalls Edelsteine. Verfügbare Heilungen können auch bei fehlenden weiteren Zaubern oder Ressourcen teilweise erfolgen. Tote und ausgelöschte Figuren werden nicht wiederbelebt. Diese Option ergänzt die Zustandsbehebung um Erste Hilfe; dabei können bis zu fünf Trefferpunkte fehlen.");
                if(control.Name=="cbShowSpellsWhenCasting")tips.SetToolTip(control,"ScummVM: Öffnet die Zauberübersicht bei erkanntem Zauber- oder Zauberauswahldialog. Charakterwechsel werden berücksichtigt; Nichtzauberer öffnen keine automatische Übersicht.");
                if(control.Name=="cbDoubleClickSpellSendsKeys")tips.SetToolTip(control,"ScummVM: Bei eingeschalteter Option wirkt ein Doppelklick im geöffneten Zauberdialog den ausgewählten bekannten Zauber. Weitere Abfragen erfolgen im Spiel. Außerhalb des Zauberdialogs zeigt der Doppelklick die Zauberinformationen.");
                if(control.Name=="cbRefreshDOSBox"){control.Text="Spielporträts nach Zustandsänderungen aktualisieren";tips.SetToolTip(control,"ScummVM: Zeichnet die Gruppenporträts nach der Zustandsheilung neu. Nur bei freier Erkundung ohne nahen Gegner oder andere Abfrage. Der Entlassungsdialog wird kurz geöffnet und ohne Auswahl geschlossen; keine Figur wird entlassen. Der gespeicherte Optionswert bleibt erhalten.");}
                if(control.Name=="cbSkipIntroductions"){control.Enabled=true;tips.SetToolTip(control,"ScummVM: Überspringt die Einleitung mit begrenzten Leertasten bis zum Titelmenü. Nur bei genau einem unterstützten Startprozess ohne Gruppe, Spielabfrage, Pause oder ausstehende Ladung. Wählt keinen Spielstand und startet kein neues Spiel. Die ScummVM-Unterstützungswarnung bleibt zu bestätigen.");}
                if(control.Name=="cbShowFavoriteSpells")tips.SetToolTip(control,"Zeigt die lokal gespeicherten Zauberfavoriten im Zauberfenster. Dies sendet keine Tastatureingaben an ScummVM.");
                if(control.Name=="cbShowMonstersOnMaps")tips.SetToolTip(control,"ScummVM: Zeigt bewegliche Monster anhand ihrer aktuellen Position. Verborgene Kartenbereiche bleiben von den Erkundungsoptionen abhängig.");
                if(control.Name=="cbShowActivatedMonstersIcon")tips.SetToolTip(control,"ScummVM: Markiert lebende Monster aus der aktuellen Angreiferliste oder mit laufender Angriffsanimation. Dies ist keine allgemeine Anzeige aller feindlichen oder durch Skripte aktivierten Monster. Verborgene Kartenfelder bleiben verborgen.");
                if(control.Name=="cbShowOnlyDetectableMonsters")
                {
                    control.Text = "Nur Monster im Umkreis von drei Feldern anzeigen";
                    tips.SetToolTip(control,"ScummVM: Entfernungsfilter für Monster im Umkreis von drei Feldern. Sichtbarrieren und zusätzliche Erkennungszauber werden dabei nicht ausgewertet.");
                }
                if(control.Name=="cbShowListMonstersUnexplored")tips.SetToolTip(control,"ScummVM: Gilt nur für die Begegnungsliste. Die Karte und ihre Besuchsmarkierungen werden dadurch nicht aufgedeckt.");
                if(control.Name=="cbShowDeadMonsters")tips.SetToolTip(control,"ScummVM: Zeigt auch besiegte und aus der Karte entfernte Monster in der Begegnungsliste.");
                if(control.Name=="cbShowEncounters")tips.SetToolTip(control,"ScummVM: Öffnet das Begegnungsfenster bei erkanntem Kampf. Diese Option muss auch für das automatische Beutefenster eingeschaltet sein.");
                if(control.Name=="cbShowTreasureWindow")tips.SetToolTip(control,"ScummVM: Zeigt Gold, Edelsteine und Gegenstände im erkannten Funddialog sowie nach Kampfende bei geschlossenem Kampffenster und leerer Angreiferliste. Angesammelte Beute während des Kampfes bleibt verborgen. Benötigt die eingeschaltete Begegnungsanzeige. Keine Such- oder Entschärfungsaktion.");
                if(control.Name=="cbUpdateCartWhenInaccessibleRevealed")tips.SetToolTip(control,"ScummVM: Überträgt automatisch aufgedeckte, unzugängliche Nachbarfelder und manuelle Besuchsmarkierungen in die Spielkarte. Benötigt die Freigabe für Speicheränderungen. Der bisherige Optionswert bleibt erhalten.");
                if(control.Name=="btnResetVisited"||control.Name=="cbUseInGameCartography")tips.SetToolTip(control,"ScummVM: Besuchsmarkierungen zurücksetzen schaltet den Import der bisherigen Spielkartografie aus. So bleibt die Karte beim Weiterlaufen zurückgesetzt. Für den gesamten im Spiel bekannten Stand diese Option wieder einschalten. Die Erkundungsdaten im Spiel werden nicht gelöscht.");
                if(control.Name=="cbEnableMemoryWrite"||control.Name=="cbEnableCheats")tips.SetToolTip(control,"ScummVM: native Änderungen an Gruppen- und Charakterwerten, Inventaren, Auszeichnungen, Zaubern und Kartografie. Andere Funktionen sind noch in Anpassung; DOS-Spieldateien werden in einer ScummVM-Sitzung nicht geändert.");
                if(control.Name=="cbShowActiveSquares"||control.Name=="cbShowActiveEncountersOnly")
                {
                    control.Enabled=false;
                    tips.SetToolTip(control,"Für World of Xeen sind aktive Skriptfelder und der darauf basierende Begegnungsfilter nicht verfügbar. Der gespeicherte Einstellungswert bleibt erhalten.");
                }
            }
        }
    }
}


