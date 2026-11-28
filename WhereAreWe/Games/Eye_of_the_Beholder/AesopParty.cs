using System;
using System.Collections.Generic;
using System.Linq;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal static class AesopParty
    {
        private const int RecordSize = 624;
        private const int NameOffset = 137;
        private const int LevelOffset = 163;
        private const int HpOffset = 171;
        private const int InventoryOffset = 81;
        private const int EquipmentOffset = 109;
        private static readonly int[] EquipmentSlots = { 17, 18, 0, 19, 20, 21, 1, 22, 23, 24, 25, 26 };
        private static readonly string[] ItemNames =
        {
            "Axe", "Long sword", "Short sword", "Dagger", "Bow", "Spear", "Halberd", "Mace", "Flail",
            "Staff", "Sling", "Dart", "Arrow", "Rock", "Banded mail", "Chain mail", "Helm", "Leather armor",
            "Plate mail", "Scale mail", "Shield", "Thieves' tools", "Spellbook", "Holy symbol", "Rations",
            "Leather boots", "Robe", "Ring of protection", "Bracers of protection", "Necklace of adornment",
            "Two-handed sword", "Sceptre of kingly might", "Cloak of protection", "Green crystal hammer",
            "Potion of giant strength", "Potion of healing", "Potion of extra healing", "Potion of poison",
            "Potion of vitality", "Potion of speed", "Potion of invisibility", "Potion of cure poison",
            "Ring of adornment", "Ring of wizardry", "Ring of sustenance", "Ring of feather falling"
        };
        private static readonly byte[] Header =
        {
            0x00, 0x00, 0x00, 0x00, 0x25, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff
        };

        internal static EobCharacter[] Read(byte[] guest)
        {
            EobCharacter[] result = null;
            for (int start = 0; (start = Extended.EmulatorSupport.FindBytes(guest, guest.Length, Header, start)) >= 0; start++)
            {
                int first = start + Header.Length;
                if (first + RecordSize * EobCharacter.Count > guest.Length || guest[first] != 0)
                    continue;
                var party = new List<EobCharacter>(EobCharacter.Count);
                for (int index = 0; index < EobCharacter.Count; index++)
                {
                    int record = first + index * RecordSize;
                    int slot = guest[record];
                    if (slot == 0xff)
                        continue;
                    if (slot >= EobCharacter.Count || party.Any(existing => existing.Slot == slot))
                        break;

                    string name = EobCharacter.DecodeText(guest, record + NameOffset, 20);
                    short hp = BitConverter.ToInt16(guest, record + HpOffset);
                    short maxHp = BitConverter.ToInt16(guest, record + HpOffset + 2);
                    var levels = guest.Skip(record + LevelOffset).Take(3).Where(level => level != 0).ToArray();
                    if (name.Length == 0 || name.Any(char.IsControl) || maxHp <= 0 || hp > maxHp ||
                        levels.Length == 0 || levels.Any(level => level > 40))
                        break;

                    var member = new EobCharacter(slot, name, hp, maxHp, string.Join("/", levels),
                        AesopSpells.Read(guest, record));
                    for (int bagSlot = 0; bagSlot < 14; bagSlot++)
                        member.Inventory[bagSlot + 2] = BitConverter.ToInt16(guest, record + InventoryOffset + bagSlot * 2);
                    for (int equipSlot = 0; equipSlot < EquipmentSlots.Length; equipSlot++)
                        member.Inventory[EquipmentSlots[equipSlot]] = BitConverter.ToInt16(guest, record + EquipmentOffset + equipSlot * 2);
                    party.Add(member);
                }

                if (party.Count < 4)
                    continue;
                if (result != null)
                    return null;
                result = party.ToArray();
            }
            return result;
        }

        internal static EobPartyDetails ReadInventory(byte[] guest, int objectTable, EobCharacter character)
        {
            if (character == null || objectTable <= 0)
                return null;

            var details = new EobPartyDetails();
            if (character.AesopSpells != null)
                details.Spells.AddRange(character.AesopSpells);
            for (int slot = 0; slot < character.Inventory.Length; slot++)
            {
                int id = character.Inventory[slot];
                if (id <= 0)
                    continue;
                int entry = objectTable + id * 16;
                if (entry > guest.Length - 16)
                    continue;
                int address = BitConverter.ToUInt16(guest, entry) * 16;
                if (address <= 0 || address > guest.Length - 16)
                    continue;
                int itemClass = BitConverter.ToInt32(guest, entry + 12);
                string name;
                if (itemClass >= 1323 && itemClass < 1323 + ItemNames.Length)
                    name = ItemNames[itemClass - 1323];
                else if (itemClass == 1375)
                    name = "Paladin holy symbol";
                else if (itemClass == 1376)
                    name = "Wand";
                else if (itemClass == 1377)
                    name = "Scroll";
                else
                    continue;
                details.Inventory.Add(new EobInventoryEntry(slot, name));
            }
            return details;
        }
    }
}
