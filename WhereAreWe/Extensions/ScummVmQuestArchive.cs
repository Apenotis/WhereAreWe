using System;
using System.Collections.Generic;
using System.Diagnostics;
namespace WhereAreWe.Extended
{
 public static partial class ScummVmBridge
 {
  internal sealed class NativeQuestArchives
  {
   internal Dictionary<ushort,byte[]> Clouds,Dark;
   internal object SnapshotState;
   internal string Provenance="Official ScummVM 2026.4.0 SaveArchive entries; current map overrides required";
  }
  static bool QuestBytes(byte[] a,byte[] b){return a!=null&&b!=null&&SameBytes(a,b);}
  static bool QuestAddress(long p){return p>=0x10000&&p<0x00007fffffff0000;}
  // Pure bounded reader, also usable with synthetic memory fixtures. No native calls or writes.
  internal static Dictionary<ushort,byte[]> ReadQuestArchiveEntries(Func<long,int,byte[]> read,long archive,long party)
  {
   if(!QuestAddress(archive))return null;
   Func<long,int,byte[]> get=delegate(long p,int n){if(!QuestAddress(p)||n<0||n>16*1024*1024||p+n>=0x00007fffffff0000)return null;byte[] b=read(p,n);return b!=null&&b.Length==n?b:null;};
   byte[] h=get(archive+0x3320,0x110);if(h==null)return null;
   int capacity=I(h,0),count=I(h,4);long index=BitConverter.ToInt64(h,8),data=BitConverter.ToInt64(h,24),storage=BitConverter.ToInt64(h,0xf8);
   int mask=I(h,0x100),nodes=I(h,0x104);
   if(BitConverter.ToInt64(h,16)!=party||count<1||count>4096||capacity<count||capacity>8192||mask<0||mask>8191||((mask+1)&mask)!=0||nodes<0||nodes>count)return null;
   byte[] native=get(index,count*16),prefix=get(data,2),slots=get(storage,(mask+1)*8);if(native==null||prefix==null||slots==null||BitConverter.ToUInt16(prefix,0)!=count)return null;
   byte[] encoded=get(data+2,count*8);if(encoded==null)return null;byte[] decoded=new byte[encoded.Length];for(int i=0;i<decoded.Length;i++){int b=encoded[i];decoded[i]=(byte)((b<<2|b>>6)+0xac+i*0x67);}
   var overlays=new Dictionary<ushort,byte[]>();var seenNodes=new HashSet<long>();int total=0;
   for(int i=0;i<=mask;i++)
   {
    long node=BitConverter.ToInt64(slots,i*8);if(node==0||node==1)continue;
    if(!seenNodes.Add(node))return null;byte[] nh=get(node,16);if(nh==null)return null;long stream=BitConverter.ToInt64(nh,0);ushort id=BitConverter.ToUInt16(nh,8);byte[] sh=get(stream,40);if(sh==null)return null;
    uint cap=BitConverter.ToUInt32(sh,8),size=BitConverter.ToUInt32(sh,12),pos=BitConverter.ToUInt32(sh,32);long buf=BitConverter.ToInt64(sh,24),ptr=BitConverter.ToInt64(sh,16);
    if(cap>1048576||size>cap||pos>size||ptr!=buf+pos||overlays.ContainsKey(id)||!(QuestAddress(buf)||(cap==0&&size==0&&pos==0&&buf==0&&ptr==0)))return null;
    byte[] value=size==0?new byte[0]:get(buf,(int)size);if(value==null||!QuestBytes(sh,get(stream,40))||!QuestBytes(nh,get(node,16)))return null;
    total+=(int)size;if(total>16*1024*1024)return null;overlays.Add(id,value);
   }
   if(overlays.Count!=nodes)return null;
   var result=new Dictionary<ushort,byte[]>();var ranges=new List<int[]>();int header=2+count*8;total=0;
   for(int i=0;i<count;i++)
   {
    int n=i*16,d=i*8;ushort id=BitConverter.ToUInt16(native,n),diskId=BitConverter.ToUInt16(decoded,d);int offset=I(native,n+4),diskOffset=decoded[d+2]|decoded[d+3]<<8|decoded[d+4]<<16;int size=BitConverter.ToUInt16(native,n+8),diskSize=BitConverter.ToUInt16(decoded,d+5);byte[] value;
    if(id!=diskId||offset!=diskOffset||decoded[d+7]!=0||offset<header||diskOffset>16*1024*1024-diskSize||result.ContainsKey(id))return null;
    byte[] original=get(data+offset,diskSize);if(original==null)return null;ranges.Add(new[]{offset,offset+diskSize});
    if(overlays.TryGetValue(id,out value)){if(value.Length!=size)return null;}else{if(size!=diskSize)return null;value=original;}
    total+=value.Length;if(total>16*1024*1024)return null;result.Add(id,value);
   }
   ranges.Sort(delegate(int[] a,int[] b){return a[0].CompareTo(b[0]);});for(int i=1;i<ranges.Count;i++)if(ranges[i][0]<ranges[i-1][1])return null;
   foreach(ushort id in overlays.Keys)if(!result.ContainsKey(id))return null;
   if(!QuestBytes(h,get(archive+0x3320,0x110))||!QuestBytes(native,get(index,count*16))||!QuestBytes(slots,get(storage,(mask+1)*8))||!QuestBytes(encoded,get(data+2,count*8)))return null;
   return result;
  }
  static bool SameQuestEntries(Dictionary<ushort,byte[]> a,Dictionary<ushort,byte[]> b)
  {if(a==null||b==null||a.Count!=b.Count)return false;foreach(var p in a){byte[] value;if(!b.TryGetValue(p.Key,out value)||!QuestBytes(p.Value,value))return false;}return true;}
  internal static NativeQuestArchives ReadNativeQuestArchives(object hacker)
  {
   try
   {
    if(!IsScumm(hacker))return null;var process=(Process)Field("m_processGame").GetValue(hacker);if(!Supported(process))return null;State state=Current(hacker);if(state==null)return null;
    long image=process.MainModule.BaseAddress.ToInt64(),reference=Pointer(state.Handle,image+0x6802c60),engine=Pointer(state.Handle,reference),files=Pointer(state.Handle,engine+0xc0);
    long clouds=Pointer(state.Handle,files+0x20),dark=Pointer(state.Handle,files+0x28),active=Pointer(state.Handle,files+0x38);if(active!=(state.Side==0?clouds:dark)||clouds==dark||Pointer(state.Handle,clouds)!=image+0x69cfe70||Pointer(state.Handle,dark)!=image+0x69cfe70)return null;
    byte[] ccSide=new byte[4];if(!Read(state.Handle,files,ccSide)||I(ccSide,0)!=state.Side)return null;
    Func<long,int,byte[]> reader=delegate(long address,int length){byte[] bytes=new byte[length];return Read(state.Handle,address,bytes)?bytes:null;};
    var c=ReadQuestArchiveEntries(reader,clouds,state.Party);var d=ReadQuestArchiveEntries(reader,dark,state.Party);
    if(c==null||d==null||!SameReadContext(state,Current(hacker),true))return null;
    var c2=ReadQuestArchiveEntries(reader,clouds,state.Party);var d2=ReadQuestArchiveEntries(reader,dark,state.Party);
    if(!SameQuestEntries(c,c2)||!SameQuestEntries(d,d2)||Pointer(state.Handle,reference)!=engine||Pointer(state.Handle,engine+0xc0)!=files||Pointer(state.Handle,files+0x20)!=clouds||Pointer(state.Handle,files+0x28)!=dark||Pointer(state.Handle,files+0x38)!=active||!SameReadContext(state,Current(hacker),true))return null;
    if(Pointer(state.Handle,clouds)!=image+0x69cfe70||Pointer(state.Handle,dark)!=image+0x69cfe70||!Read(state.Handle,files,ccSide)||I(ccSide,0)!=state.Side)return null;
    return new NativeQuestArchives{Clouds=c,Dark=d,SnapshotState=state};
   }catch{return null;}
  }
 }
}




