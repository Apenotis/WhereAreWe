using System;
using System.Diagnostics;
using System.Collections.Generic;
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

        private static readonly object fingerprintLock = new object();
        private static readonly Dictionary<string, bool> fingerprints = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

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
                {
                    if (!IsSupportedExecutable(module.FileName))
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

        private static bool IsSupportedExecutable(string path)
        {
            var info = new FileInfo(path);
            string key = path + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
            lock (fingerprintLock)
            {
                if (fingerprints.TryGetValue(key, out bool supported))
                    return supported;

                using (var file = info.OpenRead())
                using (var sha = SHA256.Create())
                {
                    string hash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
                    supported = String.Equals(hash, SupportedHash, StringComparison.Ordinal);
                    fingerprints[key] = supported;
                    return supported;
                }
            }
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

        internal EobCharacter[] ReadParty()
        {
            if (!TryReadPosition(out long engine, out _))
                return null;

            var pointer = new byte[8];
            var records = new byte[EobCharacter.Count * EobCharacter.NativeSize];
            // EoBCoreEngine initializes this pointer with six native EoBCharacter records.
            if (!ReadPointer(engine + 0x3230, pointer, out long characters) || !TryRead(characters, records)
                || !TryReadPosition(out long confirmedEngine, out _) || confirmedEngine != engine)
                return null;

            return EobCharacter.ReadNative(records);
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
