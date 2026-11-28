using System;
using System.Collections.Generic;

namespace WhereAreWe.EyeOfTheBeholder
{
    /// <summary>Decodes live data from recognized EOB I and EOB II DOS editions.</summary>
    internal sealed class DosEobSnapshot
    {
        private const int ItemSize = 14;
        internal const int ItemNameSize = 35;
        private const int NativeMapRecordSize = DungeonGeometry.BlockDataSize / 1024;
        private int MapRecordSize => layout.DarkMoon ? 10 : 9;
        private int WallTableSize => layout.WallFlagsOffset - layout.WallFeaturesOffset;

        internal const int DataSegmentSize = 0x10000;

        private readonly byte[] data;
        private readonly DosEobLayout layout;

        private DosEobSnapshot(byte[] data, DungeonPosition position, DosEobLayout layout)
        {
            this.data = data;
            this.layout = layout;
            Position = position;
        }

        internal DungeonPosition Position { get; }

        internal static bool TryRead(byte[] data, DosEobLayout layout, out DosEobSnapshot snapshot)
        {
            snapshot = null;
            int blockOffset = layout.PositionOffset + (layout.DarkMoon ? 4 : 2);
            if (data == null || data.Length != DataSegmentSize
                || !DungeonPosition.TryDecode(BitConverter.ToUInt16(data, layout.PositionOffset),
                    BitConverter.ToUInt16(data, blockOffset), BitConverter.ToUInt16(data, blockOffset + 2), out var position,
                    layout.DarkMoon ? ScummVmLivePosition.DarkMoonLevelCount : DungeonPosition.LevelCount))
                return false;

            snapshot = new DosEobSnapshot(data, position, layout);
            return true;
        }

        internal DungeonGeometry ReadGeometry()
        {
            var blocks = new byte[DungeonGeometry.BlockDataSize];
            for (int block = 0; block < 1024; block++)
            {
                int source = layout.MapOffset + block * MapRecordSize;
                int destination = block * NativeMapRecordSize;
                Buffer.BlockCopy(data, source, blocks, destination, 4);
                blocks[destination + 10] = (byte)(data[source + 4] & 7);
            }

            var flags = new byte[DungeonGeometry.WallFlagCount];
            var features = new byte[DungeonGeometry.WallFlagCount];
            Buffer.BlockCopy(data, layout.WallFlagsOffset, flags, 0, WallTableSize);
            Buffer.BlockCopy(data, layout.WallFeaturesOffset, features, 0, WallTableSize);
            return new DungeonGeometry(blocks, flags, features, darkMoon: layout.DarkMoon);
        }

        internal EobCharacter[] ReadParty()
        {
            var records = new byte[EobCharacter.NativeSize * EobCharacter.Count];
            for (int slot = 0; slot < EobCharacter.Count; slot++)
            {
                int source = layout.PartyOffset + (layout.DarkMoon ? 345 : 243) * slot;
                int destination = EobCharacter.NativeSize * slot;
                Buffer.BlockCopy(data, source, records, destination, 13);
                if (layout.DarkMoon)
                {
                    Buffer.BlockCopy(data, source + 27, records, destination + 38, 14);
                    Buffer.BlockCopy(data, source + 57, records, destination + 88, 160);
                    Buffer.BlockCopy(data, source + 221, records, destination + 252, 54);
                    Buffer.BlockCopy(data, source + 329, records, destination + 364, 4);
                    continue;
                }
                CopyHitPoints(source + 27, records, destination + 38);
                CopyHitPoints(source + 28, records, destination + 40);
                Buffer.BlockCopy(data, source + 29, records, destination + 42, 10);
                for (int level = 0; level < 5; level++)
                {
                    Buffer.BlockCopy(data, source + 55 + level * 6, records, destination + 88 + level * 10, 6);
                    Buffer.BlockCopy(data, source + 85 + level * 6, records, destination + 168 + level * 10, 6);
                }
                Buffer.BlockCopy(data, source + 119, records, destination + 252, 54);
            }
            return EobCharacter.ReadNative(records);
        }

        internal EobEncounter[] ReadEncounters(DungeonGeometry geometry)
        {
            var tiles = new byte[EobEncounter.SceneTileCount * 2];
            var bounds = new byte[EobEncounter.SceneTileCount * 4];
            var monsters = new byte[EobEncounter.MonsterCount * EobEncounter.MonsterSize];
            Buffer.BlockCopy(data, layout.VisibleTilesOffset, tiles, 0, tiles.Length);
            for (int index = 0; index < EobEncounter.MonsterCount; index++)
            {
                int source = layout.MonsterOffset + index * (layout.DarkMoon ? 30 : 28);
                int destination = index * EobEncounter.MonsterSize;
                Buffer.BlockCopy(data, source + 2, monsters, destination + 2, 2);
                Buffer.BlockCopy(data, source + 12, monsters, destination + 14, 4);
            }

            int backWall = ((int)Position.Facing + 2) & 3;
            for (int target = 0; target < EobEncounter.SceneTileCount; target++)
            {
                int left = 0;
                int right = 22;
                for (int source = 0; source < EobEncounter.SceneTileCount && right >= left; source++)
                {
                    int block = BitConverter.ToUInt16(tiles, source * 2);
                    if (block >= 1024)
                        return Array.Empty<EobEncounter>();
                    int wall = data[layout.MapOffset + block * MapRecordSize + backWall];
                    if (wall >= WallTableSize)
                        return Array.Empty<EobEncounter>();
                    int index = target * EobEncounter.SceneTileCount + source;
                    if ((data[layout.WallFlagsOffset + wall] & 8) != 0)
                    {
                        left = Math.Max(left, (sbyte)data[layout.SceneDoorClipOffset + index * 2]);
                        right = Math.Min(right, (sbyte)data[layout.SceneDoorClipOffset + index * 2 + 1]);
                    }
                    else if (data[layout.WallVmpOffset + wall] != 0)
                    {
                        int cut = (sbyte)data[layout.SceneWallClipOffset + index];
                        if (cut == -41)
                        {
                            right = -1;
                            break;
                        }
                        if (cut == -40)
                            continue;
                        if (cut > 0)
                            right = Math.Min(right, cut);
                        else
                            left = Math.Max(left, -cut);
                    }
                }

                bounds[target * 4] = (byte)left;
                // A zero-width clip region is invisible, including the full-occlusion marker.
                bounds[target * 4 + 2] = (byte)Math.Max(left, right);
            }

            return EobEncounter.ReadScene(Position, geometry, tiles, bounds, monsters);
        }

        internal EobPartyDetails ReadPartyDetails(EobCharacter character, byte[] itemNames)
        {
            var details = new EobPartyDetails();
            for (int slot = 0; slot < character.Inventory.Length; slot++)
            {
                int id = character.Inventory[slot];
                var queued = slot == 16 ? new HashSet<int>() : null;
                while (id > 0 && id < (layout.DarkMoon ? 600 : 500) && (queued == null || queued.Add(id)))
                {
                    int record = layout.ItemsOffset + id * ItemSize;
                    string name = (data[record + 2] & 0x40) != 0 ? ReadItemName(itemNames, data[record + 1]) : "";
                    if (name.Length == 0)
                        name = ReadItemName(itemNames, data[record]);
                    if (name.Length > 0)
                        details.Inventory.Add(new EobInventoryEntry(slot, name));
                    if (queued == null)
                        break;
                    id = BitConverter.ToInt16(data, record + 8);
                }
            }

            ReadSpells(character.MageSpells, layout.MageNamesOffset, layout.DarkMoon ? 32 : 25, false, details.Spells);
            ReadSpells(character.ClericSpells, layout.ClericNamesOffset, layout.DarkMoon ? 30 : 25, true, details.Spells);
            return details;
        }

        private string ReadItemName(byte[] itemNames, int index) =>
            itemNames != null && index < layout.ItemNameCount
                ? EobCharacter.DecodeText(itemNames, index * ItemNameSize, ItemNameSize) : "";

        private void ReadSpells(byte[] prepared, int offset, int count, bool cleric, List<EobPreparedSpell> spells)
        {
            var names = new string[count + 1];
            for (int id = 1; id <= count; id++)
            {
                int end = Array.IndexOf(data, (byte)0, offset, Math.Min(64, data.Length - offset));
                if (end <= offset)
                    break;
                names[id] = EobCharacter.DecodeText(data, offset, end - offset);
                offset = end + 1;
            }

            for (int i = 0; i < prepared.Length; i++)
            {
                int id = (sbyte)prepared[i];
                int index = Math.Abs(id);
                if (index > 0 && index < names.Length && !string.IsNullOrEmpty(names[index]))
                    spells.Add(new EobPreparedSpell(i / 10 + 1, cleric, id > 0, names[index]));
            }
        }

        private void CopyHitPoints(int source, byte[] destination, int offset)
        {
            int value = (sbyte)data[source];
            if (value < -10)
                value = data[source];
            destination[offset] = (byte)value;
            destination[offset + 1] = value < 0 ? (byte)0xff : (byte)0;
        }
    }
}
