using System;
using System.Collections.Generic;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class EobInventoryEntry
    {
        internal int Slot { get; }
        internal string Name { get; }

        internal EobInventoryEntry(int slot, string name)
        {
            Slot = slot;
            Name = name;
        }

        internal string SlotName(bool german)
        {
            if (Slot < 2)
                return "Hand " + (Slot + 1);
            if (Slot < 16)
                return (german ? "Rucksack " : "Pack ") + (Slot - 1);
            if (Slot == 16)
                return german ? "Köcher" : "Quiver";
            return (german ? "Ausrüstung " : "Equipment ") + (Slot - 16);
        }
    }

    internal sealed class EobPreparedSpell
    {
        internal int Level { get; }
        internal bool IsCleric { get; }
        internal bool IsReady { get; }
        internal string Name { get; }

        internal EobPreparedSpell(int level, bool isCleric, bool isReady, string name)
        {
            Level = level;
            IsCleric = isCleric;
            IsReady = isReady;
            Name = name;
        }
    }

    internal sealed class EobPartyDetails
    {
        internal List<EobInventoryEntry> Inventory { get; } = new List<EobInventoryEntry>();
        internal List<EobPreparedSpell> Spells { get; } = new List<EobPreparedSpell>();
    }
}
