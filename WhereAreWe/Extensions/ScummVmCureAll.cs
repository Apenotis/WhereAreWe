using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using WhereAreWe;
namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        sealed class CureSnapshot
        {
            public object Owner;public State State;public CombatSnapshot Combat;public int Caster;public int[] Addresses;public byte[][] Rows;public uint Gems;
        }
        static bool SameCureContext(CombatSnapshot before,CombatSnapshot current)
        {
            if(before==null||current==null||before.PartyState==null||current.PartyState==null)return false;
            var a=before.PartyState;var b=current.PartyState;
            return before.Engine==current.Engine&&before.Combat==current.Combat&&before.Mode==current.Mode&&before.GameMode==current.GameMode&&
                a.Handle==b.Handle&&a.Party==b.Party&&a.Characters==b.Characters&&a.Count==b.Count&&a.MapAddress==b.MapAddress&&a.Map==b.Map&&a.Side==b.Side&&a.X==b.X&&a.Y==b.Y&&a.Direction==b.Direction;
        }
        static readonly ConditionalWeakTable<object,CureSnapshot> CureSnapshots=new ConditionalWeakTable<object,CureSnapshot>();
        static bool ValidCureAddresses(State state,int caster,int[] addresses)
        {
            if(state==null||addresses==null||addresses.Length==0||addresses.Length>state.Count||caster<0||caster>=addresses.Length)return false;
            var seen=new HashSet<int>();foreach(int address in addresses)if(address<0||address>=state.Count||!seen.Add(address))return false;
            return true;
        }
        public static object GetCureAllNative(object hacker,int caster,int[] addresses)
        {
            var combat=ReadCombat(hacker);var state=combat==null?null:combat.PartyState;if(!ValidCureAddresses(state,caster,addresses))return null;
            var h=hacker as MM45MemoryHacker;if(h==null)return null;
            var game=GameInfo(hacker) as MM45GameInfo;var status=GameStateNative(hacker) as MM45GameState;
            if(game==null||status==null)return null;
            var snapshot=new CureSnapshot{Owner=hacker,State=state,Combat=combat,Caster=caster,Addresses=(int[])addresses.Clone(),Rows=new byte[addresses.Length][],Gems=game.Party.Gems};
            var info=new MM45CureAllInfo{GameState=status,InCombat=status.InCombat,Conditions=new MMCondition[addresses.Length],HitPoints=new short[addresses.Length],HitPointsMax=new int[addresses.Length]};
            MM45Character healer=null;
            for(int i=0;i<addresses.Length;i++)
            {
                var row=PackCharacter(state,addresses[i]);if(row==null)return null;snapshot.Rows[i]=row;
                var character=MM45Character.Create(row,0,game);if(character==null)return null;
                info.Conditions[i]=character.Condition;info.HitPoints[i]=character.CurrentHP;info.HitPointsMax[i]=character.MaxHP;
                if(i==caster)healer=character;
            }
            info.CasterGems=snapshot.Gems;info.CasterSpellPoints=healer.CurrentSP;info.CasterSpells=healer.Spells;
            info.CasterClass=healer.BasicClass;info.CasterCondition=healer.Condition;
            var monsters=MonsterLocationsNative(hacker) as MonsterLocations;if(monsters==null)return null;
            foreach(var monster in monsters.Monsters.Values)if(monster.Active&&new Proximity(monster.Position,new System.Drawing.Point(state.X,state.Y)).Simple<4){info.MonstersNearby=true;break;}
            if(!SameCureContext(combat,ReadCombat(hacker)))return null;
            for(int i=0;i<addresses.Length;i++)if(!NativeInventoryUnchanged(state,addresses[i],snapshot.Rows[i]))return null;
            var gems=new byte[4];if(!Read(state.Handle,state.Party+5860,gems)||BitConverter.ToUInt32(gems,0)!=snapshot.Gems)return null;
            CureSnapshots.Add(info,snapshot);return info;
        }
        public static bool SetCureAllNative(object hacker,object value,int caster,int[] addresses)
        {
            CureSnapshot snapshot;var info=value as MM45CureAllInfo;
            if(info==null||!WritesEnabled()||!CureSnapshots.TryGetValue(info,out snapshot)||!ReferenceEquals(snapshot.Owner,hacker)||snapshot.Combat==null||snapshot.Combat.GameMode!=0||snapshot.Combat.Mode==2||!ValidCureAddresses(snapshot.State,caster,addresses)||caster!=snapshot.Caster||addresses.Length!=snapshot.Addresses.Length)return false;
            for(int i=0;i<addresses.Length;i++)if(addresses[i]!=snapshot.Addresses[i])return false;
            if(info.Conditions==null||info.HitPoints==null||info.Conditions.Length!=addresses.Length||info.HitPoints.Length!=addresses.Length)return false;
            var changes=new List<Change>();
            for(int i=0;i<addresses.Length;i++)
            {
                if(info.Conditions[i]==null)return false;
                var after=(byte[])snapshot.Rows[i].Clone();var condition=info.Conditions[i].GetBytes();
                if(condition==null||condition.Length!=16)return false;
                Buffer.BlockCopy(condition,0,after,MM45.Offsets.Condition,16);Buffer.BlockCopy(BitConverter.GetBytes(info.HitPoints[i]),0,after,MM45.Offsets.CurrentHP,2);
                if(i==caster)Buffer.BlockCopy(BitConverter.GetBytes(info.CasterSpellPoints),0,after,MM45.Offsets.CurrentSP,2);
                if(!PlanCharacter(snapshot.State,addresses[i],snapshot.Rows[i],after,changes))return false;
            }
            if(info.CasterGems!=snapshot.Gems)changes.Add(new Change(snapshot.State.Party+5860,BitConverter.GetBytes(info.CasterGems)));
            bool verified=false;Func<bool> guard=delegate()
            {
                if(!SameCureContext(snapshot.Combat,ReadCombat(hacker)))return false;
                if(verified)return true;
                for(int i=0;i<addresses.Length;i++)if(!NativeInventoryUnchanged(snapshot.State,addresses[i],snapshot.Rows[i]))return false;
                var gems=new byte[4];if(!Read(snapshot.State.Handle,snapshot.State.Party+5860,gems)||BitConverter.ToUInt32(gems,0)!=snapshot.Gems)return false;
                verified=true;return true;
            };
            return changes.Count==0?guard():Commit(hacker,snapshot.State,"CureAll",changes,guard);
        }
        public static bool SetCureAllChecked(object hacker,object value,int caster,int[] addresses)
        {
            if(IsScumm(hacker))return SetCureAllNative(hacker,value,caster,addresses);
            var h=hacker as MemoryHacker;var info=value as CureAllInfo;if(h==null||info==null)return false;
            h.SetCureAllInfo(info,caster,addresses);return true;
        }
    }
}
