// Copyright (C) 2023-2026, RuntimeSpy
//
//  This file is part of RuntimeSpy.
//
//  RuntimeSpy is free software: you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation, either version 3 of the License, or
//  (at your option) any later version.
//
//  RuntimeSpy is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY, without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
//  GNU General Public License for more details.
//
//  You should have received a copy of the GNU General Public License
//  along with RuntimeSpy. If not, see <https://www.gnu.org/licenses/>.
//

using RuntimeSpy.VirtualMachine.Memory;
using System.Buffers.Binary;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The VM's processor topology: one package with one core and no SMT, in NUMA node 0
    // and processor group 0, so every affinity mask is 1. Its caches are those of the
    // Ivy Bridge processor CPUID claims to be.
    public partial class WindowsMethods {
        // LOGICAL_PROCESSOR_RELATIONSHIP.
        private const uint RelationProcessorCore = 0;
        private const uint RelationNumaNode = 1;
        private const uint RelationCache = 2;
        private const uint RelationProcessorPackage = 3;
        private const uint RelationGroup = 4;
        private const uint RelationAll = 0xFFFF;

        // PROCESSOR_CACHE_TYPE.
        private const uint CacheUnified = 0;
        private const uint CacheInstruction = 1;
        private const uint CacheData = 2;

        /// <summary>
        /// The only processor's affinity mask, in its group and in the process.
        /// </summary>
        private const ulong OnlyProcessorMask = 1;

        private static readonly (byte Level, byte Associativity, ushort LineSize, uint Size, uint Type)[] Caches = {
            (1, 8, 64, 32 * 1024, CacheData),
            (1, 8, 64, 32 * 1024, CacheInstruction),
            (2, 8, 64, 256 * 1024, CacheUnified),
            (3, 16, 64, 8 * 1024 * 1024, CacheUnified),
        };

        /// <summary>
        /// Describes the processors: cores, caches, packages and NUMA nodes, as an array of
        /// SYSTEM_LOGICAL_PROCESSOR_INFORMATION.
        /// </summary>
        /// <param name="Buffer">Receives the array, or NULL to ask for its size.</param>
        /// <param name="ReturnedLength">In: the buffer's size in bytes. Out: the bytes written, or needed.</param>
        /// <returns>Whether it fit; otherwise ERROR_INSUFFICIENT_BUFFER, with the size needed in <paramref name="ReturnedLength"/>.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="ReturnedLength"/> isn't accessible; on Windows the program would crash too.</exception>
        public bool GetLogicalProcessorInformation(ulong Buffer, ulong ReturnedLength) {
            // ULONG_PTR ProcessorMask; LOGICAL_PROCESSOR_RELATIONSHIP Relationship; then a
            // 16-byte union, aligned to 8.
            int entrySize = pointerSize == 4 ? 24 : 32;
            int unionOffset = pointerSize == 4 ? 8 : 16;

            List<(uint Relationship, int Cache)> entries = new() { (RelationProcessorCore, -1) };

            for (int i = 0; i < Caches.Length; i++) {
                entries.Add((RelationCache, i));

                // Windows lists the package between the core's own caches and the shared ones.
                if (i == 2)
                    entries.Add((RelationProcessorPackage, -1));
            }

            entries.Add((RelationNumaNode, -1));

            uint needed = (uint)(entries.Count * entrySize);

            if (ReadGuestUInt32(ReturnedLength) < needed || Buffer == 0) {
                WriteGuestUInt32(ReturnedLength, needed);
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return false;
            }

            byte[] bytes = new byte[needed];

            for (int i = 0; i < entries.Count; i++) {
                Span<byte> entry = bytes.AsSpan(i * entrySize, entrySize);
                WritePointerSized(entry, OnlyProcessorMask);
                BinaryPrimitives.WriteUInt32LittleEndian(entry.Slice(pointerSize), entries[i].Relationship);

                // Cores and packages: Flags 0 (no SMT). NUMA nodes: NodeNumber 0.
                if (entries[i].Cache >= 0)
                    WriteCacheDescriptor(entry.Slice(unionOffset), Caches[entries[i].Cache]);
            }

            if (!memory.TryWrite(Buffer, bytes)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            WriteGuestUInt32(ReturnedLength, needed);
            return true;
        }

        /// <summary>
        /// Describes the processors' relationships, as SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX
        /// records of varying sizes.
        /// </summary>
        /// <param name="RelationshipType">RelationProcessorCore, RelationNumaNode, RelationCache, RelationProcessorPackage, RelationGroup, or RelationAll.</param>
        /// <param name="Buffer">Receives the records, or NULL to ask for their size.</param>
        /// <param name="ReturnedLength">In: the buffer's size in bytes. Out: the bytes written, or needed.</param>
        /// <returns>
        /// Whether it fit; otherwise ERROR_INSUFFICIENT_BUFFER, with the size needed in
        /// <paramref name="ReturnedLength"/>. ERROR_INVALID_PARAMETER for another relationship.
        /// </returns>
        /// <exception cref="VMAccessViolationException"><paramref name="ReturnedLength"/> isn't accessible; on Windows the program would crash too.</exception>
        public bool GetLogicalProcessorInformationEx(uint RelationshipType, ulong Buffer, ulong ReturnedLength) {
            if (RelationshipType > RelationGroup && RelationshipType != RelationAll) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            bool Wants(uint relationship) => RelationshipType == RelationAll || RelationshipType == relationship;

            List<byte[]> records = new();

            if (Wants(RelationProcessorCore))
                records.Add(BuildProcessorRecord(RelationProcessorCore));

            if (Wants(RelationNumaNode))
                records.Add(BuildNumaNodeRecord());

            if (Wants(RelationCache)) {
                foreach ((byte Level, byte Associativity, ushort LineSize, uint Size, uint Type) cache in Caches)
                    records.Add(BuildCacheRecord(cache));
            }

            if (Wants(RelationProcessorPackage))
                records.Add(BuildProcessorRecord(RelationProcessorPackage));

            if (Wants(RelationGroup))
                records.Add(BuildGroupRecord());

            uint needed = 0;

            foreach (byte[] record in records)
                needed += (uint)record.Length;

            if (ReadGuestUInt32(ReturnedLength) < needed || Buffer == 0) {
                WriteGuestUInt32(ReturnedLength, needed);
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return false;
            }

            ulong address = Buffer;

            foreach (byte[] record in records) {
                if (!memory.TryWrite(address, record)) {
                    SetLastError(ERROR_NOACCESS);
                    return false;
                }

                address += (ulong)record.Length;
            }

            WriteGuestUInt32(ReturnedLength, needed);
            return true;
        }

        /// <summary>
        /// Gets the processors the process may run on, and those the system has.
        /// </summary>
        /// <param name="hProcess">The process: its pseudo-handle or a real handle.</param>
        /// <param name="lpProcessAffinityMask">Receives the process's mask: 1.</param>
        /// <param name="lpSystemAffinityMask">Receives the system's mask: 1.</param>
        /// <returns>Whether it's a process handle; otherwise ERROR_INVALID_HANDLE.</returns>
        /// <exception cref="VMAccessViolationException">A mask isn't writable; on Windows the program would crash too.</exception>
        public bool GetProcessAffinityMask(ulong hProcess, ulong lpProcessAffinityMask, ulong lpSystemAffinityMask) {
            if (!IsCurrentProcess(hProcess)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            WriteGuestPointer(lpProcessAffinityMask, OnlyProcessorMask);
            WriteGuestPointer(lpSystemAffinityMask, OnlyProcessorMask);
            return true;
        }

        /// <summary>
        /// Sets the processors a thread may run on: only the one processor there is.
        /// </summary>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <param name="dwThreadAffinityMask">The mask, which must be 1.</param>
        /// <returns>The previous mask (1), or 0: ERROR_INVALID_HANDLE, or ERROR_INVALID_PARAMETER for processors the process can't use.</returns>
        public ulong SetThreadAffinityMask(ulong hThread, ulong dwThreadAffinityMask) {
            if (!IsThread(hThread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return 0;
            }

            if (dwThreadAffinityMask != OnlyProcessorMask) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            return OnlyProcessorMask;
        }

        /// <summary>
        /// Gets the processor groups the process has threads in.
        /// </summary>
        /// <param name="hProcess">The process: its pseudo-handle or a real handle.</param>
        /// <param name="GroupCount">In: the array's length. Out: the number of groups, 1.</param>
        /// <param name="GroupArray">Receives the group numbers: 0.</param>
        /// <returns>Whether it fit; otherwise ERROR_INSUFFICIENT_BUFFER. ERROR_INVALID_HANDLE for a bad handle.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public bool GetProcessGroupAffinity(ulong hProcess, ulong GroupCount, ulong GroupArray) {
            if (!IsCurrentProcess(hProcess)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            Span<byte> count = stackalloc byte[2];

            if (!memory.TryRead(GroupCount, count))
                throw new VMAccessViolationException(GroupCount, MemoryAccessKind.Read);

            bool fits = BinaryPrimitives.ReadUInt16LittleEndian(count) >= 1;
            BinaryPrimitives.WriteUInt16LittleEndian(count, 1);

            if (!memory.TryWrite(GroupCount, count))
                throw new VMAccessViolationException(GroupCount, MemoryAccessKind.Write);

            if (!fits) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return false;
            }

            Span<byte> group = stackalloc byte[2];

            if (!memory.TryWrite(GroupArray, group))
                throw new VMAccessViolationException(GroupArray, MemoryAccessKind.Write);

            return true;
        }

        /// <summary>
        /// Gets a thread's processor group and the processors it may run on in it.
        /// </summary>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <param name="GroupAffinity">Receives the GROUP_AFFINITY: group 0, mask 1.</param>
        /// <returns>Whether it's a thread handle; otherwise ERROR_INVALID_HANDLE.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="GroupAffinity"/> isn't writable; on Windows the program would crash too.</exception>
        public bool GetThreadGroupAffinity(ulong hThread, ulong GroupAffinity) {
            if (!IsThread(hThread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            WriteGroupAffinity(GroupAffinity);
            return true;
        }

        /// <summary>
        /// Sets a thread's processor group and the processors it may run on in it: only
        /// group 0, mask 1.
        /// </summary>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <param name="GroupAffinity">The GROUP_AFFINITY.</param>
        /// <param name="PreviousGroupAffinity">Receives the previous one, or NULL.</param>
        /// <returns>Whether it succeeded: ERROR_INVALID_HANDLE, or ERROR_INVALID_PARAMETER for another group or mask.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public bool SetThreadGroupAffinity(ulong hThread, ulong GroupAffinity, ulong PreviousGroupAffinity) {
            if (!IsThread(hThread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            Span<byte> affinity = stackalloc byte[16];
            affinity = affinity.Slice(0, pointerSize + 8);

            if (!memory.TryRead(GroupAffinity, affinity))
                throw new VMAccessViolationException(GroupAffinity, MemoryAccessKind.Read);

            ulong mask = pointerSize == 4 ? BinaryPrimitives.ReadUInt32LittleEndian(affinity) : BinaryPrimitives.ReadUInt64LittleEndian(affinity);
            ushort group = BinaryPrimitives.ReadUInt16LittleEndian(affinity.Slice(pointerSize));

            if (mask != OnlyProcessorMask || group != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            if (PreviousGroupAffinity != 0)
                WriteGroupAffinity(PreviousGroupAffinity);

            return true;
        }

        /// <summary>
        /// Writes a GROUP_AFFINITY of group 0, mask 1.
        /// </summary>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        private void WriteGroupAffinity(ulong address) {
            byte[] affinity = new byte[GroupAffinitySize];
            WritePointerSized(affinity, OnlyProcessorMask);

            if (!memory.TryWrite(address, affinity))
                throw new VMAccessViolationException(address, MemoryAccessKind.Write);
        }

        /// <summary>
        /// sizeof(GROUP_AFFINITY): KAFFINITY Mask, WORD Group, WORD Reserved[3].
        /// </summary>
        private int GroupAffinitySize => pointerSize + 8;

        // SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX: LOGICAL_PROCESSOR_RELATIONSHIP
        // Relationship, DWORD Size, then the union at offset 8. Each relationship ends in
        // GROUP_AFFINITY or PROCESSOR_GROUP_INFO, aligned to a pointer.

        private byte[] BuildProcessorRecord(uint relationship) {
            // PROCESSOR_RELATIONSHIP: BYTE Flags, BYTE EfficiencyClass, BYTE Reserved[20],
            // WORD GroupCount, GROUP_AFFINITY GroupMask[GroupCount].
            byte[] record = NewRecord(relationship, 24 + GroupAffinitySize);
            BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(8 + 22), 1);
            WritePointerSized(record.AsSpan(8 + 24), OnlyProcessorMask);
            return record;
        }

        private byte[] BuildNumaNodeRecord() {
            // NUMA_NODE_RELATIONSHIP: DWORD NodeNumber, BYTE Reserved[18], WORD GroupCount,
            // GROUP_AFFINITY GroupMasks[GroupCount].
            byte[] record = NewRecord(RelationNumaNode, 24 + GroupAffinitySize);
            BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(8 + 22), 1);
            WritePointerSized(record.AsSpan(8 + 24), OnlyProcessorMask);
            return record;
        }

        private byte[] BuildCacheRecord((byte Level, byte Associativity, ushort LineSize, uint Size, uint Type) cache) {
            // CACHE_RELATIONSHIP: BYTE Level, BYTE Associativity, WORD LineSize, DWORD
            // CacheSize, PROCESSOR_CACHE_TYPE Type, BYTE Reserved[18], WORD GroupCount,
            // GROUP_AFFINITY GroupMasks[GroupCount].
            byte[] record = NewRecord(RelationCache, 32 + GroupAffinitySize);
            WriteCacheDescriptor(record.AsSpan(8), cache);
            BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(8 + 30), 1);
            WritePointerSized(record.AsSpan(8 + 32), OnlyProcessorMask);
            return record;
        }

        private byte[] BuildGroupRecord() {
            // GROUP_RELATIONSHIP: WORD MaximumGroupCount, WORD ActiveGroupCount, BYTE
            // Reserved[20], PROCESSOR_GROUP_INFO GroupInfo[ActiveGroupCount]; that is BYTE
            // MaximumProcessorCount, BYTE ActiveProcessorCount, BYTE Reserved[38],
            // KAFFINITY ActiveProcessorMask.
            byte[] record = NewRecord(RelationGroup, 24 + 40 + pointerSize);
            Span<byte> group = record.AsSpan(8);
            BinaryPrimitives.WriteUInt16LittleEndian(group, 1);
            BinaryPrimitives.WriteUInt16LittleEndian(group.Slice(2), 1);
            group[24] = 1;
            group[25] = 1;
            WritePointerSized(group.Slice(24 + 40), OnlyProcessorMask);
            return record;
        }

        private static byte[] NewRecord(uint relationship, int unionSize) {
            byte[] record = new byte[8 + unionSize];
            BinaryPrimitives.WriteUInt32LittleEndian(record, relationship);
            BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(4), (uint)record.Length);
            return record;
        }

        /// <summary>
        /// Writes CACHE_DESCRIPTOR's fields, which CACHE_RELATIONSHIP starts with too:
        /// BYTE Level, BYTE Associativity, WORD LineSize, DWORD Size, PROCESSOR_CACHE_TYPE Type.
        /// </summary>
        private static void WriteCacheDescriptor(Span<byte> destination, (byte Level, byte Associativity, ushort LineSize, uint Size, uint Type) cache) {
            destination[0] = cache.Level;
            destination[1] = cache.Associativity;
            BinaryPrimitives.WriteUInt16LittleEndian(destination.Slice(2), cache.LineSize);
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(4), cache.Size);
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(8), cache.Type);
        }

        private void WritePointerSized(Span<byte> destination, ulong value) {
            if (pointerSize == 4)
                BinaryPrimitives.WriteUInt32LittleEndian(destination, (uint)value);
            else
                BinaryPrimitives.WriteUInt64LittleEndian(destination, value);
        }
    }
}
