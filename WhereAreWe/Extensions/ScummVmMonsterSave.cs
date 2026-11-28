using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        const int MonsterSaveLimit=8*1024*1024;

        static int SaveArchiveStart(byte[] bytes,out int side)
        {
            if(bytes.Length<32||I(bytes,0)!=0x4e454558||bytes[4]!=0||bytes[7]!=2)
                throw new InvalidDataException("Unbekanntes Xeen-Spielstandformat.");
            int thumbnail=Array.IndexOf(bytes,(byte)0,8)+1;
            if(thumbnail<=8||thumbnail>bytes.Length-8||I(bytes,thumbnail)!=0x424d4854)
                throw new InvalidDataException("Vorschaubild des Spielstands fehlt.");
            long thumbnailSize=((uint)bytes[thumbnail+4]<<24)|((uint)bytes[thumbnail+5]<<16)|((uint)bytes[thumbnail+6]<<8)|bytes[thumbnail+7];
            long cloudSizeOffset=thumbnail+thumbnailSize+14;
            if(thumbnailSize<8||cloudSizeOffset>bytes.Length-9)
                throw new InvalidDataException("Spielstandkopf ist beschädigt.");
            int cloud=(int)cloudSizeOffset+4;
            long dark=(long)cloud+I(bytes,cloud-4)+4;
            if(dark<cloud+6||dark>bytes.Length-3||I(bytes,(int)dark-4)<2||dark+I(bytes,(int)dark-4)!=bytes.Length-1)
                throw new InvalidDataException("Spielstandarchive sind beschädigt.");
            side=bytes[bytes.Length-1];
            if(side>1)throw new InvalidDataException("Unbekannte Weltseite.");
            return side==0?cloud:(int)dark;
        }

        static byte[] MonsterSaveDirectoryRow(byte[] bytes,int archive,int offset)
        {
            var row=new byte[8];
            for(int i=0;i<row.Length;i++)
            {
                int value=bytes[archive+2+offset+i];
                row[i]=(byte)(((value<<2)|(value>>6))+172+(offset+i)*103);
            }
            return row;
        }

        static void WriteMonsterSaveDirectoryRow(byte[] bytes,int archive,int offset,byte[] row)
        {
            for(int i=0;i<row.Length;i++)
            {
                int value=(row[i]-172-(offset+i)*103)&255;
                bytes[archive+2+offset+i]=(byte)((value>>2)|(value<<6));
            }
        }

        static string MonsterSaveResourceName(int map,string extension)
        {
            return "maze"+(map>=100?"x":"0")+map.ToString("D3")+"."+extension;
        }

        static int MonsterSaveMap(byte[] input,int archive,out Size dimensions,out Point partyPosition)
        {
            int size=I(input,archive-4);
            var contents=new byte[size];
            Buffer.BlockCopy(input,archive,contents,0,size);
            var party=CcEntryBytes(contents,CcResourceId("maze.pty"),false);
            if(party==null||party.Length<14||party[13]==0)
                throw new InvalidDataException("Karte des Spielstands ist unbekannt.");
            int map=party[13];
            partyPosition=new Point(party[11],party[12]);
            dimensions=ArchiveMapDimensions(contents,map);
            if(dimensions.IsEmpty)throw new InvalidDataException("Kartendaten fehlen oder passen nicht zum Spielstand.");
            return map;
        }

        static byte[] ArchiveMapData(byte[] contents,int map)
        {
            if(map<1||map>255)return null;
            var dat=CcEntryBytes(contents,CcResourceId(MonsterSaveResourceName(map,"dat")),false);
            return dat!=null&&dat.Length>=782&&BitConverter.ToUInt16(dat,768)==map?dat:null;
        }

        static Size ArchiveMapDimensions(byte[] contents,int map)
        {
            var dat=ArchiveMapData(contents,map);
            if(dat==null)return Size.Empty;
            int north=BitConverter.ToUInt16(dat,770),east=BitConverter.ToUInt16(dat,772);
            var dimensions=NativeMapSize(north,east,BitConverter.ToUInt16(dat,778),BitConverter.ToUInt16(dat,780));
            var eastData=dimensions.Width==32?ArchiveMapData(contents,east):null;
            var northData=dimensions.Height==32?ArchiveMapData(contents,north):null;
            if(dimensions.Width==32&&eastData==null||dimensions.Height==32&&northData==null)return Size.Empty;
            if(dimensions.Width==32&&dimensions.Height==32)
            {
                int diagonalFromEast=BitConverter.ToUInt16(eastData,770);
                int diagonalFromNorth=BitConverter.ToUInt16(northData,772);
                if(diagonalFromEast!=0&&diagonalFromNorth!=0&&diagonalFromEast!=diagonalFromNorth)
                    return Size.Empty;
                int diagonal=diagonalFromEast!=0?diagonalFromEast:diagonalFromNorth;
                if(ArchiveMapData(contents,diagonal)==null)return Size.Empty;
            }
            return dimensions;
        }

        static bool MonsterSaveUsesCloudTypes(int side,int map)
        {
            return side==0||map>=117&&map<=120||map==124;
        }

        static byte[] AppendMonsterSave(byte[] input,string gamePath,int type,int x,int y)
        {
            int side,archive=SaveArchiveStart(input,out side),size=I(input,archive-4);
            Size dimensions;
            Point partyPosition;
            int map=MonsterSaveMap(input,archive,out dimensions,out partyPosition);
            if(x<0||x>=dimensions.Width||y<0||y>=dimensions.Height)
                throw new InvalidDataException("Koordinaten außerhalb der Karte.");
            if(partyPosition.X==x&&partyPosition.Y==y)
                throw new InvalidDataException("Auf diesem Feld steht die Gruppe.");
            bool cloudTypes=MonsterSaveUsesCloudTypes(side,map);
            int count=BitConverter.ToUInt16(input,archive);
            if(count==0||2+count*8>size)throw new InvalidDataException("Spielstandverzeichnis ist beschädigt.");
            ushort mobId=CcResourceId(MonsterSaveResourceName(map,"mob"));
            int mob=-1,mobSize=0;
            var rows=new byte[count][];
            for(int index=0;index<count;index++)
            {
                var row=MonsterSaveDirectoryRow(input,archive,index*8);
                rows[index]=row;
                int position=row[2]|row[3]<<8|row[4]<<16;
                int length=BitConverter.ToUInt16(row,5);
                if(row[7]!=0||position<2+count*8||position>size-length)
                    throw new InvalidDataException("Ungültiger Archiveintrag.");
                int id=BitConverter.ToUInt16(row,0);
                if(id==mobId){mob=archive+position;mobSize=length;}
            }
            if(mob<0||mobSize<56)throw new InvalidDataException("Die Gegnerdaten der Karte fehlen.");
            var resource=new byte[mobSize];
            Buffer.BlockCopy(input,mob,resource,0,mobSize);
            var parsed=ParseBaseMob(resource);
            if(parsed==null||parsed.Monsters.Count>=107)
                throw new InvalidDataException("Auf der Karte ist kein weiterer Gegnerplatz verfügbar.");
            if(type<0||type>=255)throw new InvalidDataException("Unbekannte Gegnerart.");
            int firstFree=Array.IndexOf(parsed.Sprites,(byte)255);
            int slot=Array.IndexOf(parsed.Sprites,(byte)type);
            if(slot<0)
            {
                slot=firstFree;
                if(slot<0)throw new InvalidDataException("Die Karte hat keinen freien Eintrag für diese Gegnergrafik.");
                // Assigning a sprite to an empty slot also activates all MOB
                // records that already reference that slot (e.g. arena reserves).
                if(parsed.Monsters.Exists(row=>row[2]==slot))
                    throw new InvalidDataException("Die Karte verwendet diesen freien Grafikeintrag bereits für Reservegegner. Die Kopie kann hier keine neue Gegnerart hinzufügen.");
            }
            if(parsed.Monsters.Exists(row=>row[0]==x&&row[1]==y))
                throw new InvalidDataException("Auf diesem Feld steht bereits ein Gegner.");
            for(int i=firstFree;i>=0&&i<16;i++)if(parsed.Sprites[i]!=255)
                throw new InvalidDataException("Die Gegnergrafikliste hat eine Lücke.");

            var dark=File.ReadAllBytes(Path.Combine(gamePath,"DARK.CC"));
            var descriptors=CcEntryBytes(dark,CcResourceId(cloudTypes?"xeen.mon":"dark.mon"),true);
            if(descriptors==null||descriptors.Length%60!=0||type>=descriptors.Length/60)
                throw new InvalidDataException("Unbekannte Gegnerart.");
            if(BitConverter.ToUInt16(descriptors,type*60+20)==0)
                throw new InvalidDataException("Diese Gegnerart besitzt keine Trefferpunkte.");
            int image=descriptors[type*60+47];
            var graphics=!cloudTypes&&type!=91?dark:File.ReadAllBytes(Path.Combine(gamePath,"XEEN.CC"));
            foreach(string extension in new[]{"mon","att"})
            {
                var sprite=CcEntryBytes(graphics,CcResourceId(image.ToString("D3")+"."+extension),true);
                if(sprite==null||sprite.Length==0)throw new InvalidDataException("Gegnergrafik fehlt.");
            }

            int insertionOffset=48;
            if(!ReadMobList(resource,ref insertionOffset,4095,null)||!ReadMobList(resource,ref insertionOffset,107,null))
                throw new InvalidDataException("Gegnerliste ist beschädigt.");
            int insertion=mob+insertionOffset-4;
            if(parsed.Monsters.Count==0)
            {
                // The empty list has a dummy record followed by a terminator.
                // Replace the dummy, leaving the archive layout unchanged.
                var first=(byte[])input.Clone();
                first[mob+16+slot]=(byte)type;
                first[insertion-4]=(byte)x;
                first[insertion-3]=(byte)y;
                first[insertion-2]=(byte)slot;
                first[insertion-1]=0;
                return first;
            }
            if(mobSize>ushort.MaxValue-4)throw new InvalidDataException("Kartenressource ist zu groß.");
            var output=new byte[input.Length+4];
            Buffer.BlockCopy(input,0,output,0,insertion);
            Buffer.BlockCopy(input,insertion,output,insertion+4,input.Length-insertion);
            output[mob+16+slot]=(byte)type;
            output[insertion]=(byte)x;
            output[insertion+1]=(byte)y;
            output[insertion+2]=(byte)slot;
            Buffer.BlockCopy(BitConverter.GetBytes(size+4),0,output,archive-4,4);
            for(int index=0;index<count;index++)
            {
                var row=rows[index];
                int position=row[2]|row[3]<<8|row[4]<<16;
                if(archive+position==mob&&BitConverter.ToUInt16(row,0)==mobId)
                    Buffer.BlockCopy(BitConverter.GetBytes((ushort)(mobSize+4)),0,row,5,2);
                else if(archive+position>=insertion)
                    Buffer.BlockCopy(BitConverter.GetBytes(position+4),0,row,2,3);
                else continue;
                WriteMonsterSaveDirectoryRow(output,archive,index*8,row);
            }
            return output;
        }

        static byte[] ReadMonsterSaveCopy(string source)
        {
            using(var input=File.OpenRead(source))
            {
                int first=input.ReadByte(),second=input.ReadByte();
                input.Position=0;
                if(first==0x1f&&second==0x8b)
                    using(var gzip=new GZipStream(input,CompressionMode.Decompress))
                        return ReadBoundedMonsterSave(gzip);
                if(first=='X'&&second=='E')return ReadBoundedMonsterSave(input);
                throw new InvalidDataException("Die Datei ist kein lesbarer Xeen-Spielstand.");
            }
        }

        static byte[] ReadBoundedMonsterSave(Stream input)
        {
            using(var output=new MemoryStream())
            {
                var block=new byte[16384];
                int read;
                while((read=input.Read(block,0,block.Length))!=0)
                {
                    if(output.Length+read>MonsterSaveLimit)throw new InvalidDataException("Spielstand ist zu groß.");
                    output.Write(block,0,read);
                }
                return output.ToArray();
            }
        }

        static void WriteMonsterSaveCopy(string destination,byte[] data)
        {
            // Write the complete compressed file before publishing it. File.Move
            // refuses an existing destination, including one created meanwhile.
            string temporary=Path.Combine(Path.GetDirectoryName(destination),Guid.NewGuid().ToString("N")+".tmp");
            bool created=false;
            try
            {
                using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    created=true;
                    using(var gzip=new GZipStream(file,CompressionMode.Compress))
                        gzip.Write(data,0,data.Length);
                }
                File.Move(temporary,destination);
                created=false;
            }
            finally
            {
                if(created)File.Delete(temporary);
            }
        }

        static byte[] LabelMonsterSaveCopy(byte[] data)
        {
            const int titleOffset=8;
            var prefix=Encoding.ASCII.GetBytes("[Gegner] ");
            int titleEnd=Array.IndexOf(data,(byte)0,titleOffset);
            if(titleEnd-titleOffset>=prefix.Length)
            {
                bool labeled=true;
                for(int i=0;i<prefix.Length;i++)
                    if(data[titleOffset+i]!=prefix[i]){labeled=false;break;}
                if(labeled)return data;
            }
            var output=new byte[data.Length+prefix.Length];
            Buffer.BlockCopy(data,0,output,0,titleOffset);
            Buffer.BlockCopy(prefix,0,output,titleOffset,prefix.Length);
            Buffer.BlockCopy(data,titleOffset,output,titleOffset+prefix.Length,data.Length-titleOffset);
            return output;
        }

        static bool IsMonsterSaveSlot(string path)
        {
            string suffix=Path.GetExtension(path);
            return suffix.Length==4&&suffix[1]>='0'&&suffix[1]<='9'&&suffix[2]>='0'&&suffix[2]<='9'&&suffix[3]>='0'&&suffix[3]<='9';
        }

        static string MonsterSaveDestinationError(string destination,string stem)
        {
            if(!IsMonsterSaveSlot(destination)||!String.Equals(Path.GetFileNameWithoutExtension(destination),stem,StringComparison.OrdinalIgnoreCase))
                return "Der Dateiname muss gleich bleiben und eine neue dreistellige Slotnummer erhalten.";
            if(Path.GetExtension(destination)==".000")
                return "Slot 000 ist für den automatischen Spielstand reserviert. Wähle einen freien Slot von 001 bis 999.";
            if(File.Exists(destination)||Directory.Exists(destination))
                return "Dieser Spielstandplatz ist bereits belegt. Wähle eine freie Slotnummer.";
            return null;
        }

        static string SuggestMonsterSaveSlot(string source)
        {
            int current=int.Parse(Path.GetExtension(source).Substring(1),System.Globalization.CultureInfo.InvariantCulture);
            string stem=Path.GetFileNameWithoutExtension(source);
            string directory=Path.GetDirectoryName(source);
            for(int offset=0;offset<999;offset++)
            {
                int slot=(current+offset)%999+1;
                string candidate=stem+"."+slot.ToString("D3",System.Globalization.CultureInfo.InvariantCulture);
                string path=Path.Combine(directory,candidate);
                if(!File.Exists(path)&&!Directory.Exists(path))return candidate;
            }
            throw new InvalidDataException("Im Spielstandordner ist kein freier Slot verfügbar.");
        }

        static bool IsMonsterSaveError(Exception error)
        {
            return error is IOException||error is InvalidDataException||error is UnauthorizedAccessException||error is ArgumentException;
        }

        static Form MonsterSavePlacementDialog(byte[] input,string gamePath,int map,Size dimensions,byte[] descriptors,Action<byte[]> accept)
        {
            var dialog=new Form{Text="Gegner in Spielstandkopie hinzufügen",ClientSize=new Size(500,189),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false};
            var choices=new ComboBox{Name="monsterType",DropDownStyle=ComboBoxStyle.DropDownList,Left=16,Top=62,Width=465};
            for(int type=0;type<Math.Min(255,descriptors.Length/60);type++)
            {
                string name=Encoding.ASCII.GetString(descriptors,type*60,16).Split('\0')[0];
                choices.Items.Add(type+": "+DecodeNativeGermanText(name));
            }
            choices.SelectedIndex=0;
            var x=new NumericUpDown{Name="monsterX",Left=41,Top=102,Width=65,Maximum=dimensions.Width-1};
            var y=new NumericUpDown{Name="monsterY",Left=148,Top=102,Width=65,Maximum=dimensions.Height-1};
            var ok=new Button{Text="Weiter",Left=300,Top=147,Width=85};
            var cancel=new Button{Text="Abbrechen",Left=393,Top=147,Width=88,DialogResult=DialogResult.Cancel};
            ok.Click+=delegate
            {
                try
                {
                    accept(AppendMonsterSave(input,gamePath,choices.SelectedIndex,(int)x.Value,(int)y.Value));
                    dialog.DialogResult=DialogResult.OK;
                }
                catch(Exception ex)
                {
                    if(!IsMonsterSaveError(ex))throw;
                    MessageBox.Show(dialog,ex.Message,dialog.Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }
            };
            dialog.Controls.AddRange(new Control[]{
                new Label{Text=String.Format("Karte {0} · {1} × {2} Felder. Wähle ein freies Feld.\r\nDer Gegner erscheint beim Laden der Kopie.",map,dimensions.Width,dimensions.Height),Left=16,Top=14,Width=465,Height=40},
                choices,new Label{Text="X",Left=16,Top=105,Width=20},x,new Label{Text="Y",Left=121,Top=105,Width=20},y,ok,cancel});
            dialog.AcceptButton=ok;
            dialog.CancelButton=cancel;
            return dialog;
        }

        static void ShowMonsterSaveCopy(Form owner)
        {
            const string title="Gegner in Spielstandkopie hinzufügen";
            const string filter="ScummVM-Spielstände (*.???)|*.???";
            try
            {
                string gamePath=ResolveXeenDataDirectory(AppDomain.CurrentDomain.BaseDirectory);
                if(gamePath==null)gamePath=ChooseXeenDataDirectory(owner);
                if(gamePath==null)return;
                string source;
                byte[] input=null;
                int side=0,map=0;
                Size dimensions=Size.Empty;
                using(var open=new OpenFileDialog{Title="Xeen-Spielstand wählen",Filter=filter})
                {
                    open.FileOk+=delegate(object sender,System.ComponentModel.CancelEventArgs args)
                    {
                        try
                        {
                            if(!IsMonsterSaveSlot(open.FileName))
                                throw new InvalidDataException("Ein ScummVM-Spielstand benötigt eine dreistellige Slotnummer.");
                            byte[] candidate=ReadMonsterSaveCopy(open.FileName);
                            int archive=SaveArchiveStart(candidate,out side);
                            Point partyPosition;
                            map=MonsterSaveMap(candidate,archive,out dimensions,out partyPosition);
                            input=candidate;
                        }
                        catch(Exception ex)
                        {
                            if(!IsMonsterSaveError(ex))throw;
                            args.Cancel=true;
                            MessageBox.Show(ex.Message,title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                        }
                    };
                    if(open.ShowDialog(owner)!=DialogResult.OK)return;
                    source=open.FileName;
                }
                var dark=File.ReadAllBytes(Path.Combine(gamePath,"DARK.CC"));
                var descriptors=CcEntryBytes(dark,CcResourceId(MonsterSaveUsesCloudTypes(side,map)?"xeen.mon":"dark.mon"),true);
                if(descriptors==null||descriptors.Length==0||descriptors.Length%60!=0)
                    throw new InvalidDataException("Gegnerdaten sind nicht lesbar.");
                byte[] result=null;
                using(var dialog=MonsterSavePlacementDialog(input,gamePath,map,dimensions,descriptors,bytes=>result=bytes))
                    if(dialog.ShowDialog(owner)!=DialogResult.OK)return;
                byte[] output=LabelMonsterSaveCopy(result);
                string stem=Path.GetFileNameWithoutExtension(source);
                string destination;
                using(var save=new SaveFileDialog{Title="Freien Spielstandplatz für die Kopie wählen",Filter=filter,InitialDirectory=Path.GetDirectoryName(source),FileName=SuggestMonsterSaveSlot(source),AddExtension=false,OverwritePrompt=false})
                {
                    save.FileOk+=delegate(object sender,System.ComponentModel.CancelEventArgs args)
                    {
                        try
                        {
                            string error=MonsterSaveDestinationError(save.FileName,stem);
                            if(error!=null)throw new InvalidDataException(error);
                            WriteMonsterSaveCopy(save.FileName,output);
                        }
                        catch(Exception ex)
                        {
                            if(!IsMonsterSaveError(ex))throw;
                            args.Cancel=true;
                            string message=MonsterSaveDestinationError(save.FileName,stem)??ex.Message;
                            MessageBox.Show(message,title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                        }
                    };
                    if(save.ShowDialog(owner)!=DialogResult.OK)return;
                    destination=save.FileName;
                }
                string slot=Path.GetExtension(destination).Substring(1);
                string confirmation="Spielstandkopie erstellt: "+Path.GetFileName(destination)+"\r\n\r\nOrdner: "+Path.GetDirectoryName(destination)+"\r\n\r\n";
                confirmation+="Zum Laden muss ScummVM diesen Ordner als Spielstandordner verwenden. Wähle dort Slot "+slot+" mit dem Namenszusatz [Gegner].";
                MessageBox.Show(owner,confirmation,title,MessageBoxButtons.OK,MessageBoxIcon.Information);
            }
            catch(Exception ex)
            {
                if(!IsMonsterSaveError(ex))throw;
                MessageBox.Show(owner,ex.Message,title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }
    }
}
