using System;using System.Collections.Generic;using System.Drawing;using WhereAreWe;
namespace WhereAreWe.Extended {public static partial class ScummVmBridge {
 // Profile confirmed read-only against all46 instance anchors: Resource80,
 // Entry168, MonsterStruct200. No cache memory or C++ object is ever written.
 sealed class NativeCachedMonsterType {public State State;public long Engine,Cache,Types;public byte[] CacheHeader,TypesHeader,Entry,Row;public int Slot,Type;public NativeMonster Model;}
 static bool NativeCacheHeaderValid(byte[] header,int limit){if(header==null||header.Length!=16)return false;int capacity=I(header,0),count=I(header,4);long pointer=BitConverter.ToInt64(header,8);return count>0&&count<=limit&&capacity>=count&&capacity<=4096&&pointer>0&&pointer%8==0&&pointer<long.MaxValue-65536;}
 static byte[] NativeCachedMonsterRow(byte[] entries,long cache,long types,int slot,int typeCount){
  const int stride=168;if(entries==null||entries.Length==0||entries.Length%stride!=0||entries.Length>16*stride||slot<0||slot>=entries.Length/stride||typeCount<=0||typeCount>256||cache<=0||cache%8!=0||types<=0||types%8!=0||cache>=long.MaxValue-65536||types>=long.MaxValue-65536)return null;
  int type=I(entries,slot*stride);if(type<0||type>=typeCount)return null;var row=new byte[72];Buffer.BlockCopy(BitConverter.GetBytes((short)-128),0,row,0,2);Buffer.BlockCopy(BitConverter.GetBytes((short)-128),0,row,2,2);
  Buffer.BlockCopy(BitConverter.GetBytes(slot),0,row,8,4);Buffer.BlockCopy(BitConverter.GetBytes(type),0,row,12,4);Buffer.BlockCopy(BitConverter.GetBytes(cache+slot*stride+8),0,row,48,8);Buffer.BlockCopy(BitConverter.GetBytes(cache+slot*stride+88),0,row,56,8);Buffer.BlockCopy(BitConverter.GetBytes(types+type*200),0,row,64,8);return row;
 }
 static List<NativeCachedMonsterType> ReadNativeMonsterCache(CombatSnapshot snapshot){
  if(snapshot==null||snapshot.MonsterCount==0||!MonsterLayoutStillCurrent(snapshot,false))return null;var s=snapshot.PartyState;var cacheHeader=new byte[16];var typeHeader=new byte[16];
  if(Pointer(s.Handle,s.MapAddress+0x86c0)!=snapshot.Engine||!Read(s.Handle,s.MapAddress+0x86c8,cacheHeader)||!Read(s.Handle,s.MapAddress+0x8738,typeHeader)||!NativeCacheHeaderValid(cacheHeader,16)||!NativeCacheHeaderValid(typeHeader,256))return null;
  int count=I(cacheHeader,4),typeCount=I(typeHeader,4);long cache=BitConverter.ToInt64(cacheHeader,8),types=BitConverter.ToInt64(typeHeader,8);var entries=new byte[count*168];if(!Read(s.Handle,cache,entries))return null;
  for(int i=0;i<snapshot.MonsterCount;i++){
   int offset=i*72,slot=I(snapshot.MonsterData,offset+8);var expected=NativeCachedMonsterRow(entries,cache,types,slot,typeCount);if(expected==null||I(expected,12)!=I(snapshot.MonsterData,offset+12))return null;
   for(int b=48;b<72;b++)if(expected[b]!=snapshot.MonsterData[offset+b])return null;
  }
  var result=new List<NativeCachedMonsterType>();
  for(int slot=0;slot<count;slot++){
   var row=NativeCachedMonsterRow(entries,cache,types,slot,typeCount);if(row==null)return null;long descriptor=BitConverter.ToInt64(row,64);string name;var packed=NativeMonsterDescriptor(s,descriptor,out name);var voc=NativeString(s,descriptor+160,255);if(packed==null||voc==null)return null;
   int type=I(row,12);var model=new NativeMonster(type,packed,(MM45Side)snapshot.MonsterSide){German=s.German,Name=name,AttackVoc=System.Text.Encoding.GetEncoding(850).GetString(voc),EncounterIndex=-1,Position=new Point(-128,-128),CurrentHP=0,Killed=true};
   var entry=new byte[168];Buffer.BlockCopy(entries,slot*168,entry,0,168);result.Add(new NativeCachedMonsterType{State=s,Engine=snapshot.Engine,Cache=cache,Types=types,CacheHeader=cacheHeader,TypesHeader=typeHeader,Entry=entry,Row=row,Slot=slot,Type=type,Model=model});
  }
  var again=new byte[entries.Length];var cacheAgain=new byte[16];var typesAgain=new byte[16];
  return Read(s.Handle,cache,again)&&SameBytes(entries,again)&&Read(s.Handle,s.MapAddress+0x86c8,cacheAgain)&&SameBytes(cacheHeader,cacheAgain)&&Read(s.Handle,s.MapAddress+0x8738,typesAgain)&&SameBytes(typeHeader,typesAgain)&&MonsterLayoutStillCurrent(snapshot,false)?result:null;
 }
 static bool NativeCachedMonsterStillCurrent(NativeCachedMonsterType resource){
  if(resource==null)return false;var s=resource.State;var cache=new byte[16];var types=new byte[16];var entry=new byte[168];return Pointer(s.Handle,resource.Engine+0xd8)==s.MapAddress&&Pointer(s.Handle,s.MapAddress+0x86c0)==resource.Engine&&Read(s.Handle,s.MapAddress+0x86c8,cache)&&SameBytes(cache,resource.CacheHeader)&&Read(s.Handle,s.MapAddress+0x8738,types)&&SameBytes(types,resource.TypesHeader)&&Read(s.Handle,resource.Cache+resource.Slot*168,entry)&&SameBytes(entry,resource.Entry);
 }
}}
