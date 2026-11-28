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

        internal static DungeonGeometry DecodeWalls(byte[] cells, int offset = 0)
        {
            const int size = DungeonPosition.GridSize;
            int stride = DungeonGeometry.BlockDataSize / MapSize;
            var walls = new byte[DungeonGeometry.BlockDataSize];
            var flags = new byte[DungeonGeometry.WallFlagCount];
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
            return new DungeonGeometry(walls, flags);
        }
    }
}
