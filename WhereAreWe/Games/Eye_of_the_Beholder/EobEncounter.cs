using System;
using System.Collections.Generic;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class EobEncounter
    {
        internal const int SceneTileCount = 18;
        internal const int MonsterCount = 30;
        internal const int MonsterSize = 32;
        private const int PartySceneTile = 16;
        private const int FrontSceneTile = 13;

        internal int Distance { get; }
        internal int Lateral { get; }
        internal short? HitPoints { get; }
        internal short? MaxHitPoints { get; }
        internal string Name { get; }

        internal EobEncounter(int distance, int lateral, short? hitPoints, short? maxHitPoints, string name = null)
        {
            Distance = distance;
            Lateral = lateral;
            HitPoints = hitPoints;
            MaxHitPoints = maxHitPoints;
            Name = name;
        }

        internal static EobEncounter[] ReadScene(DungeonPosition position, DungeonGeometry geometry,
            byte[] tileIndices, byte[] clipBounds, byte[] monsterRecords)
        {
            int forward;
            switch (position.Facing)
            {
                case DungeonFacing.North: forward = -32; break;
                case DungeonFacing.East: forward = 1; break;
                case DungeonFacing.South: forward = 32; break;
                default: forward = -1; break;
            }

            // The renderer updates the scene table after moving or turning.
            if (BitConverter.ToUInt16(tileIndices, PartySceneTile * 2) != position.Block
                || BitConverter.ToUInt16(tileIndices, FrontSceneTile * 2) != ((position.Block + forward) & 1023))
                return Array.Empty<EobEncounter>();

            var result = new List<EobEncounter>();
            // EOB's scene renderer only passes tiles 0–14 to drawMonsters.
            for (int tile = 14; tile >= 0; tile--)
            {
                int block = BitConverter.ToUInt16(tileIndices, tile * 2);
                if (block == 0 || block >= 1024 || !geometry.HasMonster(block)
                    || BitConverter.ToInt16(clipBounds, tile * 4) == -1
                    || BitConverter.ToInt16(clipBounds, tile * 4) >= BitConverter.ToInt16(clipBounds, tile * 4 + 2))
                    continue;

                int distance = tile >= 12 ? 1 : tile >= 7 ? 2 : 3;
                int lateral = tile - (distance == 1 ? 13 : distance == 2 ? 9 : 3);
                for (int index = 0; index < MonsterCount; index++)
                {
                    int offset = index * MonsterSize;
                    if (BitConverter.ToUInt16(monsterRecords, offset + 2) != block)
                        continue;

                    short hp = BitConverter.ToInt16(monsterRecords, offset + 16);
                    if (hp > 0)
                        result.Add(new EobEncounter(distance, lateral, hp, BitConverter.ToInt16(monsterRecords, offset + 14)));
                }
            }
            return result.ToArray();
        }
    }
}
