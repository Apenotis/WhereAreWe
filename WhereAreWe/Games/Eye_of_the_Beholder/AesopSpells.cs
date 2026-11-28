using System;
using System.Collections.Generic;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal static class AesopSpells
    {
        private const int MemorizedOffset = 209;
        private const int RequestedOffset = 409;
        private const int SlotsPerLevel = 10;
        private const int SlotsPerSchool = 100;
        // Spell names ordered by circle in the English EYE.RES camp-menu text resources.
        private static readonly string[][] Mage =
        {
            new[] { "Armor", "Burning Hands", "Detect Magic", "Magic Missile", "Shield", "Shocking Grasp" },
            new[] { "Blur", "Detect Invisibility", "Improved Identify", "Invisibility", "Protection from Paralysis", "Melf's Acid Arrow" },
            new[] { "Dispel Magic", "Fireball", "Haste", "Hold Person", "Hold Undead", "Invisibility 10' Radius",
                "Lightning Bolt", "Slow", "Vampiric Touch", "Water Breathing" },
            new[] { "Fear", "Ice Storm", "Improved Invisibility", "Remove Curse" },
            new[] { "Cone of Cold", "Hold Monster", "Wall of Force" },
            new[] { "Death Spell", "Disintegrate", "Flesh to Stone", "Stone to Flesh", "True Seeing" },
            new[] { "Acid Storm", "Finger of Death", "Mordenkainen's Sword", "Power Word, Stun" },
            new[] { "Abi-Dalzim's Horrid Wilting", "Bigby's Clenched Fist" },
            new[] { "Energy Drain", "Meteor Swarm", "Power Word, Kill", "Time Stop" }
        };

        private static readonly string[][] Cleric =
        {
            new[] { "Bless", "Cause Light Wounds", "Cure Light Wounds", "Detect Magic", "Protection from Evil", "Turn Undead", "Lay On Hands" },
            new[] { "Aid", "Flame Blade", "Hold Person", "Resist Fire", "Resist Cold", "Spiritual Hammer", "Slow Poison" },
            new[] { "Create Food & Water", "Dispel Magic", "Magical Vestment", "Negative Plane Protection",
                "Prayer", "Protection from Fire", "Remove Paralysis", "Water Breathing" },
            new[] { "Blessed Warmth", "Cause Serious Wounds", "Cure Serious Wounds", "Free Action",
                "Neutralize Poison", "Poison", "Protection from Evil 10' Radius", "Protection from Lightning" },
            new[] { "Cause Critical Wounds", "Cure Critical Wounds", "Flame Strike", "Raise Dead", "Slay Living", "True Seeing" },
            new[] { "Harm", "Heal", "Heroes' Feast", "Sol's Searing Orb" },
            new[] { "Fire Storm", "Resurrection" }
        };

        internal static EobPreparedSpell[] Read(byte[] guest, int record)
        {
            var result = new List<EobPreparedSpell>();
            ReadSchool(guest, record + SlotsPerLevel, Mage, false, result);
            ReadSchool(guest, record + SlotsPerSchool + SlotsPerLevel, Cleric, true, result);
            return result.ToArray();
        }

        private static void ReadSchool(byte[] guest, int start, string[][] names, bool cleric, List<EobPreparedSpell> result)
        {
            for (int level = 0; level < names.Length; level++)
            for (int slot = 0; slot < names[level].Length; slot++)
            {
                int offset = start + level * SlotsPerLevel + slot;
                int ready = (sbyte)guest[offset + MemorizedOffset];
                int requested = (sbyte)guest[offset + RequestedOffset];
                if (ready < 0 || ready > SlotsPerLevel || requested > SlotsPerLevel)
                    continue;
                int count = Math.Max(ready, requested);
                for (int copy = 0; copy < count; copy++)
                    result.Add(new EobPreparedSpell(level + 1, cleric, copy < ready, names[level][slot]));
            }
        }
    }
}
