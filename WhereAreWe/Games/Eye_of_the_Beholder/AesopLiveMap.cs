using System;
using System.Text;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal static class AesopLiveMap
    {
        internal const int GuestMemorySize = 640 * 1024;
        private const int MapCellCount = DungeonPosition.GridSize * DungeonPosition.GridSize;
        private const int CommandTailFromStartup = -0x90;
        private const int ObjectTableFromStartup = 0x22F10;
        private const int MapFromPosition = 0x684D;
        private static readonly byte[] Startup =
        {
            0x8b, 0x1e, 0x2c, 0x00, 0x8e, 0xda, 0xa3, 0x7d, 0x00, 0x8c, 0x06, 0x7b, 0x00,
            0x89, 0x1e, 0x77, 0x00, 0x89, 0x2e, 0x91, 0x00, 0xe8, 0x55, 0x01, 0xa1, 0x77, 0x00, 0x8e
        };
        // The game moves its objects within the DOS heap, so locate the kernel each time.
        private const int PositionFromKernelSignature = 44;
        private static readonly byte[] KernelSignature =
        {
            0x00, 0x69, 0x00, 0x6a, 0x00, 0x05, 0x00, 0x23, 0xc0,
            0x12, 0x00, 0x13, 0x00, 0x14, 0x00, 0x15, 0x00, 0x00
        };

        internal static bool IsGameImage(byte[] guest) => TryFindObjectTable(guest, out _);

        internal static bool TryFindObjectTable(byte[] guest, out int objectTable)
        {
            objectTable = 0;
            int startup = Extended.EmulatorSupport.FindBytes(guest, guest.Length, Startup, 0);
            int tail = startup + CommandTailFromStartup;
            if (tail < 0 || tail + 128 > guest.Length || guest[tail] > 126)
                return false;

            string arguments = Encoding.ASCII.GetString(guest, tail + 1, guest[tail]).Trim();
            if (!string.Equals(arguments, "eye start", StringComparison.OrdinalIgnoreCase))
                return false;
            objectTable = startup + ObjectTableFromStartup;
            return objectTable < guest.Length;
        }

        internal static bool TryRead(byte[] guest, out DungeonPosition position, out int mapOffset)
        {
            position = null;
            mapOffset = 0;
            int found = Extended.EmulatorSupport.FindBytes(guest, guest.Length, KernelSignature, 0);
            if (found < 0 || Extended.EmulatorSupport.FindBytes(guest, guest.Length, KernelSignature, found + 1) >= 0)
                return false;
            int fields = found + PositionFromKernelSignature;
            int map = fields + MapFromPosition;
            if (map > guest.Length - MapCellCount)
                return false;

            int x = guest[fields], y = guest[fields + 1];
            if (x >= DungeonPosition.GridSize || y >= DungeonPosition.GridSize ||
                !DungeonPosition.TryDecode(guest[fields + 3], y * DungeonPosition.GridSize + x,
                    guest[fields + 2], out position, AesopSaveMap.LevelCount)
                || guest[map + position.Block] != 0xff)
                return false;

            // An unrelated or relocated buffer must not appear as a solid or empty maze.
            int floor = 0;
            for (int i = 0; i < MapCellCount; i++)
                if (guest[map + i] == 0xff)
                    floor++;
            if (floor == 0 || floor == MapCellCount)
                return false;

            mapOffset = map;
            return true;
        }
    }
}
