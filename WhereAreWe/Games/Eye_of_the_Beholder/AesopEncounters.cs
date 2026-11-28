using System;
using System.Collections.Generic;
using System.Drawing;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal static class AesopEncounters
    {
        private const int SceneX = 7172;
        private const int SceneY = 7190;
        private const int SceneVisibility = 7208;
        private const int DescriptorSize = 16;
        private const int FirstMonsterClass = 1898;
        // NPC.W:hitpts is byte 3 after the 10-byte entities base.
        private const int HitPointsOffset = 13;
        private static readonly string[] MonsterNames =
        {
            "Feyr", "Minotaur", "Sword wraith", "Undead beast", "Shadow", "Chimera", "Hag", "Watch ghost",
            "Ogre slug", "Steel shadow", "Wight", "Scaladar", "Troll", "Wyvern", "Grey pudding",
            "Warrior shade", "Wizard shade", "Shambling mound", "Bone naga", "Spirit naga", "Groaning spirit",
            "Death knight", "Shadow hound", "Water weird", "Lich", "Lich image", "Flar", "Earth elemental",
            "Slithermorph", "Water elemental", "Big evil bad guy", "Grave mist"
        };

        internal static EobEncounter[] Read(byte[] guest, int objectTable, int map, DungeonPosition position)
        {
            var result = new List<EobEncounter>();
            if (position == null || objectTable < 0x3000 || map <= 0 ||
                map + SceneVisibility + EobEncounter.SceneTileCount > guest.Length)
                return result.ToArray();

            Point party = position.Tile;
            if (guest[map + SceneX + 16] != party.X || guest[map + SceneY + 16] != party.Y)
                return result.ToArray();
            var visible = new HashSet<Point>();
            for (int tile = 0; tile < EobEncounter.SceneTileCount; tile++)
            {
                int x = guest[map + SceneX + tile], y = guest[map + SceneY + tile];
                if (guest[map + SceneVisibility + tile] == 1 && x < DungeonPosition.GridSize && y < DungeonPosition.GridSize)
                    visible.Add(new Point(x, y));
            }

            var seen = new HashSet<int>();
            // The AESOP descriptor pool includes compacted level objects on both sides of the item table.
            int end = Math.Min(guest.Length, objectTable + 0x8000);
            for (int entry = objectTable - 0x3000; entry <= end - DescriptorSize; entry += DescriptorSize)
            {
                if (BitConverter.ToUInt16(guest, entry + 2) != 32 || BitConverter.ToUInt32(guest, entry + 4) != 0x00200000)
                    continue;
                int classIndex = BitConverter.ToInt32(guest, entry + 12) - FirstMonsterClass;
                if (classIndex < 0 || classIndex % 3 != 0 || classIndex / 3 >= MonsterNames.Length)
                    continue;
                int record = BitConverter.ToUInt16(guest, entry) * 16 + 2;
                if (record <= 2 || record > guest.Length - 30 || guest[record + 4] != position.Level ||
                    BitConverter.ToUInt16(guest, record) != 0xffff)
                    continue;

                var cell = new Point(guest[record + 2], guest[record + 3]);
                short hp = BitConverter.ToInt16(guest, record + HitPointsOffset);
                if (hp <= 0 || !visible.Contains(cell) || !seen.Add(record))
                    continue;
                int dx = cell.X - party.X, dy = cell.Y - party.Y;
                int distance, lateral;
                switch (position.Facing)
                {
                    case DungeonFacing.North: distance = -dy; lateral = dx; break;
                    case DungeonFacing.East: distance = dx; lateral = dy; break;
                    case DungeonFacing.South: distance = dy; lateral = -dx; break;
                    default: distance = -dx; lateral = -dy; break;
                }
                if (distance >= 0)
                    result.Add(new EobEncounter(distance, lateral, hp, null, MonsterNames[classIndex / 3]));
            }
            return result.ToArray();
        }
    }
}
