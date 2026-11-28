using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class ScummVmLivePosition : IDisposable
    {
        // Official Windows x64 build of ScummVM 2026.4.0. The executable hash
        // binds the addresses to this layout, and the vtable identifies EOB I.
        private const string SupportedHash = "9ACC778864AC4964F2366A7B501DF3DED8D8C340A786DAF0FE40116FE3C688B6";
        private const int EngineAddress = 0x76A9DB8;
        private const int EobVtable = 0x6A14F20;
        private const int PositionAddress = 0x420;
        private const int WallFlagsPointer = 0x2E0;
        private const int LevelBlocksPointer = 0x2F0;
        private const int QueryAndRead = 0x0410;

        private readonly SafeProcessHandle handle;
        private readonly long imageBase;

        private ScummVmLivePosition(SafeProcessHandle handle, long imageBase)
        {
            this.handle = handle;
            this.imageBase = imageBase;
        }

        internal static ScummVmLivePosition TryConnect(Process process)
        {
            if (!Environment.Is64BitProcess)
                return null;

            try
            {
                using (var module = process.MainModule)
                using (var file = File.OpenRead(module.FileName))
                using (var sha = SHA256.Create())
                {
                    string hash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
                    if (!String.Equals(hash, SupportedHash, StringComparison.Ordinal))
                        return null;

                    var handle = OpenProcess(QueryAndRead, false, process.Id);
                    if (handle.IsInvalid)
                    {
                        handle.Dispose();
                        return null;
                    }

                    return new ScummVmLivePosition(handle, module.BaseAddress.ToInt64());
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (System.ComponentModel.Win32Exception) { return null; }
        }

        internal bool TryRead(out DungeonPosition position) => TryReadPosition(out _, out position);

        internal bool TryReadMap(out DungeonPosition position, out DungeonGeometry geometry)
        {
            geometry = null;
            if (!TryReadPosition(out long engine, out position))
                return false;

            var pointers = new byte[8];
            var flags = new byte[DungeonGeometry.WallFlagCount];
            var blocks = new byte[DungeonGeometry.BlockDataSize];

            if (!ReadPointer(engine + WallFlagsPointer, pointers, out long flagAddress)
                || !ReadPointer(engine + LevelBlocksPointer, pointers, out long blockAddress)
                || !TryRead(flagAddress, flags) || !TryRead(blockAddress, blocks)
                || !TryReadPosition(out long confirmedEngine, out var confirmedPosition)
                || confirmedEngine != engine || confirmedPosition.Level != position.Level)
                return false;

            position = confirmedPosition;
            geometry = new DungeonGeometry(blocks, flags);
            return true;
        }

        private bool TryReadPosition(out long engine, out DungeonPosition position)
        {
            position = null;
            var address = new byte[8];
            var fields = new byte[6];
            if (!ReadPointer(imageBase + EngineAddress, address, out engine)
                || !ReadPointer(engine, address, out long table) || table != imageBase + EobVtable
                || !TryRead(engine + PositionAddress, fields))
                return false;

            return DungeonPosition.TryDecode(fields[0], BitConverter.ToUInt16(fields, 2),
                BitConverter.ToUInt16(fields, 4), out position);
        }

        private bool ReadPointer(long address, byte[] buffer, out long value)
        {
            value = 0;
            if (!TryRead(address, buffer))
                return false;

            value = BitConverter.ToInt64(buffer, 0);
            return value > 0;
        }

        private bool TryRead(long address, byte[] data)
        {
            return ReadProcessMemory(handle, new IntPtr(address), data, (UIntPtr)data.Length, out var count)
                && count.ToUInt64() == (ulong)data.Length;
        }

        public void Dispose() => handle.Dispose();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeProcessHandle OpenProcess(int access, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(SafeProcessHandle process, IntPtr address, [Out] byte[] buffer,
            UIntPtr size, out UIntPtr bytesRead);
    }
}
