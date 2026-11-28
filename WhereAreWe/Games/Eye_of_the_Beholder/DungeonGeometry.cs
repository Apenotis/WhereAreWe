using System;
using System.Drawing;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal enum DungeonEdge { Open, Wall, Door, DoorOpen }
    internal enum DungeonWallFeature { None, DoorButton, LeverOn, LeverOff, Lever }

    internal sealed class DungeonGeometry
    {
        private const int BlockRecordSize = 12;
        private const int VisitFlagsOffset = 8;
        private const int BlocksPerLevel = DungeonPosition.GridSize * DungeonPosition.GridSize;

        internal const int BlockDataSize = BlocksPerLevel * BlockRecordSize;
        internal const int WallFlagCount = 256;
        private readonly byte[] blocks;
        private readonly byte[] wallFlags;
        private readonly byte[] specialWallTypes;
        private readonly bool distinguishOpenDoors;

        internal DungeonGeometry(byte[] blocks, byte[] wallFlags, byte[] specialWallTypes = null, bool distinguishOpenDoors = false)
        {
            this.blocks = blocks;
            this.wallFlags = wallFlags;
            this.specialWallTypes = specialWallTypes;
            this.distinguishOpenDoors = distinguishOpenDoors;
        }

        internal bool WasVisited(int block) => (blocks[block * BlockRecordSize + VisitFlagsOffset] & 2) != 0;

        internal bool HasMonster(int block) => (blocks[block * BlockRecordSize + 10] & 7) != 0;

        internal bool SameMap(DungeonGeometry other)
        {
            if (other == null)
                return false;
            for (int i = 0; i < wallFlags.Length; i++)
            {
                if ((wallFlags[i] & 9) != (other.wallFlags[i] & 9))
                    return false;
            }
            for (int block = 0; block < BlocksPerLevel; block++)
            {
                int offset = block * BlockRecordSize;
                for (int direction = 0; direction < 4; direction++)
                {
                    if (blocks[offset + direction] != other.blocks[offset + direction])
                        return false;
                }
                if (WasVisited(block) != other.WasVisited(block))
                    return false;
            }
            return true;
        }

        internal DungeonWallFeature FeatureAt(Point tile, DungeonFacing direction)
        {
            if (specialWallTypes == null)
                return DungeonWallFeature.None;
            switch (specialWallTypes[WallId(tile, direction)])
            {
                case 1: return DungeonWallFeature.DoorButton;
                case 3: return DungeonWallFeature.LeverOn;
                case 4: return DungeonWallFeature.LeverOff;
                case 5: return DungeonWallFeature.Lever;
                default: return DungeonWallFeature.None;
            }
        }

        internal DungeonEdge EdgeAt(Point tile, DungeonFacing direction)
        {
            byte id = WallId(tile, direction);
            var flags = wallFlags[id];
            if ((flags & 8) != 0)
                return distinguishOpenDoors && (flags & 1) != 0 ? DungeonEdge.DoorOpen : DungeonEdge.Door;
            return (flags & 1) != 0 ? DungeonEdge.Open : DungeonEdge.Wall;
        }

        private byte WallId(Point tile, DungeonFacing direction)
        {
            int block = tile.Y * DungeonPosition.GridSize + tile.X;
            // Kyra uses the opposite face of the destination block for movement and rendering.
            int delta;
            switch (direction)
            {
                case DungeonFacing.North: delta = -DungeonPosition.GridSize; break;
                case DungeonFacing.East: delta = 1; break;
                case DungeonFacing.South: delta = DungeonPosition.GridSize; break;
                default: delta = -1; break;
            }

            int neighbor = (block + delta + BlocksPerLevel) % BlocksPerLevel;
            int opposite = (int)direction ^ 2;
            return blocks[neighbor * BlockRecordSize + opposite];
        }
    }
}
