using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using WhereAreWe;
namespace WhereAreWe.Extended
{
 public static partial class ScummVmBridge
 {
  [StructLayout(LayoutKind.Sequential)] struct ShopMemoryRegion
  {public IntPtr Base,AllocationBase;public uint AllocationProtect;public UIntPtr Size;public uint State,Protect,Type;}
  [DllImport("kernel32.dll",SetLastError=true)] static extern UIntPtr VirtualQueryEx(IntPtr handle,IntPtr address,out ShopMemoryRegion region,UIntPtr size);
  sealed class ShopSearch {public long Cursor,Dialog,Generation;public bool Complete;}
  sealed class ShopReadIdentity {public object Owner;public State Context;public long Dialog,Customer,Generation,Offset;public byte[] Stock;}
  static readonly ConditionalWeakTable<ShopItem,ShopReadIdentity> ShopItems=new ConditionalWeakTable<ShopItem,ShopReadIdentity>();
  static bool SameShopContext(State a,State b){return a!=null&&b!=null&&a.Handle==b.Handle&&a.Party==b.Party&&a.Characters==b.Characters&&a.Count==b.Count&&a.MapAddress==b.MapAddress&&a.Map==b.Map&&a.Side==b.Side;}
  static bool ValidShopReadIdentity(ShopReadIdentity identity,object owner,State state,ShopItem item,long dialog,long customer,long generation,byte[] stock){return identity!=null&&item!=null&&ReferenceEquals(identity.Owner,owner)&&SameShopContext(identity.Context,state)&&identity.Offset==item.Offset&&identity.Dialog==dialog&&identity.Customer==customer&&identity.Generation==generation&&identity.Stock!=null&&stock!=null&&SameBytes(identity.Stock,stock);}
  public static object RegisterNativeShopItems(object value,object hacker)
  {
   var original=value as MM45Shops;var h=hacker as MM45MemoryHacker;if(original==null||h==null||!IsScumm(h))return value;var s=Current(h);if(s==null)return value;
   var stock=CurrentShopBytes(h,s);if(stock==null||!SameBytes(stock,original.CurrentBytes))return value;
   var search=ShopSearches.GetValue(h,delegate(object key){return new ShopSearch();});lock(search)
   {
    long image=((Process)Field("m_processGame").GetValue(h)).MainModule.BaseAddress.ToInt64();byte[] buttons;long customer;
    if(!ReadStableShopButtons(h,s,search.Dialog,image+0x69cfe10,out buttons,out customer)||ClassifyShopButtons(buttons)!="Buy")return value;
    // Original GetShopItems caches objects. Return fresh wrappers so an older
    // caller's items never acquire a newer read's identity through that cache.
    var copy=new MM45Shops(h.Memory.CloudsideStore1,(byte[])original.CloudBytes.Clone(),h.Memory.DarksideStore1,(byte[])original.DarkBytes.Clone(),h.Memory.CurrentStoreWeapons,(byte[])original.CurrentBytes.Clone());
    copy.Screen=original.Screen;copy.InShop=original.InShop;
    foreach(var item in copy.CurrentDisplay)ShopItems.Add(item,new ShopReadIdentity{Owner=h,Context=s,Dialog=search.Dialog,Customer=customer,Generation=search.Generation,Offset=item.Offset,Stock=(byte[])stock.Clone()});return copy;
   }
  }
  static readonly ConditionalWeakTable<object,ShopSearch> ShopSearches=new ConditionalWeakTable<object,ShopSearch>();
  static State ShopCharacterLayout(State s,long dialog)
  {return new State{Handle=s.Handle,Party=s.Party,Characters=dialog+0x108,Count=1,Map=s.Map,Side=s.Side,MapAddress=s.MapAddress,X=s.X,Y=s.Y,Direction=s.Direction};}
  static bool ValidShopDialog(State s,long dialog,long vtable)
  {
   if(dialog==0||Pointer(s.Handle,dialog)!=vtable)return false;
   long old=Pointer(s.Handle,dialog+0x580),delta=old-s.Characters;
   if(delta<0||delta%1144!=0||delta/1144>=s.Count)return false;
   var packed=PackCharacter(ShopCharacterLayout(s,dialog),0,true);
   return packed!=null&&Pointer(s.Handle,dialog)==vtable&&Pointer(s.Handle,dialog+0x580)==old;
  }
  static byte[] CurrentShopBytes(object hacker,State s)
  {
   var ui=ReadNativeUiSelection(hacker);if(ui==null)return null;
   var search=ShopSearches.GetValue(hacker,delegate(object key){return new ShopSearch();});
   lock(search)
   {
    if(ui.LocationAction!=1||!ui.Inventory)
    {if(search.Dialog!=0)search.Generation++;search.Cursor=search.Dialog=0;search.Complete=false;return new byte[144];}
    long image=((Process)Field("m_processGame").GetValue(hacker)).MainModule.BaseAddress.ToInt64();
    long vtable=image+0x69cfe10;
    if(!ValidShopDialog(s,search.Dialog,vtable))
    {
     if(search.Dialog!=0){search.Generation++;search.Cursor=0;search.Complete=false;}
     search.Dialog=0;
     // The dialog is a transient heap object, not Party._itemsCharacter.
     // Incremental read-only search: at most 8 MiB and 512 regions per poll.
     // Exact-build vtable, active-character owner and full inventory layout
     // must agree before any data is exposed. No arbitrary pointer writes.
     int budget=8*1024*1024,queries=0;
     while(!search.Complete&&budget>0&&queries++<512)
     {
      ShopMemoryRegion region;
      if(VirtualQueryEx(s.Handle,new IntPtr(search.Cursor),out region,new UIntPtr((uint)Marshal.SizeOf(typeof(ShopMemoryRegion))))==UIntPtr.Zero)
      {search.Complete=true;break;}
      long start=region.Base.ToInt64(),size=(long)region.Size.ToUInt64(),end=start+size;
      if(size<=0||end<=search.Cursor){search.Complete=true;break;}
      if(region.State!=0x1000||region.Type!=0x20000||(region.Protect&0x101)!=0||(region.Protect&0xcc)==0)
      {search.Cursor=end;continue;}
      long address=Math.Max(start,search.Cursor);int length=(int)Math.Min(Math.Min(end-address,256*1024),budget);
      var bytes=new byte[length];search.Cursor=address+length;budget-=length;
      if(!Read(s.Handle,address,bytes))continue;
      byte first=(byte)vtable;
      for(int i=0;i+8<=bytes.Length;i+=8)
       if(bytes[i]==first&&BitConverter.ToInt64(bytes,i)==vtable&&ValidShopDialog(s,address+i,vtable))
       {search.Dialog=address+i;search.Generation++;break;}
      if(search.Dialog!=0)break;
     }
    }
    if(search.Dialog==0)return null;
    long customer=Pointer(s.Handle,search.Dialog+0x580);var character=PackCharacter(ShopCharacterLayout(s,search.Dialog),0,true);var repeated=PackCharacter(ShopCharacterLayout(s,search.Dialog),0,true);
    if(character==null||repeated==null||!SameBytes(character,repeated)||Pointer(s.Handle,search.Dialog+0x580)!=customer||!ValidShopDialog(s,search.Dialog,vtable)||!SameShopUi(ui,ReadNativeUiSelection(hacker)))return null;
    var result=new byte[144];Buffer.BlockCopy(character,166,result,0,144);return result;
   }
  }
  static bool WriteCurrentShopItem(object hacker,State s,long offset,byte[] bytes,ShopItem item)
  {
   ShopReadIdentity identity;if(item==null||!ShopItems.TryGetValue(item,out identity)||!ReferenceEquals(identity.Owner,hacker)||!SameShopContext(identity.Context,s)||identity.Offset!=item.Offset)return false;
   if(!WritesEnabled()||offset<0||offset>140||offset%4!=0||bytes==null||bytes.Length!=4)return false;
   if(CurrentShopBytes(hacker,s)==null)return false;
   var search=ShopSearches.GetValue(hacker,delegate(object key){return new ShopSearch();});
   lock(search)
   {
    long dialog=search.Dialog,image=((Process)Field("m_processGame").GetValue(hacker)).MainModule.BaseAddress.ToInt64(),vtable=image+0x69cfe10;
    if(dialog!=identity.Dialog||search.Generation!=identity.Generation||Pointer(s.Handle,dialog+0x580)!=identity.Customer)return false;
    byte[] initialButtons;long customer;if(!ReadStableShopButtons(hacker,s,dialog,vtable,out initialButtons,out customer)||ClassifyShopButtons(initialButtons)!="Buy")return false;
    var inventoryHeaders=new byte[4][];for(int category=0;category<4;category++){inventoryHeaders[category]=new byte[24];if(!Read(s.Handle,dialog+0x108+776+category*48,inventoryHeaders[category]))return false;}
    Func<bool> alive=delegate(){byte[] buttons;long owner;if(!ReadStableShopButtons(hacker,s,dialog,vtable,out buttons,out owner)||owner!=customer||!SameBytes(initialButtons,buttons)||ClassifyShopButtons(buttons)!="Buy")return false;for(int category=0;category<4;category++){var current=new byte[24];if(!Read(s.Handle,dialog+0x108+776+category*48,current)||!SameBytes(inventoryHeaders[category],current))return false;}return true;};
    if(!alive())return false;
    var layout=ShopCharacterLayout(s,dialog);var before=PackCharacter(layout,0,true);if(before==null)return false;
    var currentStock=new byte[144];Buffer.BlockCopy(before,166,currentStock,0,144);if(!ValidShopReadIdentity(identity,hacker,s,item,dialog,customer,search.Generation,currentStock))return false;
    var after=(byte[])before.Clone();Buffer.BlockCopy(bytes,0,after,166+(int)offset,4);
    var changes=new List<Change>();if(!PlanCharacter(layout,0,before,after,changes))return false;
    bool success=changes.Count==0?alive():Commit(hacker,s,"CurrentShopItem-"+offset,changes,alive);if(success)Buffer.BlockCopy(bytes,0,identity.Stock,(int)offset,4);return success;
   }
  }
 }
}
