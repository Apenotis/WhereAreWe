using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using WhereAreWe;

namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        // Map::loadEvents/saveEvents RVA 0x23d4ea0/0x23d2d70 use +0x8748.
        // MazeEvents::synchronize RVA 0x23e8d30 advances 0x20 per MazeEvent.
        sealed class NativeScriptEvent
        {public int X,Y,Direction,Line,Opcode,Offset;public long Address,Parameters;public byte[] Arguments,Header;}
        sealed class NativeScripts
        {public State State;public long Events,Texts;public int Count,TextCount;public NativeScriptEvent[] Lines;public byte[] Packed;}
        sealed class ScriptIdentity {public object Owner;public State Context;public long Events,Address;public int Offset;public byte[] Header,Arguments;}
        static readonly ConditionalWeakTable<ScriptLine,ScriptIdentity> ScriptIdentities=new ConditionalWeakTable<ScriptLine,ScriptIdentity>();
        static bool SameScriptContext(State a,State b){return a!=null&&b!=null&&a.Handle==b.Handle&&a.Map==b.Map&&a.Side==b.Side&&a.MapAddress==b.MapAddress&&a.Party==b.Party&&a.Characters==b.Characters&&a.Count==b.Count;}
        static bool SameReadContext(State a,State b,bool position)
        {return SameScriptContext(a,b)&&(!position||a.X==b.X&&a.Y==b.Y&&a.Direction==b.Direction);}
        public static object RegisterNativeScripts(object value,object hacker)
        {
            var result=value as GameScripts;if(result==null||!IsScumm(hacker))return value;var source=ReadNativeScripts(hacker);if(source==null)return value;
            var offsets=new Dictionary<int,NativeScriptEvent>();foreach(var entry in source.Lines)offsets[entry.Offset]=entry;
            foreach(var group in result.Scripts.Values)foreach(var script in group)foreach(var line in script.Lines)
            {
                ScriptIdentities.Remove(line);NativeScriptEvent entry;
                if(line.Bytes==null||line.Bytes.Offset<0||line.Bytes.Offset>int.MaxValue||!offsets.TryGetValue((int)line.Bytes.Offset,out entry)||line.Bytes.Bytes==null||line.Bytes.Bytes.Length!=5+entry.Arguments.Length)continue;
                bool same=true;for(int i=0;i<line.Bytes.Bytes.Length;i++)if(line.Bytes.Bytes[i]!=source.Packed[entry.Offset+1+i])same=false;if(!same)continue;
                ScriptIdentities.Add(line,new ScriptIdentity{Owner=hacker,Context=source.State,Events=source.Events,Address=entry.Address,Offset=entry.Offset,Header=(byte[])entry.Header.Clone(),Arguments=(byte[])entry.Arguments.Clone()});
            }
            return value;
        }
        static bool ScriptLengthAllowed(int oldSize,int allocated,long pointer,int totalSize,int newSize)
        {return oldSize>=0&&oldSize<=250&&allocated>=oldSize&&allocated<=65536&&newSize>=0&&newSize<=250&&newSize<=allocated&&(newSize==0||pointer>0)&&totalSize>=6+oldSize&&totalSize<=65535&&totalSize-oldSize+newSize<=65535;}
        static int ScriptParameterLimit(int oldSize,int allocated,long pointer,int totalSize)
        {if(!ScriptLengthAllowed(oldSize,allocated,pointer,totalSize,oldSize))return -1;return Math.Min(pointer>0?Math.Min(250,allocated):0,65535-totalSize+oldSize);}
        static string ScriptText(string german, string english)
        {
            return GermanUi.IsGerman ? german : english;
        }

        static string ScriptEditError(byte[] bytes,int oldSize,int allocated,long pointer,int totalSize)
        {
            if(bytes==null||bytes.Length<5)return ScriptText("Der Befehl benötigt mindestens fünf Kopfbytes: X, Y, Richtung, Zeilennummer und Befehl.",
                "The instruction needs five header bytes: X, Y, direction, line number, and opcode.");
            if(bytes[2]>4)return ScriptText("Die Richtung im dritten Byte muss zwischen 0 und 4 liegen.",
                "The direction in the third byte must be between 0 and 4.");
            if(bytes[4]>60)return ScriptText("Die Befehlsnummer im fünften Byte muss zwischen 0 und 60 liegen.",
                "The opcode in the fifth byte must be between 0 and 60.");
            if(!ScriptLengthAllowed(oldSize,allocated,pointer,totalSize,bytes.Length-5))
                return ScriptText("Die Parameter überschreiten den vorhandenen Puffer oder die maximale Größe der Skripttabelle. Es wurde nichts gespeichert.",
                    "The parameters exceed the available buffer or the maximum script table size. No changes were saved.");
            return null;
        }
        static void LayoutNativeScriptBytes(EditBytesForm editor){
            editor.MinimumSize=new Size(600,180);editor.ClientSize=new Size(Math.Max(700,editor.ClientSize.Width),Math.Max(150,editor.ClientSize.Height));
            var count=editor.Controls.Find("labelCount",true);if(count.Length==1){count[0].Text="Bytes:";count[0].AutoSize=true;}
            foreach(string name in new[]{"labelCurrent","labelInvalid1"}){var fields=editor.Controls.Find(name,true);if(fields.Length==1){var label=fields[0] as Label;if(label!=null)label.AutoEllipsis=true;}}
        }
        public static bool EditNativeScript(object value)
        {
            var form=value as ScriptsForm;if(form==null)return false;var main=typeof(HackerBasedForm).GetField("m_main",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(form) as IMain;
            if(main==null||main.Hacker==null||!IsScumm(main.Hacker))return false;
            if(!Global.Cheats)return true;
            var list=form.GetType().GetField("lvSelectedScript",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(form) as ListView;
            var line=SelectedScriptItem(list) as ScriptLine;ScriptIdentity identity;
            string unavailable = ScriptText("Skript nicht verfügbar", "Script unavailable");
            if(line==null||!ScriptIdentities.TryGetValue(line,out identity)){MessageBox.Show(form,ScriptText("Bitte die Skriptliste aktualisieren und einen Befehl der aktuellen Karte auswählen.","Refresh the script list and select an instruction on the current map."),unavailable);return true;}
            if(!WritesEnabled()){MessageBox.Show(form,ScriptText("Zum Bearbeiten muss die Schreibfreigabe eingeschaltet sein.","Enable memory writing to edit scripts."),ScriptText("Schreibfreigabe erforderlich","Memory writing required"));return true;}
            var source=ReadNativeScripts(main.Hacker);
            if(!CurrentScriptLine(line,main.Hacker,source)){MessageBox.Show(form,ScriptText("Der Skriptbefehl ist nicht mehr aktuell. Bitte die Skriptliste aktualisieren.","The instruction is out of date. Refresh the script list."),unavailable);return true;}
            int oldSize=identity.Arguments.Length,allocated=I(identity.Header,16);long pointer=BitConverter.ToInt64(identity.Header,24);
            int maximum=ScriptParameterLimit(oldSize,allocated,pointer,source.Packed.Length);
            if(maximum<0){MessageBox.Show(form,ScriptText("Der vorhandene Skriptpuffer ist nicht gültig. Bitte die Skriptliste aktualisieren.","The script buffer is invalid. Refresh the script list."),unavailable);return true;}
            var previous=line.Bytes;var edited=(byte[])previous.Bytes.Clone();
            while(true)using(var editor=new EditBytesForm(form.TopLevelControl))
            {
                editor.ForceLength=false;editor.Bytes=new MemoryBytes(edited,previous.Offset);
                var currentLabel=editor.Controls.Find("labelCurrent",true);if(currentLabel.Length==1)currentLabel[0].Text=Global.ByteString(previous.Bytes);
                editor.Title=string.Format(ScriptText("Skriptbefehl: 5 Kopfbytes + maximal {0} Parameterbytes (insgesamt {1})",
                    "Script instruction: 5 header bytes + up to {0} parameter bytes ({1} total)"),maximum,maximum+5);
                editor.Shown+=delegate{LayoutNativeScriptBytes(editor);};
                if(editor.ShowDialog(form)!=DialogResult.OK)return true;
                edited=editor.Bytes;string error=ScriptEditError(edited,oldSize,allocated,pointer,source.Packed.Length);
                if(error!=null){MessageBox.Show(form,error+"\r\n"+ScriptText("Ihre Eingabe bleibt zur Korrektur erhalten.","Your input is kept so you can correct it."),ScriptText("Skript prüfen","Check script"),MessageBoxButtons.OK,MessageBoxIcon.Information);continue;}
                line.Bytes=new MemoryBytes(edited,previous.Offset);
                if(!main.Hacker.SetScriptLine(line)){line.Bytes=previous;MessageBox.Show(form,ScriptText("Der Befehl wurde nicht geändert. Die Daten sind veraltet, das Spiel verarbeitet gerade ein Ereignis oder die neue Länge überschreitet den vorhandenen Puffer.",
                    "The instruction was not changed. The data is out of date, the game is processing an event, or the new length exceeds the available buffer."),ScriptText("Skriptänderung abgewiesen","Script change rejected"));}
                break;
            }
            form.ForceRefresh();return true;
        }
        static object SelectedScriptItem(ListView list)
        {return list!=null&&list.SelectedItems.Count==1&&list.FocusedItem==list.SelectedItems[0]?list.SelectedItems[0].Tag:null;}
        static bool CurrentScriptLine(ScriptLine line,object hacker,NativeScripts source)
        {
            ScriptIdentity identity;
            if(line==null||source==null||!ScriptIdentities.TryGetValue(line,out identity)||!ReferenceEquals(identity.Owner,hacker)||!SameScriptContext(identity.Context,source.State)||identity.Events!=source.Events||line.Bytes==null||line.Bytes.Offset!=identity.Offset)return false;
            foreach(var entry in source.Lines)if(entry.Address==identity.Address)
            {
                if(!SameBytes(entry.Header,identity.Header)||!SameBytes(entry.Arguments,identity.Arguments)||line.Bytes.Bytes==null||line.Bytes.Bytes.Length!=5+entry.Arguments.Length)return false;
                for(int i=0;i<line.Bytes.Bytes.Length;i++)if(line.Bytes.Bytes[i]!=source.Packed[entry.Offset+1+i])return false;
                return true;
            }
            return false;
        }
        static object ScriptFormField(object form,string name)
        {return typeof(ScriptsForm).GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(form);}
        static IMain ScriptFormMain(object value)
        {return typeof(HackerBasedForm).GetField("m_main",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(value) as IMain;}
        static bool ScriptPositionAllowed(Point point,NativeMapGrid grid)
        {return grid!=null&&point.X>=0&&point.Y>=0&&point.X<grid.Size.Width&&point.Y<grid.Size.Height;}
        static bool ScriptTargetAllowed(ScriptLine line,NativeScripts source,NativeMapGrid grid)
        {
            // Xeen stores the destination map as a side-relative byte. Map zero
            // is a dynamic mirror destination, not the currently loaded map.
            return line!=null&&line.Bytes!=null&&line.Bytes.Bytes!=null&&line.Bytes.Bytes.Length>=8&&source!=null&&line.IsTeleportCommand&&line.TeleportMapIndex==source.State.Map&&ScriptPositionAllowed(line.TeleportLocation,grid);
        }
        static bool ScriptDestination(ScriptLine line,NativeScripts source,NativeMapGrid grid,out Point point,out int map)
        {
            point=Point.Empty;map=-1;
            if(line==null||line.Bytes==null||line.Bytes.Bytes==null||line.Bytes.Bytes.Length<8||source==null||!line.IsTeleportCommand||line.TeleportMapIndex<1||line.TeleportMapIndex>255)return false;
            point=line.TeleportLocation;map=line.TeleportMapIndex+256*source.State.Side;
            if(!ValidBeaconDestination(point,map))return false;
            return line.TeleportMapIndex!=source.State.Map||ScriptPositionAllowed(point,grid);
        }
        static bool ScriptGroupCurrent(GameScript script,object hacker,NativeScripts source)
        {
            if(script==null||script.Lines==null||script.Lines.Count==0)return false;
            foreach(var line in script.Lines)if(!CurrentScriptLine(line,hacker,source))return false;
            return true;
        }
        sealed class ScriptMenuOriginal {public bool Enabled;public string Tip;}
        static readonly ConditionalWeakTable<ToolStripMenuItem,ScriptMenuOriginal> ScriptMenuOriginals=new ConditionalWeakTable<ToolStripMenuItem,ScriptMenuOriginal>();
        static void SetScriptAction(ToolStripMenuItem item,bool enabled,string reason)
        {
            ScriptMenuOriginals.GetValue(item,delegate(ToolStripMenuItem key){return new ScriptMenuOriginal{Enabled=key.Enabled,Tip=key.ToolTipText};});
            item.Enabled=enabled;item.ToolTipText=enabled?"":reason;
        }
        public static void RestoreNativeScriptMenu(object value)
        {
            var form=value as ScriptsForm;if(form==null)return;
            foreach(string name in new[]{"miScriptEdit","miSelectedScriptTeleport","miAllScriptsTeleport","miScriptsGoToMap","miScriptsSetBeacon"})
            {
                var item=(ToolStripMenuItem)ScriptFormField(form,name);ScriptMenuOriginal original;
                if(!ScriptMenuOriginals.TryGetValue(item,out original))continue;
                item.Enabled=original.Enabled;item.ToolTipText=original.Tip;ScriptMenuOriginals.Remove(item);
            }
        }
        static void ApplyScriptMenuState(ScriptsForm form,object hacker,NativeScripts source,NativeMapGrid grid,bool writes)
        {
            var line=SelectedScriptItem(ScriptFormField(form,"lvSelectedScript") as ListView) as ScriptLine;
            bool current=CurrentScriptLine(line,hacker,source);
            bool destination=current&&ScriptTargetAllowed(line,source,grid);
            Point target;int map;bool reference=current&&ScriptDestination(line,source,grid,out target,out map);
            SetScriptAction((ToolStripMenuItem)ScriptFormField(form,"miScriptsGoToMap"),reference,"ScummVM: Eine einzelne aktuelle Befehlszeile mit festem, gültigem Ziel auswählen. Dynamische Spiegelziele sind nicht aufgelöst.");
            SetScriptAction((ToolStripMenuItem)ScriptFormField(form,"miScriptsSetBeacon"),writes&&reference,"ScummVM: Für einen Lloyd-Anker eine aktuelle Befehlszeile mit festem Ziel auswählen und die Schreibfreigabe einschalten.");
            SetScriptAction((ToolStripMenuItem)ScriptFormField(form,"miScriptEdit"),writes&&current,"ScummVM: Eine einzelne aktuelle Befehlszeile auswählen und die Schreibfreigabe einschalten.");
            SetScriptAction((ToolStripMenuItem)ScriptFormField(form,"miSelectedScriptTeleport"),writes&&destination,"ScummVM: Positionswechsel nur zu einem gültigen Ziel auf der aktuell geladenen Karte. Für andere Karten kann ein Lloyd-Anker gesetzt werden.");
            var script=SelectedScriptItem(ScriptFormField(form,"lvScripts") as ListView) as GameScript;
            SetScriptAction((ToolStripMenuItem)ScriptFormField(form,"miAllScriptsTeleport"),writes&&ScriptGroupCurrent(script,hacker,source)&&ScriptPositionAllowed(script.Location,grid),"ScummVM: Ein aktuelles Skript mit Position innerhalb der geladenen Karte auswählen und die Schreibfreigabe einschalten.");
        }
        public static void ApplyNativeScriptMenu(object value)
        {
            var form=value as ScriptsForm;if(form==null)return;var main=ScriptFormMain(form);
            if(main==null||main.Hacker==null||!IsScumm(main.Hacker))return;
            var source=ReadNativeScripts(main.Hacker);var grid=source==null?null:ReadMapGrid(source.State);
            ApplyScriptMenuState(form,main.Hacker,source,grid,Global.Cheats&&WritesEnabled());
        }
        public static bool NativeScriptTeleport(object value,bool group)
        {
            var form=value as ScriptsForm;if(form==null)return false;var main=ScriptFormMain(form);
            if(main==null||main.Hacker==null||!IsScumm(main.Hacker))return false;
            if(!Global.Cheats||!WritesEnabled())return true;
            var source=ReadNativeScripts(main.Hacker);if(source==null)return true;
            var grid=ReadMapGrid(source.State);Point destination;
            if(group)
            {
                var script=SelectedScriptItem(ScriptFormField(form,"lvScripts") as ListView) as GameScript;
                if(!ScriptGroupCurrent(script,main.Hacker,source))return true;destination=script.Location;
            }
            else
            {
                var line=SelectedScriptItem(ScriptFormField(form,"lvSelectedScript") as ListView) as ScriptLine;
                if(!CurrentScriptLine(line,main.Hacker,source)||!ScriptTargetAllowed(line,source,grid))return true;
                destination=line.TeleportLocation;
            }
            if(ScriptPositionAllowed(destination,grid))SetPositionInContext(main.Hacker,destination,source.State);
            return true;
        }
        public static bool NativeScriptDestinationAction(object value,bool beacon)
        {
            var form=value as ScriptsForm;if(form==null)return false;var main=ScriptFormMain(form);
            if(main==null||main.Hacker==null||!IsScumm(main.Hacker))return false;
            if(beacon&&(!Global.Cheats||!WritesEnabled()))return true;
            var source=ReadNativeScripts(main.Hacker);if(source==null)return true;
            var line=SelectedScriptItem(ScriptFormField(form,"lvSelectedScript") as ListView) as ScriptLine;
            if(!CurrentScriptLine(line,main.Hacker,source))return true;
            Point target;int map;
            if(!ScriptDestination(line,source,ReadMapGrid(source.State),out target,out map))return true;
            if(beacon)SetBeaconInContext(main.Hacker,target,map,source.State);
            else {main.SetCursor(target);main.GotoSheet(map);}
            return true;
        }
        static NativeScripts ReadNativeScripts(object hacker)
        {
            var s=Current(hacker);if(s==null)return null;var header=new byte[32];
            if(!Read(s.Handle,s.MapAddress+0x8748,header))return null;
            int count=I(header,4),capacity=I(header,0),textCount=I(header,20);long events=BitConverter.ToInt64(header,8),texts=BitConverter.ToInt64(header,24);
            if(count<0||count>4096||capacity<count||capacity>65536||textCount<0||textCount>4096||count>0&&events==0||textCount>0&&texts==0)return null;
            var lines=new NativeScriptEvent[count];
            using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
            {
                for(int i=0;i<count;i++)
                {
                    var bytes=new byte[32];long address=events+i*32;if(!Read(s.Handle,address,bytes))return null;
                    var line=new NativeScriptEvent{X=BitConverter.ToInt16(bytes,0),Y=BitConverter.ToInt16(bytes,2),Direction=I(bytes,4),Line=I(bytes,8),Opcode=I(bytes,12),Address=address,Parameters=BitConverter.ToInt64(bytes,24),Offset=(int)stream.Position,Header=bytes};
                    int size=I(bytes,20),allocated=I(bytes,16);
                    if(line.X<0||line.X>255||line.Y<0||line.Y>255||line.Direction<0||line.Direction>4||line.Line<0||line.Line>255||line.Opcode<0||line.Opcode>60||size<0||size>250||allocated<size||allocated>65536||size>0&&line.Parameters==0)return null;
                    line.Arguments=new byte[size];if(size>0&&!Read(s.Handle,line.Parameters,line.Arguments))return null;
                    writer.Write((byte)(5+size));writer.Write((byte)line.X);writer.Write((byte)line.Y);writer.Write((byte)line.Direction);writer.Write((byte)line.Line);writer.Write((byte)line.Opcode);writer.Write(line.Arguments);lines[i]=line;
                    if(stream.Length>65535)return null; // Legacy square offsets are UInt16.
                }
                var check=new byte[32];if(!Read(s.Handle,s.MapAddress+0x8748,check)||!SameBytes(header,check))return null;
                // The vector can keep its address while individual records change.
                // Publish a script snapshot only when records and arguments agree twice.
                foreach(var line in lines)
                {
                    var record=new byte[32];var arguments=new byte[line.Arguments.Length];
                    if(!Read(s.Handle,line.Address,record)||!SameBytes(line.Header,record)||arguments.Length>0&&!Read(s.Handle,line.Parameters,arguments)||!SameBytes(line.Arguments,arguments))return null;
                }
                if(!Read(s.Handle,s.MapAddress+0x8748,check)||!SameBytes(header,check))return null;
                if(!SameReadContext(s,Current(hacker),false))return null;
                return new NativeScripts{State=s,Events=events,Texts=texts,Count=count,TextCount=textCount,Lines=lines,Packed=stream.ToArray()};
            }
        }
        public static object ScriptBytesNative(object hacker)
        {if(!IsScumm(hacker))return null;var scripts=ReadNativeScripts(hacker);return scripts==null?null:new MemoryBytes(scripts.Packed,0);}
        public static object ScriptStringsNative(object hacker)
        {
            if(!IsScumm(hacker))return null;var scripts=ReadNativeScripts(hacker);if(scripts==null)return null;
            using(var stream=new MemoryStream())
            {
                var originals=new List<byte[]>();
                for(int i=0;i<scripts.TextCount;i++)
                {
                    var bytes=NativeString(scripts.State,scripts.Texts+i*40,65535);if(bytes==null||stream.Length+bytes.Length+1>1048576)return null;
                    originals.Add(bytes);stream.Write(bytes,0,bytes.Length);stream.WriteByte(0);
                }
                var texts=new byte[16];if(!Read(scripts.State.Handle,scripts.State.MapAddress+0x8758,texts)||I(texts,4)!=scripts.TextCount||BitConverter.ToInt64(texts,8)!=scripts.Texts)return null;
                for(int i=0;i<originals.Count;i++){var check=NativeString(scripts.State,scripts.Texts+i*40,65535);if(check==null||!SameBytes(originals[i],check))return null;}
                if(!Read(scripts.State.Handle,scripts.State.MapAddress+0x8758,texts)||I(texts,4)!=scripts.TextCount||BitConverter.ToInt64(texts,8)!=scripts.Texts)return null;
                if(!SameReadContext(scripts.State,Current(hacker),false))return null;
                var parsed=((MM45MemoryHacker)hacker).MM45MazeStrings(stream.ToArray());
                if(scripts.State.German)foreach(var text in parsed)text.Basic=DecodeNativeGermanText(text.Basic);
                return parsed;
            }
        }
        // Xeen's German font assigns umlauts to these ASCII glyph slots.
        // Only parsed display text is converted; RawBytes and script bytes
        // remain the exact original data, including formatting controls.
        static string DecodeNativeGermanText(string text)
        {return text==null?null:text.Replace('&','ä').Replace('*','ö').Replace('}','ü').Replace('@','ß').Replace('{','Ä').Replace('$','Ö').Replace(';','Ü');}
        static string EncodeNativeGermanText(string text)
        {return text==null?null:text.Replace('ä','&').Replace('ö','*').Replace('ü','}').Replace('ß','@').Replace('Ä','{').Replace('Ö','$').Replace('Ü',';');}
        public static string MapStringsNative(object hacker,bool raw)
        {
            var strings=ScriptStringsNative(hacker) as List<ScriptString>;if(strings==null)return null;var result=new StringBuilder();
            foreach(var value in strings)result.AppendLine(value.ToString());return result.ToString();
        }
        public static object ScriptMonsterIndicesNative(object hacker)
        {
            var locations=MonsterLocationsNative(hacker) as MonsterLocations;if(locations==null)return null;
            var indices=new List<int>(locations.Monsters.Count);foreach(var entry in locations.Monsters)indices.Add(entry.Value.Index);return indices;
        }
        public static object SpecialSquaresNative(object hacker,object actions)
        {
            if(!IsScumm(hacker))return null;var scripts=ReadNativeScripts(hacker);if(scripts==null)return null;
            var bytes=actions as byte[]??scripts.Packed;if(!SameBytes(bytes,scripts.Packed))return null;
            var grid=ReadMapGrid(scripts.State);if(grid==null)return null;
            var result=new Dictionary<Point,List<MM345SpecialSquare>>();
            foreach(var line in scripts.Lines)
            {
                var record=new byte[10];record[0]=(byte)line.X;record[2]=(byte)line.Y;
                Buffer.BlockCopy(BitConverter.GetBytes((ushort)line.Direction),0,record,4,2);Buffer.BlockCopy(BitConverter.GetBytes((ushort)line.Line),0,record,6,2);Buffer.BlockCopy(BitConverter.GetBytes((ushort)line.Offset),0,record,8,2);
                var square=new MM45SpecialSquare(record,0,bytes);
                square.AutoExecute=NativeScriptAutoExecute(grid,line.X,line.Y);
                List<MM345SpecialSquare> list;if(!result.TryGetValue(square.Location,out list)){list=new List<MM345SpecialSquare>();result.Add(square.Location,list);}list.Add(square);
            }
            return result;
        }
        static bool NativeScriptAutoExecute(NativeMapGrid grid,int x,int y)
        {
            if(grid==null||x<0||y<0||x>=grid.Size.Width||y>=grid.Size.Height)return false;
            int quad=x/16+(y/16)*2,cell=(y%16)*16+x%16;var row=grid.Quads[quad];
            return row!=null&&row.Length>=3072&&(I(row,1024+cell*8)&16)!=0;
        }
        public static bool SetScriptLineNative(object hacker,object value)
        {
            if(!IsScumm(hacker)||!WritesEnabled())return false;var line=value as ScriptLine;var scripts=ReadNativeScripts(hacker);
            if(line==null||line.Bytes==null||line.Bytes.Bytes==null||scripts==null)return false;
            var state=ReadCombat(hacker);if(state==null||state.GameMode!=0||state.Mode==9)return false;
            ScriptIdentity identity;if(!ScriptIdentities.TryGetValue(line,out identity)||!ReferenceEquals(identity.Owner,hacker)||!SameScriptContext(identity.Context,scripts.State)||identity.Events!=scripts.Events||line.Bytes.Offset!=identity.Offset)return false;
            NativeScriptEvent original=null;foreach(var entry in scripts.Lines)if(entry.Address==identity.Address){original=entry;break;}
            var bytes=line.Bytes.Bytes;
            if(original==null||!SameBytes(identity.Header,original.Header)||!SameBytes(identity.Arguments,original.Arguments)||bytes.Length<5||bytes[2]>4||bytes[4]>60||!ScriptLengthAllowed(original.Arguments.Length,I(original.Header,16),original.Parameters,scripts.Packed.Length,bytes.Length-5))return false;
            bool resize=bytes.Length!=5+original.Arguments.Length;
            if(resize){var ui=ReadNativeUiSelection(hacker);if(state.Mode!=1||ui==null||ui.GameMode!=0||ui.Inventory||ui.CharacterInfo||ui.PrimaryDialog||ui.SpellList||ui.InputActive||ui.LocationAction>=0)return false;}
            var changes=new List<Change>();var position=new byte[4];
            Buffer.BlockCopy(BitConverter.GetBytes((short)bytes[0]),0,position,0,2);Buffer.BlockCopy(BitConverter.GetBytes((short)bytes[1]),0,position,2,2);
            if(bytes[0]!=original.X||bytes[1]!=original.Y)changes.Add(new Change(original.Address,position));
            if(bytes[2]!=original.Direction)changes.Add(new Change(original.Address+4,BitConverter.GetBytes((int)bytes[2])));
            if(bytes[3]!=original.Line)changes.Add(new Change(original.Address+8,BitConverter.GetBytes((int)bytes[3])));
            if(bytes[4]!=original.Opcode)changes.Add(new Change(original.Address+12,BitConverter.GetBytes((int)bytes[4])));
            var parameters=new byte[bytes.Length-5];Buffer.BlockCopy(bytes,5,parameters,0,parameters.Length);
            if(parameters.Length>0&&!SameBytes(parameters,original.Arguments))changes.Add(new Change(original.Parameters,parameters));
            // Publish the new logical length last. Byte elements require no C++
            // construction/destruction; allocation and ownership stay with the game.
            if(resize)changes.Add(new Change(original.Address+20,BitConverter.GetBytes(parameters.Length)));
            if(Pointer(scripts.State.Handle,scripts.State.MapAddress+0x8750)!=scripts.Events||Pointer(scripts.State.Handle,original.Address+24)!=original.Parameters)return false;
            bool committed=changes.Count==0||Commit(hacker,scripts.State,"SetScriptLine-"+original.Offset,changes,delegate {
                var table=new byte[16];var record=new byte[32];var modes=new byte[8];
                if(!Read(scripts.State.Handle,scripts.State.MapAddress+0x8748,table)||I(table,4)!=scripts.Count||BitConverter.ToInt64(table,8)!=scripts.Events||!Read(scripts.State.Handle,original.Address,record))return false;
                // Editable coordinates/opcode may already have been committed. The
                // allocation metadata must remain unchanged throughout the transaction.
                for(int i=16;i<32;i++)if(record[i]!=original.Header[i])return false;
                return Read(scripts.State.Handle,state.Engine+0x128,modes)&&I(modes,0)==state.Mode&&I(modes,4)==state.GameMode;
            });
            if(committed)
            {
                var header=(byte[])original.Header.Clone();Buffer.BlockCopy(position,0,header,0,4);Buffer.BlockCopy(BitConverter.GetBytes((int)bytes[2]),0,header,4,4);Buffer.BlockCopy(BitConverter.GetBytes((int)bytes[3]),0,header,8,4);Buffer.BlockCopy(BitConverter.GetBytes((int)bytes[4]),0,header,12,4);Buffer.BlockCopy(BitConverter.GetBytes(parameters.Length),0,header,20,4);
                identity.Header=header;identity.Arguments=(byte[])parameters.Clone();
            }
            return committed;
        }
    }
}
