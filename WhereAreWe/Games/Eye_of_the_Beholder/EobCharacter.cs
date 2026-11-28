using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class EobCharacter
    {
        internal const int Count = 6;
        internal const int NativeSize = 376;
        private static readonly Encoding GameEncoding = Encoding.GetEncoding(850);
        private static readonly string[] ClassesEn = { "Fighter", "Ranger", "Paladin", "Mage", "Cleric", "Thief" };
        private static readonly string[] ClassesDe = { "Kämpfer", "Waldläufer", "Paladin", "Magier", "Kleriker", "Dieb" };
        private static readonly int[][] ClassTracks =
        {
            new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 }, new[] { 4 }, new[] { 5 },
            new[] { 0, 4 }, new[] { 0, 5 }, new[] { 0, 3 }, new[] { 0, 3, 5 },
            new[] { 5, 3 }, new[] { 4, 5 }, new[] { 0, 4, 3 }, new[] { 1, 4 }, new[] { 4, 3 }
        };

        internal int Slot { get; }
        internal string Name { get; }
        internal short HitPoints { get; }
        internal short MaxHitPoints { get; }
        internal int? ArmorClass { get; }
        internal int ClassIndex { get; }
        internal string Levels { get; }
        internal short[] Inventory { get; } = new short[27];
        internal byte[] MageSpells { get; } = new byte[80];
        internal byte[] ClericSpells { get; } = new byte[80];
        internal EobPreparedSpell[] AesopSpells { get; }
        private readonly byte flags;
        private readonly uint effects;

        internal EobCharacter(int slot, string name, short hitPoints, short maxHitPoints, string levels,
            EobPreparedSpell[] spells)
        {
            Slot = slot;
            Name = name;
            HitPoints = hitPoints;
            MaxHitPoints = maxHitPoints;
            Levels = levels;
            ClassIndex = ClassTracks.Length;
            AesopSpells = spells;
        }

        private EobCharacter(byte[] data, int offset, int slot)
        {
            Slot = slot;
            Name = DecodeText(data, offset + 2, 21);
            flags = data[offset + 1];
            HitPoints = BitConverter.ToInt16(data, offset + 38);
            MaxHitPoints = BitConverter.ToInt16(data, offset + 40);
            ArmorClass = (sbyte)data[offset + 42];
            ClassIndex = data[offset + 45];
            var levelCount = ClassIndex < ClassTracks.Length ? ClassTracks[ClassIndex].Length : 1;
            Levels = string.Join("/", Enumerable.Range(0, levelCount).Select(i => data[offset + 49 + i]));
            effects = BitConverter.ToUInt32(data, offset + 364);
            for (int i = 0; i < Inventory.Length; i++)
                Inventory[i] = BitConverter.ToInt16(data, offset + 252 + i * 2);
            Buffer.BlockCopy(data, offset + 88, MageSpells, 0, MageSpells.Length);
            Buffer.BlockCopy(data, offset + 168, ClericSpells, 0, ClericSpells.Length);
        }

        internal static string DecodeText(byte[] data, int offset, int length)
        {
            int zero = Array.IndexOf(data, (byte)0, offset, length);
            return GameEncoding.GetString(data, offset, zero < 0 ? length : zero - offset).Trim();
        }

        internal static EobCharacter[] ReadNative(byte[] data)
        {
            var party = new List<EobCharacter>();
            for (int slot = 0; slot < Count; slot++)
            {
                int offset = NativeSize * slot;
                if ((data[offset + 1] & 1) != 0)
                    party.Add(new EobCharacter(data, offset, slot));
            }
            return party.ToArray();
        }

        internal string ClassName(bool german)
        {
            if (ClassIndex >= ClassTracks.Length)
                return "—";
            var names = german ? ClassesDe : ClassesEn;
            return string.Join("/", ClassTracks[ClassIndex].Select(type => names[type]));
        }

        internal string Condition(bool german)
        {
            if (!ArmorClass.HasValue)
                return "—";
            if (HitPoints <= -10) return german ? "Tot" : "Dead";
            if (HitPoints <= 0) return german ? "Bewusstlos" : "Unconscious";
            var conditions = new List<string>();
            if ((effects & 0x2000) != 0) conditions.Add(german ? "Gift verlangsamt" : "Poison slowed");
            else if ((flags & 2) != 0) conditions.Add(german ? "Vergiftet" : "Poisoned");
            if ((flags & 4) != 0) conditions.Add(german ? "Gelähmt" : "Paralyzed");
            if ((flags & 8) != 0) conditions.Add(german ? "Versteinert" : "Petrified");
            return conditions.Count == 0 ? (german ? "Gut" : "Fine") : string.Join(", ", conditions);
        }
    }
}
