using System;
using System.Collections.Generic;
using WhereAreWe;

namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        sealed class NativeField
        {
            public int Packed,Width,NativeWidth;public long Address;public bool Signed,Boolean;
            public NativeField(int packed,int width,long address,int nativeWidth,bool signed,bool boolean){Packed=packed;Width=width;Address=address;NativeWidth=nativeWidth;Signed=signed;Boolean=boolean;}
        }
        static void FieldMap(List<NativeField> fields,int packed,int width,long address,int nativeWidth)
        {fields.Add(new NativeField(packed,width,address,nativeWidth,false,false));}
        static List<NativeField> PartyFields(State s)
        {
            var fields=new List<NativeField>();long b=s.Party;
            FieldMap(fields,10,1,b+0x478,4);
            FieldMap(fields,11,1,b+0x47c,2);FieldMap(fields,12,1,b+0x47e,2);
            FieldMap(fields,17,1,b+1156,4);FieldMap(fields,18,1,b+1160,4);
            for(int i=0;i<4;i++)FieldMap(fields,19+i,1,b+1164+i,1);
            for(int i=0;i<5;i++)FieldMap(fields,23+i,1,b+1168+i*4,4);
            for(int side=0;side<2;side++)for(int category=0;category<4;category++)for(int item=0;item<9;item++)for(int slot=0;slot<4;slot++)
            {
                int packed=(side==0?28:832)+category*144+item*16+slot*4;
                long native=b+1188+(category*72+side*36+slot*9+item)*16;
                FieldMap(fields,packed,1,native,4);FieldMap(fields,packed+1,1,native+4,4);FieldMap(fields,packed+2,1,native+8,1);FieldMap(fields,packed+3,1,native+12,4);
            }
            for(int i=0;i<3;i++)fields.Add(new NativeField(604+i*2,2,b+5796+i,1,false,true));
            for(int i=0;i<14;i++)FieldMap(fields,610+i*2,2,b+5800+i*4,4);
            for(int i=0;i<5;i++)FieldMap(fields,638+i*4,4,b+5856+i*4,4);
            fields.Add(new NativeField(658,1,b+5876,1,false,true));
            for(int i=0;i<85;i++)FieldMap(fields,747+i,1,b+6580+i*4,4);
            return fields;
        }
        static List<NativeField> CharacterFields(State s,int character)
        {
            long b=s.Characters+character*1144;var fields=new List<NativeField>();int p=16;
            for(int n=40;n<56;n+=4)FieldMap(fields,p++,1,b+n,4);
            for(int n=56;n<112;n+=4)FieldMap(fields,p++,1,b+n,4);
            FieldMap(fields,p++,1,b+112,4);
            FieldMap(fields,p++,1,b+116,4);FieldMap(fields,p++,1,b+120,4);
            FieldMap(fields,p++,1,b+124,4);FieldMap(fields,p++,1,b+128,4);
            for(int n=0;n<18;n++)FieldMap(fields,p++,1,b+132+n*4,4);
            p+=64; // Awards have a packed two-bitset representation; handled separately.
            for(int i=0;i<39;i++)FieldMap(fields,p++,1,b+716+i,1);
            FieldMap(fields,p++,1,b+756,4);FieldMap(fields,p++,1,b+760,2);FieldMap(fields,p++,1,b+762,2);
            FieldMap(fields,p++,1,b+764,1);FieldMap(fields,p++,1,b+765,1);FieldMap(fields,p++,1,b+768,4);
            for(int category=0;category<4;category++)
            {
                long inventory=b+776+category*48;var header=new byte[24];
                if(!Read(s.Handle,inventory,header)||I(header,12)!=9)return null;
                long items=BitConverter.ToInt64(header,16);
                for(int item=0;item<9;item++)
                {long n=items+item*16;FieldMap(fields,p++,1,n,4);FieldMap(fields,p++,1,n+4,4);FieldMap(fields,p++,1,n+8,1);FieldMap(fields,p++,1,n+12,4);}
            }
            FieldMap(fields,p++,1,b+976,4);
            for(int n=980;n<1028;n+=4)FieldMap(fields,p++,1,b+n,4);
            for(int n=0;n<16;n++)FieldMap(fields,p++,1,b+1028+n*4,4);
            FieldMap(fields,p,2,b+1092,4);p+=2;FieldMap(fields,p++,1,b+1096,4);
            fields.Add(new NativeField(p,2,b+1100,4,true,false));p+=2;
            fields.Add(new NativeField(p,2,b+1104,4,true,false));p+=2;
            FieldMap(fields,p,2,b+1108,4);p+=2;FieldMap(fields,p,4,b+1112,4);p+=4;
            FieldMap(fields,p++,1,b+1116,4);FieldMap(fields,p++,1,b+1120,4);
            if(p!=354)throw new InvalidOperationException("Character field mapping length");return fields;
        }
        static List<NativeField> MapFields(State s)
        {
            var fields=new List<NativeField>();long b=s.MapAddress+8;int p=2;
            for(int n=3076;n<=3096;n+=4){FieldMap(fields,p,2,b+n,4);p+=2;}
            for(int n=3100;n<3228;n+=4)FieldMap(fields,p++,1,b+n,4);
            FieldMap(fields,p++,1,b+3228,4);FieldMap(fields,p++,1,b+3232,2);
            for(int n=3236;n<3268;n+=4)FieldMap(fields,p++,1,b+n,4);
            FieldMap(fields,p++,1,b+3234,2);FieldMap(fields,p++,1,b+3268,4);FieldMap(fields,p++,1,b+3272,4);FieldMap(fields,p++,1,b+3276,4);
            if(p!=60)throw new InvalidOperationException("Map field mapping length");return fields;
        }
        static bool PlanCharacter(State s,int character,byte[] before,byte[] after,List<Change> changes)
        {
            if(before==null||after==null||before.Length!=354||after.Length!=354)return false;
            var covered=new bool[354];
            if(!ChangesForFields(before,after,CharacterFields(s,character),covered,changes))return false;
            if(after[16]>2||after[17]>4||after[19]>9)return false;
            long native=s.Characters+character*1144;
            for(int i=0;i<64;i++)
            {
                int p=57+i;covered[p]=true;if(before[p]==after[p])continue;
                if(i==9)changes.Add(new Change(native+204+i*4,BitConverter.GetBytes((int)after[p])));
                else
                {
                    if((after[p]&~17)!=0)return false;
                    changes.Add(new Change(native+204+i*4,BitConverter.GetBytes((after[p]&1)!=0?1:0)));
                    changes.Add(new Change(native+204+(i+64)*4,BitConverter.GetBytes((after[p]&16)!=0?1:0)));
                }
            }
            bool rename=false;for(int i=0;i<16;i++){covered[i]=true;if(before[i]!=after[i])rename=true;}
            if(rename)
            {
                int length=Array.IndexOf(after,(byte)0,0,16);if(length<0||(length==0&&s.Count!=30)||length>15||Pointer(s.Handle,native+8)!=native+16)return false;
                var name=new byte[16];Buffer.BlockCopy(after,0,name,0,16);changes.Add(new Change(native+16,name));changes.Add(new Change(native,BitConverter.GetBytes(length)));
            }
            for(int i=0;i<354;i++)if(before[i]!=after[i]&&!covered[i])return false;
            return true;
        }
        static bool ChangesForFields(byte[] before,byte[] after,List<NativeField> fields,bool[] covered,List<Change> changes)
        {
            if(fields==null)return false;
            foreach(var field in fields)
            {
                bool different=false;for(int i=0;i<field.Width;i++){covered[field.Packed+i]=true;if(before[field.Packed+i]!=after[field.Packed+i])different=true;}
                if(!different)continue;
                ulong value=0;for(int i=0;i<field.Width;i++)value|=(ulong)after[field.Packed+i]<<(i*8);
                if(field.Boolean&&value>1)return false;
                if(field.Signed&&field.Width==2)value=unchecked((ulong)(long)(short)value);
                var native=new byte[field.NativeWidth];for(int i=0;i<native.Length;i++)native[i]=(byte)(value>>(i*8));
                changes.Add(new Change(field.Address,native));
            }
            return true;
        }
        static void ChangesForBits(byte[] before,byte[] after,int packed,long native,int count,bool[] covered,List<Change> changes)
        {
            for(int i=0;i<count;i++)
            {int p=packed+i/8;covered[p]=true;int mask=0x80>>(i%8);if((before[p]&mask)!=(after[p]&mask))changes.Add(new Change(native+i,new byte[]{(byte)((after[p]&mask)==0?0:1)}));}
        }
        static bool Overlay(byte[] current,long start,long requested,byte[] input,int count,out byte[] updated)
        {
            updated=null;if(current==null||requested<start||requested-start>current.Length||count>current.Length-(requested-start))return false;
            updated=(byte[])current.Clone();Buffer.BlockCopy(input,0,updated,(int)(requested-start),count);return true;
        }
        static object AttachedTarget(IntPtr handle)
        {lock(attached){WeakReference reference;return attached.TryGetValue(handle,out reference)?reference.Target:null;}}
        static bool Slice(byte[] source,long start,long address,byte[] target,int count)
        {
            if(source==null||address<start||address-start>source.Length||count>source.Length-(address-start))return false;
            Buffer.BlockCopy(source,(int)(address-start),target,0,count);return true;
        }
        public static bool ReadVirtual(IntPtr handle,ulong address,byte[] buffer,ulong count,out long transferred)
        {
            transferred=0;var target=AttachedTarget(handle) as MM45MemoryHacker;
            if(target==null||buffer==null||count>(ulong)buffer.Length||count>1048576||address<(ulong)Marker)return false;
            var s=Current(target);if(s==null)return false;long offset=(long)(address-(ulong)Marker);int size=(int)count;var memory=target.Memory;bool ok=false;
            if(offset>=memory.PartyBytes&&offset+size<=memory.PartyBytes+1528)ok=Slice(PackParty(s),memory.PartyBytes,offset,buffer,size);
            else if(offset>=memory.PartyInfo&&offset+size<=memory.PartyInfo+s.Count*354+1)
            {
                var party=(MM45PartyInfo)PartyInfo(target);ok=party!=null&&Slice(party.Bytes,memory.PartyInfo,offset,buffer,size);
            }
            else if(offset>=memory.CurrentStoreWeapons&&offset+size<=memory.CurrentStoreWeapons+144)
            {
                ok=Slice(CurrentShopBytes(target,s),memory.CurrentStoreWeapons,offset,buffer,size);
            }
            if(!ok)ok=ReadMapVirtual(target,s,offset,buffer,size);
            if(ok)transferred=size;return ok;
        }
        public static bool WriteVirtual(IntPtr handle,ulong address,byte[] buffer,ulong count,out long transferred)
        {
            transferred=0;var target=AttachedTarget(handle) as MM45MemoryHacker;
            if(target==null||buffer==null||count>(ulong)buffer.Length||count>1048576||address<(ulong)Marker||!WritesEnabled())return false;
            var s=Current(target);if(s==null)return false;long offset=(long)(address-(ulong)Marker);int size=(int)count;var memory=target.Memory;byte[] before,after;bool[] covered;var changes=new List<Change>();
            if(offset>=memory.PartyBytes&&offset+size<=memory.PartyBytes+1528)
            {
                before=PackParty(s);if(!Overlay(before,memory.PartyBytes,offset,buffer,size,out after))return false;covered=new bool[before.Length];
                if(!ChangesForFields(before,after,PartyFields(s),covered,changes))return false;
                ChangesForBits(before,after,659,s.Party+5877,256,covered,changes);ChangesForBits(before,after,691,s.Party+6133,256,covered,changes);
                ChangesForBits(before,after,723,s.Party+6389,128,covered,changes);ChangesForBits(before,after,739,s.Party+6518,60,covered,changes);
                for(int i=0;i<30;i++)ChangesForBits(before,after,1408+i*4,s.Party+6920+i*32,32,covered,changes);
                var grid=ReadMapGrid(s);if(grid==null||after[10]>3||after[11]>=grid.Size.Width||after[12]>=grid.Size.Height||BitConverter.ToUInt16(after,612)>99||BitConverter.ToUInt16(after,616)>1439)return false;
                // The 60 real quest flags occupy the high nibble of the final byte.
                if((after[746]&0x0f)!=0)return false;
                if(before[11]!=after[11]||before[12]!=after[12])changes.Add(new Change(s.Party+0x284a,new byte[]{1}));
            }
            else if(offset>=memory.PartyInfo&&offset+size<=memory.PartyInfo+s.Count*354+1)
            {
                var party=PartyInfo(target) as MM45PartyInfo;before=party==null?null:party.Bytes;
                if(!Overlay(before,memory.PartyInfo,offset,buffer,size,out after))return false;covered=new bool[before.Length];
                for(int character=0;character<s.Count;character++)
                {
                    var oldRow=new byte[354];var newRow=new byte[354];Buffer.BlockCopy(before,character*354,oldRow,0,354);Buffer.BlockCopy(after,character*354,newRow,0,354);
                    if(!SameBytes(oldRow,newRow)&&!PlanCharacter(s,character,oldRow,newRow,changes))return false;
                }
                int bless=s.Count*354;if(before[bless]!=after[bless])changes.Add(new Change(s.Party+1168,BitConverter.GetBytes((int)after[bless])));
                for(int i=0;i<covered.Length;i++)covered[i]=true;
            }
            else if(offset>=memory.MapFlags1&&offset+size<=memory.MapFlags1+124)
            {
                before=PackMap(s);if(!Overlay(before,memory.MapFlags1,offset,buffer,size,out after))return false;covered=new bool[126];
                if(!ChangesForFields(before,after,MapFields(s),covered,changes))return false;
                // The DOS bitmaps are MSB-first, unlike the native bool arrays.
                for(int tile=0;tile<256;tile++)for(int type=0;type<2;type++)
                {
                    int p=60+type*32+tile/8,mask=1<<(7-tile%8);covered[p]=true;
                    if((before[p]&mask)!=(after[p]&mask))changes.Add(new Change(s.MapAddress+8+(type==0?3280:3536)+tile,new byte[]{(byte)((after[p]&mask)!=0?1:0)}));
                }
            }
            else return false;
            for(int i=0;i<before.Length;i++)if(before[i]!=after[i]&&!covered[i])return false;
            if(changes.Count>0&&!Commit(target,s,"OriginalOffset-"+offset,changes))return false;
            transferred=size;return true;
        }
    }
}
