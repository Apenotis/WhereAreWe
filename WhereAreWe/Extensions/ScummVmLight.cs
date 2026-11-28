using System;
using WhereAreWe;
namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        static int NativeLightDistanceValue(int light,bool dark)
        {return light<0?0:light>0?5:dark?0:5;}
        static int ReadNativeLightDistance(State state,byte[] map)
        {
            var light=new byte[4];if(map==null||!Read(state.Handle,state.Party+5820,light))return 0;
            return NativeLightDistanceValue(I(light,0),((MM45MapFlags)BitConverter.ToUInt32(map,10)).HasFlag(MM45MapFlags.Dark));
        }
        public static int NativeLightDistance(object hacker)
        {var s=Current(hacker);return s==null?0:ReadNativeLightDistance(s,PackMap(s));}
    }
}
