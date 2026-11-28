using System;using System.Diagnostics;using WhereAreWe;
namespace WhereAreWe.Extended{
 public static partial class ScummVmBridge{
  static string ClassifyShopButtons(byte[] buttons){
   if(buttons==null||buttons.Length!=288)return null;
   int[] left={12,46,80,114,148,182,216,250,284};
   for(int i=0;i<9;i++){int at=i*32;if(BitConverter.ToInt16(buttons,at)!=109||BitConverter.ToInt16(buttons,at+2)!=left[i]||BitConverter.ToInt16(buttons,at+4)!=129||BitConverter.ToInt16(buttons,at+6)!=left[i]+24||buttons[at+28]!=1)return null;}
   int active=-1;
   for(int i=0;i<4;i++){int frame=I(buttons,(4+i)*32+20),normal=8+i*2;if(frame==normal+1){if(active!=-1)return null;active=i;}else if(frame!=normal)return null;}
   return active<0?null:new[]{"Buy","Sell","Identify","Repair"}[active];
  }
  public static string NativeShopAction(object hacker){
   if(!IsScumm(hacker))return null;var s=Current(hacker);if(s==null)return null;
   var ui=ReadNativeUiSelection(hacker);if(ui==null||ui.LocationAction!=1||!ui.Inventory||CurrentShopBytes(hacker,s)==null)return null;
   var search=ShopSearches.GetValue(hacker,delegate(object key){return new ShopSearch();});
   lock(search){long dialog=search.Dialog,image=((Process)Field("m_processGame").GetValue(hacker)).MainModule.BaseAddress.ToInt64();if(!ValidShopDialog(s,dialog,image+0x69cfe10))return null;
    byte[] buttons;long customer;if(!ReadStableShopButtons(hacker,s,dialog,image+0x69cfe10,out buttons,out customer))return null;return ClassifyShopButtons(buttons);
   }
  }
  static bool SameShopUi(NativeUiSelection a,NativeUiSelection b){return a!=null&&b!=null&&a.Mode==b.Mode&&a.GameMode==b.GameMode&&a.LocationAction==b.LocationAction&&a.Inventory==b.Inventory&&a.ActiveIndex==b.ActiveIndex;}
  static bool ReadStableShopButtons(object hacker,State s,long dialog,long vtable,out byte[] buttons,out long customer){
   buttons=null;customer=0;var ui=ReadNativeUiSelection(hacker);if(ui==null||ui.LocationAction!=1||!ui.Inventory||!ValidShopDialog(s,dialog,vtable))return false;
   long owner=Pointer(s.Handle,dialog+0x580);var header=new byte[16];var finalHeader=new byte[16];if(!Read(s.Handle,dialog+0x20,header)||I(header,4)<9||I(header,4)>64)return false;long pointer=BitConverter.ToInt64(header,8);var first=new byte[288];var second=new byte[288];
   if(pointer<=0||!Read(s.Handle,pointer,first)||!Read(s.Handle,pointer,second)||!SameBytes(first,second)||!Read(s.Handle,dialog+0x20,finalHeader)||!SameBytes(header,finalHeader)||Pointer(s.Handle,dialog+0x580)!=owner||!ValidShopDialog(s,dialog,vtable)||!SameShopUi(ui,ReadNativeUiSelection(hacker)))return false;
   buttons=first;customer=owner;return true;
  }
 }
}
