using System;
using System.Drawing;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal enum DungeonEdge { Open, Wall, Door, DoorOpen }
    internal enum DungeonWallFeature { None, DoorButton, LeverOn, LeverOff, Lever, Niche, InteractiveObject }

    internal enum DungeonTileFeature { None, StairsUp, StairsDown, Pit, PressurePlate, Teleporter, WallOfForce }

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
        private readonly bool darkMoon;
        private readonly DungeonTileFeature[] floorFeatures;

        internal DungeonGeometry(byte[] blocks, byte[] wallFlags, byte[] specialWallTypes = null, bool distinguishOpenDoors = false, bool darkMoon = false,
            DungeonTileFeature[] floorFeatures = null)
        {
            this.blocks = blocks;
            this.wallFlags = wallFlags;
            this.specialWallTypes = specialWallTypes;
            this.distinguishOpenDoors = distinguishOpenDoors;
            this.darkMoon = darkMoon;
            this.floorFeatures = floorFeatures;
        }

        internal bool WasVisited(int block) => (blocks[block * BlockRecordSize + VisitFlagsOffset] & 2) != 0;

        internal bool HasMonster(int block) => (blocks[block * BlockRecordSize + 10] & 7) != 0;

        internal bool SameMap(DungeonGeometry other)
        {
            if (other == null || (floorFeatures == null) != (other.floorFeatures == null))
                return false;
            if (floorFeatures != null && !System.Linq.Enumerable.SequenceEqual(floorFeatures, other.floorFeatures))
                return false;
            if (other.distinguishOpenDoors != distinguishOpenDoors || other.darkMoon != darkMoon)
                return false;
            if (!System.Linq.Enumerable.SequenceEqual(specialWallTypes ?? Array.Empty<byte>(),
                other.specialWallTypes ?? Array.Empty<byte>()))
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

        internal bool HasWallFeatures => specialWallTypes != null;

        internal bool HasTileFeatures => floorFeatures != null || !distinguishOpenDoors;

        internal DungeonTileFeature TileFeatureAt(Point tile)
        {
            if (!HasTileFeatures)
                return DungeonTileFeature.None;
            int block = tile.Y * DungeonPosition.GridSize + tile.X;
            if (floorFeatures != null)
                return floorFeatures[block];
            int offset = block * BlockRecordSize;
            for (int direction = 0; direction < 4; direction++)
            {
                byte wall = blocks[offset + direction];
                if (darkMoon && wall == 74)
                    return DungeonTileFeature.WallOfForce;
                // These floor objects use wall IDs in the original EOB and Darkmoon level data.
                DungeonTileFeature feature = DungeonTileFeature.None;
                if (wall == 23) feature = DungeonTileFeature.StairsUp;
                else if (wall == 24) feature = DungeonTileFeature.StairsDown;
                else if (wall == (darkMoon ? 38 : 27)) feature = DungeonTileFeature.Pit;
                else if (darkMoon ? wall == 35 || wall == 36 : wall == 28)
                    feature = DungeonTileFeature.PressurePlate;
                else if (wall == (darkMoon ? 44 : 52)) feature = DungeonTileFeature.Teleporter;
                if (feature != DungeonTileFeature.None && (wallFlags[WallId(tile, (DungeonFacing)direction)] & 1) != 0)
                    return feature;
            }
            return DungeonTileFeature.None;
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
                case 5: return distinguishOpenDoors ? DungeonWallFeature.Lever : DungeonWallFeature.None;
                case 2:
                case 7:
                case 8:
                case 9: return distinguishOpenDoors ? DungeonWallFeature.None : DungeonWallFeature.InteractiveObject;
                case 10: return DungeonWallFeature.Niche;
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
