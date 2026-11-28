using System;
using System.Drawing;
using WhereAreWe;
namespace WhereAreWe.Extended
{
 public static partial class ScummVmBridge
 {
  sealed class NativeMapGrid
  {
   public byte[][] Quads=new byte[4][];
   public long[] Addresses=new long[4];
   public Size Size;
  }
  static Size NativeMapSize(int north,int east,int flags,int flags2)
  {
   uint combined=(uint)(flags&65535)|((uint)flags2<<16);
   if(((MM45MapFlags)combined).HasFlag(MM45MapFlags.Outdoor))return new Size(16,16);
   return new Size(east!=0?32:16,north!=0?32:16);
  }
  static Size NativeMapSize(byte[] row)
  {return NativeMapSize(I(row,3076),I(row,3080),I(row,3092),I(row,3096));}
  static NativeMapGrid ResolveMapGrid(byte[][] rows,long firstAddress,int map)
  {
   if(rows==null||rows.Length!=9||map<1||map>255)return null;
   foreach(var row in rows)if(row==null||row.Length!=3816)return null;
   if(I(rows[0],3072)!=map||I(rows[0],3808)!=map)return null;
   var grid=new NativeMapGrid{Size=NativeMapSize(rows[0])};
   int east=I(rows[0],3080),north=I(rows[0],3076);int[] ids={map,east,north,0};
   if(grid.Size.Width==32&&grid.Size.Height==32)
   {
    int fromEast=0,fromNorth=0;
    foreach(var row in rows)
    {
     if(I(row,3808)==east)fromEast=I(row,3076);
     if(I(row,3808)==north)fromNorth=I(row,3080);
    }
    if(fromEast!=0&&fromNorth!=0&&fromEast!=fromNorth)return null;
    ids[3]=fromEast!=0?fromEast:fromNorth;
   }
   for(int quad=0;quad<4;quad++)
   {
    if(quad%2*16>=grid.Size.Width||quad/2*16>=grid.Size.Height)continue;
    if(ids[quad]<=0||ids[quad]>255)return null;
    for(int index=0;index<9;index++)
     if(I(rows[index],3808)==ids[quad]&&I(rows[index],3072)==ids[quad])
     {grid.Quads[quad]=rows[index];grid.Addresses[quad]=firstAddress+index*3816;break;}
    if(grid.Quads[quad]==null)return null;
   }
   return grid;
  }
  static NativeMapGrid ReadMapGrid(State s)
  {
   var all=new byte[3816*9];if(!Read(s.Handle,s.MapAddress+8,all))return null;
   var rows=new byte[9][];
   for(int index=0;index<9;index++)
   {rows[index]=new byte[3816];Buffer.BlockCopy(all,index*3816,rows[index],0,3816);}
   var grid=ResolveMapGrid(rows,s.MapAddress+8,s.Map);if(grid==null)return null;
   // Reject partially replaced neighbours as well as a changed primary map.
   for(int quad=0;quad<4;quad++)
   {
    if(grid.Quads[quad]==null)continue;
    var header=new byte[28];var id=new byte[4];
    if(!Read(s.Handle,grid.Addresses[quad]+3072,header)||!Read(s.Handle,grid.Addresses[quad]+3808,id))return null;
    for(int i=0;i<header.Length;i++)if(header[i]!=grid.Quads[quad][3072+i])return null;
    if(I(id,0)!=I(grid.Quads[quad],3808))return null;
   }
   var position=new byte[12];var side=new byte[4];
   if(!Read(s.Handle,s.FileManager,side)||I(side,0)!=s.Side)return null;
   if(!Read(s.Handle,s.Party+0x478,position)||I(position,0)!=s.Direction||BitConverter.ToInt16(position,4)!=s.X||BitConverter.ToInt16(position,6)!=s.Y||I(position,8)!=s.Map)return null;
   return grid;
  }
  static byte[] PackAppearance(byte[] native)
  {
   if(native==null)return null;var bytes=new byte[768];
   for(int cell=0;cell<256;cell++)
   {bytes[cell*2]=native[cell*4];bytes[cell*2+1]=native[cell*4+1];bytes[512+cell]=(byte)((I(native,1024+cell*8)&0xf8)|(I(native,1028+cell*8)&7));}
   return bytes;
  }
  static bool ReadMapVirtual(MM45MemoryHacker target,State s,long offset,byte[] buffer,int size)
  {
   var memory=target.Memory;
   int[] appearance={memory.MapAppearance1,memory.MapAppearance2,memory.MapAppearance3,memory.MapAppearance4};
   int[] flags={memory.MapFlags1,memory.MapFlags2,memory.MapFlags3,memory.MapFlags4};
   for(int quad=0;quad<4;quad++)
   {
    bool a=offset>=appearance[quad]&&offset+size<=appearance[quad]+768;
    bool f=offset>=flags[quad]&&offset+size<=flags[quad]+126;
    if(!a&&!f)continue;var grid=ReadMapGrid(s);if(grid==null||grid.Quads[quad]==null)return false;
    return a?Slice(PackAppearance(grid.Quads[quad]),appearance[quad],offset,buffer,size):Slice(PackMapData(grid.Quads[quad],s.Side,quad),flags[quad],offset,buffer,size);
   }
   return false;
  }
  static MapBytes CombineMapGrid(NativeMapGrid grid)
  {
   int width=grid.Size.Width,height=grid.Size.Height,cells=width*height;var bytes=new byte[cells*3];
   for(int quad=0;quad<4;quad++)
   {
    if(grid.Quads[quad]==null)continue;var packed=PackAppearance(grid.Quads[quad]);
    for(int y=0;y<16;y++)for(int x=0;x<16;x++)
    {
     int local=y*16+x,global=(y+quad/2*16)*width+x+quad%2*16;
     Buffer.BlockCopy(packed,local*2,bytes,global*2,2);bytes[cells*2+global]=packed[512+local];
    }
   }
   return new MapBytes(bytes,width,height);
  }
  private static MM45MapData ConvertMapQuadrant(NativeMapGrid grid, int side, int quadrant)
  {
   if (grid == null || quadrant < 0 || quadrant >= grid.Quads.Length || grid.Quads[quadrant] == null)
    return null;

   byte[] row = grid.Quads[quadrant];
   byte[] appearance = PackAppearance(row);
   byte[] metadata = PackMapData(row, side, quadrant);
   var result = new MM45MapData
   {
    Index = I(row, 3072) + side * 256,
    Side = (MM45Side)side,
    Appearance = new byte[512],
    Attributes = new byte[256],
    MapBytes = new MM45MapBytes(metadata),
    Cartography = new MM45MapCartography(),
   };

   Buffer.BlockCopy(appearance, 0, result.Appearance, 0, 512);
   Buffer.BlockCopy(appearance, 512, result.Attributes, 0, 256);
   byte[] visited = new byte[32];
   Buffer.BlockCopy(metadata, 92, visited, 0, visited.Length);
   result.Cartography.SetBytes(visited, new Size(16, 16));
   return result;
  }

  internal static MM45MapData MapDataNative(MM45MemoryHacker hacker, bool includeStrings, int quadrant)
  {
   var state = Current(hacker);
   if (state == null)
    return null;

   var result = ConvertMapQuadrant(ReadMapGrid(state), state.Side, quadrant == -1 ? 0 : quadrant);
   if (result == null)
    return null;

   result.Title = hacker.GetMapTitle(result.Index);
   result.Outside = hacker.IsSurface(result.Index);
   result.Town = hacker.IsTown(result.Index);
   result.VisibleObjects = hacker.GetVisibleObjects();
   result.SpecialSquares = hacker.GetSpecialSquares();
   if (includeStrings)
    result.ScriptInfo = hacker.GetScriptInfo() as MMScriptInfo;
   return result;
  }

  static MapBytes CombinedMapBytes(State s)
  {var grid=ReadMapGrid(s);return grid==null?null:CombineMapGrid(grid);}
  static byte[] PackGridCartography(NativeMapGrid grid)
  {
   var bytes=new byte[grid.Size.Width==16&&grid.Size.Height==16?32:128];
   for(int quad=0;quad<4;quad++)
   {
    var row=grid.Quads[quad];if(row==null)continue;
    for(int tile=0;tile<256;tile++)if(row[3536+tile]!=0)
    {int bit=quad*256+tile;bytes[bit/8]|=(byte)(1<<(7-bit%8));}
   }
   return bytes;
  }
  static bool NativeTile(State s,int x,int y,out long address,out int index)
  {
   address=0;index=0;var grid=ReadMapGrid(s);
   if(grid==null||x<0||y<0||x>=grid.Size.Width||y>=grid.Size.Height)return false;
   int quad=x/16+(y/16)*2;address=grid.Addresses[quad];index=y%16*16+x%16;return address!=0;
  }
  // Inspected x64 MazeObject stride32; map._objects/_objectSprites confirmed
  // read-only against all143 object-to-resource bindings in the test map.
  static System.Collections.Generic.Dictionary<Point,System.Collections.Generic.List<MM345VisibleObject>> ConvertNativeObjects(byte[] rows,byte[] sprites,long resources,Size size){
   if(rows==null||sprites==null||rows.Length%32!=0||rows.Length>166*32||sprites.Length%168!=0||sprites.Length>256*168||resources<=0||size.Width<1||size.Height<1)return null;
   var result=new System.Collections.Generic.Dictionary<Point,System.Collections.Generic.List<MM345VisibleObject>>();
   for(int i=0;i<rows.Length;i+=32){int x=BitConverter.ToInt16(rows,i),y=BitConverter.ToInt16(rows,i+2);if(x<0||y<0||x>=size.Width||y>=size.Height)continue;
    int id=I(rows,i+4),frame=I(rows,i+8),image=I(rows,i+12);if(id<0||id>=sprites.Length/168||frame<0||frame>255||image<0||image>255||rows[i+20]>1||I(sprites,id*168)!=image||BitConverter.ToInt64(rows,i+24)!=resources+id*168+8)return null;
    var packed=new byte[8];packed[0]=(byte)x;packed[1]=(byte)y;packed[2]=(byte)image;packed[3]=(byte)frame;var item=new MM45VisibleObject(packed,0);var point=new Point(x,y);System.Collections.Generic.List<MM345VisibleObject> list;
    if(!result.TryGetValue(point,out list)){list=new System.Collections.Generic.List<MM345VisibleObject>();result.Add(point,list);}list.Add(item);
   }return result;
  }
  public static object VisibleObjectsNative(object hacker){
   if(!IsScumm(hacker))return null;var s=Current(hacker);if(s==null)return null;var objects=new byte[16];var sprites=new byte[16];
   if(!Read(s.Handle,s.MapAddress+0x86f8,objects)||!Read(s.Handle,s.MapAddress+0x8728,sprites))return null;int count=I(objects,4);
   if(count<0||count>166||I(objects,0)<count||I(objects,0)>4096)return null;
   if(count==0){
    var confirmed=new byte[objects.Length];
    if(!Read(s.Handle,s.MapAddress+0x86f8,confirmed)||!SameBytes(objects,confirmed)||!SameReadContext(s,Current(hacker),true))return null;
    return new System.Collections.Generic.Dictionary<Point,System.Collections.Generic.List<MM345VisibleObject>>();
   }
   if(!NativeCacheHeaderValid(sprites,256))return null;long array=BitConverter.ToInt64(objects,8),resources=BitConverter.ToInt64(sprites,8);if(array<=0||array%8!=0)return null;
   var rows=new byte[count*32];var cache=new byte[I(sprites,4)*168];if(!Read(s.Handle,array,rows)||!Read(s.Handle,resources,cache))return null;
   var result=ConvertNativeObjects(rows,cache,resources,NativeMapSizeForObjects(s));if(result==null)return null;
   var again=new byte[rows.Length];var objectHeader=new byte[16];var spriteHeader=new byte[16];var cacheAgain=new byte[cache.Length];
   return Read(s.Handle,array,again)&&SameBytes(rows,again)&&Read(s.Handle,resources,cacheAgain)&&SameBytes(cache,cacheAgain)&&Read(s.Handle,s.MapAddress+0x86f8,objectHeader)&&SameBytes(objects,objectHeader)&&Read(s.Handle,s.MapAddress+0x8728,spriteHeader)&&SameBytes(sprites,spriteHeader)&&SameReadContext(s,Current(hacker),true)?result:null;
  }
  static Size NativeMapSizeForObjects(State s){var grid=ReadMapGrid(s);return grid==null?Size.Empty:grid.Size;}
 }
}
