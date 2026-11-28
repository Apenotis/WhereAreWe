using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal static class ScummVmSavePosition
    {
        private const int SaveVersion = 25;
        private const int EyeOfTheBeholderGameId = 5;
        private const int DarkMoonGameId = 6;
        private const int CharacterCount = 6;
        private const int CharacterRecordSize = 347;
        private const int TimestampSize = 32;
        private const int MaxThumbnailSize = 1024 * 1024;

        internal static bool TryRead(string path, GameNames game, out DungeonPosition position)
        {
            position = null;
            try
            {
                using (var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    bool compressed = file.ReadByte() == 0x1f && file.ReadByte() == 0x8b;
                    file.Position = 0;
                    if (!compressed)
                        return TryReadPayload(file, game, out position);

                    using (var gzip = new GZipStream(file, CompressionMode.Decompress))
                        return TryReadPayload(gzip, game, out position);
                }
            }
            catch (InvalidDataException) { return false; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static bool TryReadPayload(Stream input, GameNames game, out DungeonPosition position)
        {
            position = null;
            using (var reader = new BinaryReader(input, Encoding.UTF8, true))
            {
                // Layout in ScummVM v2026.4.0, engines/kyra/gui/saveload.cpp and saveload_eob.cpp.
                bool darkMoon = game == GameNames.EyeOfTheBeholder2;
                if (!ReadTag(reader, "WWSV") || reader.ReadByte() != (darkMoon ? DarkMoonGameId : EyeOfTheBeholderGameId)
                    || ReadBigEndian32(reader) != SaveVersion)
                    return false;

                bool hasTerminator = false;
                for (int i = 0; i < 1024 && !hasTerminator; i++)
                    hasTerminator = reader.ReadByte() == 0;
                if (!hasTerminator)
                    return false;

                reader.ReadUInt32(); // Platform flags are not needed for the position.
                if (!ReadTag(reader, "THMB"))
                    return false;
                uint thumbnailSize = ReadBigEndian32(reader);
                if (thumbnailSize < 9 || thumbnailSize > MaxThumbnailSize)
                    return false;

                int skip = (int)thumbnailSize - 8 + TimestampSize + CharacterCount * CharacterRecordSize;
                if (reader.ReadBytes(skip).Length != skip)
                    return false;

                int level = reader.ReadByte();
                reader.ReadSByte(); // Sublevel.
                int block = ReadBigEndian16(reader);
                int facing = ReadBigEndian16(reader);
                int levelCount = darkMoon ? ScummVmLivePosition.DarkMoonLevelCount : DungeonPosition.LevelCount;
                return DungeonPosition.TryDecode(level, block, facing, out position, levelCount);
            }
        }

        private static bool ReadTag(BinaryReader reader, string tag)
        {
            return Encoding.ASCII.GetString(reader.ReadBytes(tag.Length)) == tag;
        }

        private static int ReadBigEndian16(BinaryReader reader)
        {
            return (reader.ReadByte() << 8) | reader.ReadByte();
        }

        private static uint ReadBigEndian32(BinaryReader reader)
        {
            return ((uint)ReadBigEndian16(reader) << 16) | (uint)ReadBigEndian16(reader);
        }
    }
}
