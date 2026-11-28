using System;
using System.Collections.Generic;
using System.Drawing;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal enum DungeonFacing { North, East, South, West }

    internal sealed class DungeonPosition
    {
        internal const int GridSize = 32;
        internal const int LevelCount = 12;

        internal int Level { get; }
        internal int Block { get; }
        internal DungeonFacing Facing { get; }
        internal Point Tile => new Point(Block % GridSize, Block / GridSize);

        private DungeonPosition(int level, int block, DungeonFacing facing)
        {
            Level = level;
            Block = block;
            Facing = facing;
        }

        internal static bool TryDecode(int level, int block, int facing, out DungeonPosition position, int levelCount = LevelCount)
        {
            position = null;
            if (level < 1 || level > levelCount || block < 0 || block >= GridSize * GridSize
                || facing < (int)DungeonFacing.North || facing > (int)DungeonFacing.West)
                return false;

            position = new DungeonPosition(level, block, (DungeonFacing)facing);
            return true;
        }
    }

    internal sealed class DungeonExploration
    {
        private readonly HashSet<int> visited = new HashSet<int>();
        private readonly int levelCount;

        internal DungeonExploration(int levelCount = DungeonPosition.LevelCount)
        {
            this.levelCount = levelCount;
        }

        internal DungeonPosition Current { get; private set; }

        internal bool Observe(int level, int block, int facing)
        {
            if (!DungeonPosition.TryDecode(level, block, facing, out var position, levelCount))
                return false;

            Current = position;
            return visited.Add(TileKey(position.Level, position.Block));
        }

        internal bool IsVisited(int level, Point tile)
        {
            if (level < 1 || level > levelCount || tile.X < 0
                || tile.X >= DungeonPosition.GridSize || tile.Y < 0 || tile.Y >= DungeonPosition.GridSize)
                return false;

            return visited.Contains(TileKey(level, tile.Y * DungeonPosition.GridSize + tile.X));
        }

        internal void ImportVisited(int level, DungeonGeometry geometry)
        {
            for (int block = 0; block < DungeonPosition.GridSize * DungeonPosition.GridSize; block++)
            {
                if (geometry.WasVisited(block))
                    visited.Add(TileKey(level, block));
            }
        }

        internal void Reset()
        {
            visited.Clear();
            if (Current != null)
                visited.Add(TileKey(Current.Level, Current.Block));
        }

        private static int TileKey(int level, int block)
        {
            return level * DungeonPosition.GridSize * DungeonPosition.GridSize + block;
        }
    }
}
