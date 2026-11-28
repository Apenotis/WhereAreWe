using System;
using System.IO;
using System.Text;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal static class AesopSaveMap
    {
        internal const int LevelCount = 14;
        private const int PositionOffset = 252;
        private const int MapSize = DungeonPosition.GridSize * DungeonPosition.GridSize;
        private const int EntryDataOffset = 12;
        private const int DirectoryOffsets = 132;

        internal static bool TryRead(string path, out DungeonPosition position, out DungeonGeometry geometry)
        {
            position = null;
            geometry = null;
            try
            {
                using (var save = new BinaryReader(File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read)))
                {
                    if (save.BaseStream.Length < 4440 || save.ReadUInt16() != 0x001A)
                        return false;

                    save.BaseStream.Position = PositionOffset;
                    int x = save.ReadByte(), y = save.ReadByte(), facing = save.ReadByte(), level = save.ReadByte();
                    if (x >= DungeonPosition.GridSize || y >= DungeonPosition.GridSize ||
                        !DungeonPosition.TryDecode(level, y * DungeonPosition.GridSize + x, facing, out position, LevelCount))
                        return false;
                }

                var directory = new FileInfo(path).Directory;
                if (string.Equals(directory.Name, "SAVEGAME", StringComparison.OrdinalIgnoreCase))
                    directory = directory.Parent;
                string archive = Path.Combine(directory.FullName, "EYE.RES");
                geometry = ReadGeometry(archive, position.Level);
                return geometry != null;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static DungeonGeometry ReadGeometry(string path, int level)
        {
            using (var file = new BinaryReader(File.OpenRead(path)))
            {
                var stream = file.BaseStream;
                if (Encoding.ASCII.GetString(file.ReadBytes(14)) != "AESOP/16 V1.00" || stream.Length < 36)
                    return null;
                stream.Position = 24;
                long directory = file.ReadUInt32();
                int index = level + 4;
                long slot = directory + DirectoryOffsets + index * 4;
                if (directory < 36 || slot > stream.Length - 4)
                    return null;
                stream.Position = slot;
                long entry = file.ReadUInt32();
                if (entry < 36 || entry > stream.Length - EntryDataOffset - MapSize)
                    return null;
                stream.Position = entry + 8;
                if (file.ReadUInt32() != MapSize)
                    return null;
                return DecodeWalls(file.ReadBytes(MapSize));
            }
        }

        internal static DungeonGeometry DecodeWalls(byte[] cells, int offset = 0, int objects = 0, int level = 0)
        {
            const int size = DungeonPosition.GridSize;
            int stride = DungeonGeometry.BlockDataSize / MapSize;
            var walls = new byte[DungeonGeometry.BlockDataSize];
            var flags = new byte[DungeonGeometry.WallFlagCount];
            var features = new byte[DungeonGeometry.WallFlagCount];
            flags[0] = 1;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int block = offset + y * size + x;
                int edge = (block - offset) * stride;
                bool floor = cells[block] == 0xFF;
                walls[edge] = (byte)(floor && y > 0 && cells[block - size] == 0xFF ? 0 : 1);
                walls[edge + 1] = (byte)(floor && x < size - 1 && cells[block + 1] == 0xFF ? 0 : 1);
                walls[edge + 2] = (byte)(floor && y < size - 1 && cells[block + size] == 0xFF ? 0 : 1);
                walls[edge + 3] = (byte)(floor && x > 0 && cells[block - 1] == 0xFF ? 0 : 1);
            }
            flags[2] = 8;
            flags[3] = 9;
            for (int id = 4; id <= 7; id++)
                features[id] = 1;
            for (int id = 8; id <= 11; id++)
                features[id] = 5;
            flags[4] = 1;
            flags[6] = 8;
            flags[7] = 9;
            flags[8] = 1;
            flags[10] = 8;
            flags[11] = 9;
            var floorFeatures = objects >= 0x3000 ? new DungeonTileFeature[MapSize] : null;
            if (floorFeatures != null)
                AddLiveFeatures(cells, objects, level, walls, stride, floorFeatures);
            return new DungeonGeometry(walls, flags, features, distinguishOpenDoors: true, floorFeatures: floorFeatures);
        }

        private static void AddLiveFeatures(byte[] guest, int objects, int level, byte[] walls, int stride, DungeonTileFeature[] floorFeatures)
        {
            int end = Math.Min(guest.Length, objects + 0x8000);
            for (int entry = objects - 0x3000; entry <= end - 16; entry += 16)
            {
                if (BitConverter.ToUInt32(guest, entry + 4) != 0x00200000)
                    continue;
                int objectClass = BitConverter.ToInt32(guest, entry + 12);
                bool door = objectClass >= 2208 && objectClass <= 2229 && (objectClass - 2208) % 3 == 0;
                bool button = objectClass >= 2268 && objectClass <= 2280 && (objectClass - 2268) % 3 == 0;
                bool lever = objectClass >= 2244 && objectClass <= 2262 && (objectClass - 2244) % 3 == 0;
                // EYE.RES class entries for the visible mausoleum and marble floor objects.
                DungeonTileFeature floorFeature;
                switch (objectClass)
                {
                    case 2307:
                    case 2319: floorFeature = DungeonTileFeature.StairsUp; break;
                    case 2304:
                    case 2310: floorFeature = DungeonTileFeature.StairsDown; break;
                    case 2235: floorFeature = DungeonTileFeature.PressurePlate; break;
                    case 2289: floorFeature = DungeonTileFeature.Pit; break;
                    default: floorFeature = DungeonTileFeature.None; break;
                }
                if (!door && !button && !lever && floorFeature == DungeonTileFeature.None)
                    continue;
                int record = BitConverter.ToUInt16(guest, entry) * 16 + 2;
                if (record <= 2 || record > guest.Length - 12 || guest[record + 4] != level ||
                    BitConverter.ToUInt16(guest, record) != 0xffff)
                    continue;
                int x = guest[record + 2], y = guest[record + 3];
                if (x >= DungeonPosition.GridSize || y >= DungeonPosition.GridSize)
                    continue;

                int block = y * DungeonPosition.GridSize + x;
                int facings = guest[record + 5] & 0xf;
                bool disabled = (guest[record + 11] & 0x80) != 0;
                if (floorFeature != DungeonTileFeature.None)
                {
                    if (!disabled)
                        floorFeatures[block] = floorFeature;
                    continue;
                }
                if (!door && (facings == 0xf || disabled))
                    continue;
                for (int direction = 0; direction < 4; direction++)
                {
                    if ((facings & (1 << direction)) == 0)
                        continue;
                    int neighbor = Neighbor(x, y, direction);
                    if (neighbor < 0)
                        continue;
                    int fromCell = neighbor * stride + (direction ^ 2);
                    if (door)
                    {
                        byte id = (byte)(disabled ? 3 : 2);
                        int fromNeighbor = block * stride + direction;
                        walls[fromNeighbor] = (byte)((walls[fromNeighbor] & 0xc) + id);
                        walls[fromCell] = (byte)((walls[fromCell] & 0xc) + id);
                    }
                    else if (walls[fromCell] < 4)
                        walls[fromCell] += (byte)(lever ? 8 : 4);
                }
            }
        }

        private static int Neighbor(int x, int y, int direction)
        {
            const int size = DungeonPosition.GridSize;
            switch ((DungeonFacing)direction)
            {
                case DungeonFacing.North: return y > 0 ? (y - 1) * size + x : -1;
                case DungeonFacing.East: return x < size - 1 ? y * size + x + 1 : -1;
                case DungeonFacing.South: return y < size - 1 ? (y + 1) * size + x : -1;
                default: return x > 0 ? y * size + x - 1 : -1;
            }
        }
    }
}
