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

using RuntimeSpy.Contracts.VirtualMachine;
using RuntimeSpy.VirtualMachine.Memory;
using System.Buffers.Binary;

namespace RuntimeSpy.VirtualMachine.Threading {
    /// <summary>
    /// The process's thread-local and fiber-local storage. Indices are the process's;
    /// values are each thread's.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Dynamic TLS values live where Windows keeps them, in each thread's TEB: the first
    /// 64 in TlsSlots, the next 1024 in its TlsExpansionSlots array, allocated on first
    /// use. Code that reads them straight from the TEB works too. TlsFree clears the
    /// index's value in every thread.
    /// </para>
    /// <para>
    /// Static TLS gives each image with a TLS directory an index into the array that
    /// TEB.ThreadLocalStoragePointer points to, and every thread a block of its own,
    /// initialized from the image's template: the threads already running when the image
    /// is loaded, and each thread that starts later. Compiled code finds its
    /// <c>thread_local</c> variables through them.
    /// </para>
    /// <para>
    /// FLS values are kept by the VM, per thread: nothing reads them from guest memory.
    /// Each thread is its own one fiber. FlsFree calls the index's callback for every
    /// thread's value that isn't NULL, on the calling thread; a thread that exits gets its
    /// callbacks called on itself.
    /// </para>
    /// <para>
    /// Index 0 is never handed out by TlsAlloc or FlsAlloc. On Windows, system DLLs take
    /// the low indices before a program runs, and some programs rely on never seeing 0
    /// by using it to mean "not allocated yet".
    /// </para>
    /// <para>
    /// What the VM allocates for a thread (its arrays and static TLS blocks) is recorded
    /// outside guest memory too, so freeing it never trusts a pointer the program could
    /// have overwritten.
    /// </para>
    /// </remarks>
    internal sealed class ThreadLocalStorage : IVMThreadLocalStorage {
        // Win32 error codes (winerror.h).
        public const uint ERROR_SUCCESS = 0;
        public const uint ERROR_NOT_ENOUGH_MEMORY = 8;
        public const uint ERROR_NO_MORE_ITEMS = 259;

        /// <summary>
        /// TLS_OUT_OF_INDEXES and FLS_OUT_OF_INDEXES.
        /// </summary>
        public const uint OutOfIndexes = 0xFFFFFFFF;

        /// <summary>
        /// TLS_MINIMUM_AVAILABLE: the slots inside the TEB.
        /// </summary>
        public const int TlsMinimumAvailable = 64;

        /// <summary>
        /// TLS_EXPANSION_SLOTS: the slots in the array TEB.TlsExpansionSlots points to.
        /// </summary>
        public const int TlsExpansionSlots = 1024;

        /// <summary>
        /// FLS_MAXIMUM_AVAILABLE on current Windows versions.
        /// </summary>
        public const int FlsMaximumAvailable = 4080;

        /// <summary>
        /// Largest static TLS block (initial contents and zero fill) of one image. Blocks
        /// are committed memory, so the VM's RAM limits them anyway; this keeps a malformed
        /// image from asking for an absurd reservation.
        /// </summary>
        public const ulong MaxStaticBlockSize = 64 * 1024 * 1024;

        private readonly VirtualMemory space;
        private readonly GuestCallQueue calls;
        private readonly IVMProcessService process;
        private readonly IReadOnlyDictionary<uint, ulong> threads;
        private readonly int pointerSize;

        // TEB field offsets, which differ between the 32-bit and the 64-bit TEB.
        private readonly ulong tlsSlotsOffset;
        private readonly ulong tlsExpansionSlotsOffset;
        private readonly ulong threadLocalStoragePointerOffset;

        private readonly bool[] tlsAllocated = new bool[TlsMinimumAvailable + TlsExpansionSlots];

        private readonly bool[] flsAllocated = new bool[FlsMaximumAvailable];
        private readonly ulong[] flsCallbacks = new ulong[FlsMaximumAvailable];

        // Each thread's FLS values (one fiber per thread), by thread ID.
        private readonly Dictionary<uint, ulong[]> flsValuesByThread = new();

        /// <summary>
        /// Each static TLS index's image's TLS directory, or null if the index is free.
        /// </summary>
        private readonly TlsDirectory?[] staticDirectories;

        /// <summary>
        /// What was allocated for each thread, by its TEB.
        /// </summary>
        private readonly Dictionary<ulong, ThreadRecord> records = new();

        private readonly List<GuestCall> pendingCallbacks = new();

        /// <summary>
        /// Creates the storage for a process.
        /// </summary>
        /// <param name="space">The program's address space.</param>
        /// <param name="calls">Runs FLS callbacks.</param>
        /// <param name="process">The process, for the running thread and its TEB, where the TLS slots live.</param>
        /// <param name="threads">Every thread's TEB, by thread ID: the threads that haven't exited.</param>
        /// <param name="bitness">The program's bitness: 32 or 64.</param>
        public ThreadLocalStorage(VirtualMemory space, GuestCallQueue calls, IVMProcessService process, IReadOnlyDictionary<uint, ulong> threads, int bitness) {
            this.space = space;
            this.calls = calls;
            this.process = process;
            this.threads = threads;
            pointerSize = bitness / 8;

            if (bitness == 32) {
                threadLocalStoragePointerOffset = 0x2C;
                tlsSlotsOffset = 0xE10;
                tlsExpansionSlotsOffset = 0xF94;
            } else {
                threadLocalStoragePointerOffset = 0x58;
                tlsSlotsOffset = 0x1480;
                tlsExpansionSlotsOffset = 0x1780;
            }

            // The array is one page of pointers.
            staticDirectories = new TlsDirectory?[VirtualMemory.PageSize / pointerSize];
        }

        /// <summary>
        /// The smallest TEB, in bytes, that has every field this class uses.
        /// </summary>
        /// <param name="bitness">The program's bitness: 32 or 64.</param>
        /// <returns>The size.</returns>
        public static ulong GetMinimumTebSize(int bitness) => bitness == 32 ? 0xF98UL : 0x1788UL;

        /// <inheritdoc/>
        public uint TryAllocateTls(out uint index) {
            index = OutOfIndexes;

            for (int i = 1; i < tlsAllocated.Length; i++) {
                if (tlsAllocated[i])
                    continue;

                if (i >= TlsMinimumAvailable && !TryEnsureExpansionSlots(Teb))
                    return ERROR_NOT_ENOUGH_MEMORY;

                ClearTlsSlots((uint)i);
                tlsAllocated[i] = true;
                index = (uint)i;
                return ERROR_SUCCESS;
            }

            return ERROR_NO_MORE_ITEMS;
        }

        /// <inheritdoc/>
        public bool FreeTls(uint index) {
            if (index >= tlsAllocated.Length || !tlsAllocated[index])
                return false;

            tlsAllocated[index] = false;

            // Windows clears the slot in every thread.
            ClearTlsSlots(index);
            return true;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// As on Windows, any index in range works, allocated or not.
        /// </remarks>
        public bool TryGetTlsValue(uint index, out ulong value) {
            value = 0;

            if (index >= tlsAllocated.Length)
                return false;

            ulong slot = GetTlsSlotAddress(Teb, index);

            if (slot != 0)
                value = ReadPointer(slot);

            return true;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// As on Windows, any index in range works, allocated or not. Setting an expansion
        /// slot allocates the expansion array if needed; that failing also returns false.
        /// </remarks>
        public bool TrySetTlsValue(uint index, ulong value) {
            if (index >= tlsAllocated.Length)
                return false;

            if (index >= TlsMinimumAvailable && !TryEnsureExpansionSlots(Teb))
                return false;

            WritePointer(GetTlsSlotAddress(Teb, index), value);
            return true;
        }

        /// <inheritdoc/>
        public uint TryAllocateFls(ulong callback, out uint index) {
            for (int i = 1; i < flsAllocated.Length; i++) {
                if (flsAllocated[i])
                    continue;

                // FlsFree cleared the index's values in every thread already.
                flsAllocated[i] = true;
                flsCallbacks[i] = callback;
                index = (uint)i;
                return ERROR_SUCCESS;
            }

            index = OutOfIndexes;
            return ERROR_NO_MORE_ITEMS;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// The callback runs on the calling thread, once the call returns, for every
        /// thread's value that isn't NULL: the calling thread's first, then the others' in
        /// the order they were created.
        /// </remarks>
        public bool FreeFls(uint index) {
            if (!IsFlsAllocated(index))
                return false;

            ulong callback = flsCallbacks[index];
            uint current = process.CurrentThreadId;

            if (callback != 0) {
                QueueFlsCallback(callback, FlsValues[index]);

                foreach (KeyValuePair<uint, ulong[]> thread in flsValuesByThread) {
                    if (thread.Key != current)
                        QueueFlsCallback(callback, thread.Value[index]);
                }
            }

            foreach (ulong[] values in flsValuesByThread.Values)
                values[index] = 0;

            flsAllocated[index] = false;
            flsCallbacks[index] = 0;
            return true;
        }

        /// <inheritdoc/>
        public bool TryGetFlsValue(uint index, out ulong value) {
            value = IsFlsAllocated(index) ? FlsValues[index] : 0;
            return IsFlsAllocated(index);
        }

        /// <inheritdoc/>
        public bool TrySetFlsValue(uint index, ulong value) {
            if (!IsFlsAllocated(index))
                return false;

            FlsValues[index] = value;
            return true;
        }

        /// <summary>
        /// Runs the FLS callbacks FlsFree queued, if any. Called once the API call has returned.
        /// </summary>
        public void StartPendingCalls() {
            if (pendingCallbacks.Count == 0)
                return;

            GuestCall[] queued = pendingCallbacks.ToArray();
            pendingCallbacks.Clear();
            calls.Start(queued, _ => { });
        }

        /// <summary>
        /// The FLS callbacks to call for a thread that's exiting: one for each of its values
        /// that isn't NULL and whose index has a callback, by index. Its values are cleared,
        /// so they're only called once.
        /// </summary>
        /// <param name="threadId">The thread's ID.</param>
        /// <returns>The calls, to make on the exiting thread.</returns>
        public List<GuestCall> CollectExitCallbacks(uint threadId) {
            List<GuestCall> exitCalls = new();

            if (!flsValuesByThread.TryGetValue(threadId, out ulong[]? values))
                return exitCalls;

            for (int i = 1; i < values.Length; i++) {
                if (flsAllocated[i] && flsCallbacks[i] != 0 && values[i] != 0)
                    exitCalls.Add(new GuestCall(flsCallbacks[i], new[] { values[i] }, mustSucceed: false));

                values[i] = 0;
            }

            return exitCalls;
        }

        /// <summary>
        /// Gives an image its static TLS: an index, written to the image's <c>_tls_index</c>,
        /// and every thread's block, initialized from the image's template.
        /// </summary>
        /// <param name="directory">The image's TLS directory.</param>
        /// <param name="index">The index, or -1.</param>
        /// <returns>ERROR_SUCCESS, or ERROR_NOT_ENOUGH_MEMORY if there's no free index or not enough VM memory.</returns>
        public uint TryAllocateStatic(TlsDirectory directory, out int index) {
            index = -1;

            if (directory.BlockSize > MaxStaticBlockSize)
                return ERROR_NOT_ENOUGH_MEMORY;

            int free = Array.IndexOf(staticDirectories, null);

            if (free < 0)
                return ERROR_NOT_ENOUGH_MEMORY;

            foreach (ulong teb in threads.Values) {
                if (!TryAllocateStaticBlock(teb, free, directory)) {
                    FreeStaticBlocks(free);
                    return ERROR_NOT_ENOUGH_MEMORY;
                }
            }

            staticDirectories[free] = directory;

            if (directory.AddressOfIndex != 0) {
                Span<byte> value = stackalloc byte[4];
                BinaryPrimitives.WriteUInt32LittleEndian(value, (uint)free);
                space.WritePrivileged(directory.AddressOfIndex, value);
            }

            index = free;
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Frees an unloaded image's static TLS index, and every thread's block for it.
        /// </summary>
        /// <param name="index">The index TryAllocateStatic returned.</param>
        public void FreeStatic(int index) {
            if (index < 0 || index >= staticDirectories.Length || staticDirectories[index] is null)
                return;

            FreeStaticBlocks(index);
            staticDirectories[index] = null;
        }

        /// <summary>
        /// Gives a thread that's starting its blocks for every static TLS index, as it
        /// doesn't have them yet.
        /// </summary>
        /// <param name="teb">The thread's TEB.</param>
        /// <returns>ERROR_SUCCESS, or ERROR_NOT_ENOUGH_MEMORY without enough VM memory.</returns>
        public uint InitializeThread(ulong teb) {
            for (int i = 0; i < staticDirectories.Length; i++) {
                if (staticDirectories[i] is TlsDirectory directory && !TryAllocateStaticBlock(teb, i, directory))
                    return ERROR_NOT_ENOUGH_MEMORY;
            }

            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Frees what an exited thread's TLS used: its FLS values, its static TLS blocks,
        /// and its TlsExpansionSlots and static TLS arrays.
        /// </summary>
        /// <param name="threadId">The thread's ID.</param>
        /// <param name="teb">Its TEB, which still exists.</param>
        public void ReleaseThread(uint threadId, ulong teb) {
            flsValuesByThread.Remove(threadId);

            if (!records.Remove(teb, out ThreadRecord? record))
                return;

            foreach (ulong block in record.StaticBlocks.Values)
                space.Unmap(block);

            if (record.ExpansionSlots != 0)
                space.Unmap(record.ExpansionSlots);

            if (record.StaticArray != 0)
                space.Unmap(record.StaticArray);
        }

        private bool IsFlsAllocated(uint index) => index < flsAllocated.Length && flsAllocated[index];

        private void QueueFlsCallback(ulong callback, ulong value) {
            if (value != 0)
                pendingCallbacks.Add(new GuestCall(callback, new[] { value }, mustSucceed: false));
        }

        /// <summary>
        /// Clears a TLS index's value in every thread.
        /// </summary>
        private void ClearTlsSlots(uint index) {
            foreach (ulong teb in threads.Values) {
                ulong slot = index < TlsMinimumAvailable
                    ? teb + tlsSlotsOffset + ((ulong)index * (ulong)pointerSize)
                    : GetExpansionSlotAddress(GetRecord(teb).ExpansionSlots, index);

                if (slot != 0)
                    WritePointer(slot, 0);
            }
        }

        /// <summary>
        /// Where a thread keeps the value of a TLS index, or 0 for an expansion index while
        /// it has no expansion array.
        /// </summary>
        private ulong GetTlsSlotAddress(ulong teb, uint index) {
            if (index < TlsMinimumAvailable)
                return teb + tlsSlotsOffset + ((ulong)index * (ulong)pointerSize);

            return GetExpansionSlotAddress(ReadPointer(teb + tlsExpansionSlotsOffset), index);
        }

        private ulong GetExpansionSlotAddress(ulong expansionSlots, uint index) {
            return expansionSlots == 0 ? 0 : expansionSlots + ((ulong)(index - TlsMinimumAvailable) * (ulong)pointerSize);
        }

        private bool TryEnsureExpansionSlots(ulong teb) {
            if (ReadPointer(teb + tlsExpansionSlotsOffset) != 0)
                return true;

            ThreadRecord record = GetRecord(teb);

            if (record.ExpansionSlots == 0) {
                if (!TryAllocate((ulong)(TlsExpansionSlots * pointerSize), out ulong expansionSlots))
                    return false;

                record.ExpansionSlots = expansionSlots;
            }

            WritePointer(teb + tlsExpansionSlotsOffset, record.ExpansionSlots);
            return true;
        }

        /// <summary>
        /// Allocates a thread's block for a static TLS index, unless it has one, and puts
        /// it in the thread's array.
        /// </summary>
        private bool TryAllocateStaticBlock(ulong teb, int index, TlsDirectory directory) {
            ThreadRecord record = GetRecord(teb);

            if (record.StaticBlocks.ContainsKey(index))
                return true;

            if (record.StaticArray == 0) {
                if (!TryAllocate(VirtualMemory.PageSize, out ulong staticArray))
                    return false;

                record.StaticArray = staticArray;
                WritePointer(teb + threadLocalStoragePointerOffset, record.StaticArray);
            }

            // Page-aligned, so any alignment the image asks for is met.
            ulong size = Math.Max(VirtualMemory.PageSize, (directory.BlockSize + VirtualMemory.PageMask) & ~VirtualMemory.PageMask);

            if (!TryAllocate(size, out ulong block))
                return false;

            // Copy the template a page at a time; the zero fill is already zero.
            Span<byte> chunk = stackalloc byte[VirtualMemory.PageSize];
            ulong templateSize = directory.EndOfRawData - directory.StartOfRawData;

            for (ulong offset = 0; offset < templateSize; offset += (ulong)chunk.Length) {
                Span<byte> part = chunk.Slice(0, (int)Math.Min((ulong)chunk.Length, templateSize - offset));

                if (!space.TryReadPrivileged(directory.StartOfRawData + offset, part)) {
                    space.Unmap(block);
                    return false;
                }

                space.WritePrivileged(block + offset, part);
            }

            record.StaticBlocks.Add(index, block);
            WritePointer(record.StaticArray + ((ulong)index * (ulong)pointerSize), block);
            return true;
        }

        /// <summary>
        /// Frees every thread's block for a static TLS index.
        /// </summary>
        private void FreeStaticBlocks(int index) {
            foreach (ThreadRecord record in records.Values) {
                if (!record.StaticBlocks.Remove(index, out ulong block))
                    continue;

                space.Unmap(block);
                WritePointer(record.StaticArray + ((ulong)index * (ulong)pointerSize), 0);
            }
        }

        private ThreadRecord GetRecord(ulong teb) {
            if (!records.TryGetValue(teb, out ThreadRecord? record)) {
                record = new ThreadRecord();
                records.Add(teb, record);
            }

            return record;
        }

        /// <summary>
        /// The running thread's TEB.
        /// </summary>
        private ulong Teb => process.CurrentThreadEnvironmentBlock;

        /// <summary>
        /// The running thread's FLS values.
        /// </summary>
        private ulong[] FlsValues {
            get {
                uint thread = process.CurrentThreadId;

                if (!flsValuesByThread.TryGetValue(thread, out ulong[]? values)) {
                    values = new ulong[FlsMaximumAvailable];
                    flsValuesByThread.Add(thread, values);
                }

                return values;
            }
        }

        /// <summary>
        /// Reserves and commits zeroed, read-write memory for the VM's own structures.
        /// </summary>
        private bool TryAllocate(ulong size, out ulong address) {
            if (space.Reserve(0, size, PageProtection.ReadWrite, RegionType.Private, out address) != MemoryResult.Success)
                return false;

            if (space.Commit(address, size, PageProtection.ReadWrite, out _) != MemoryResult.Success) {
                space.Unmap(address);
                address = 0;
                return false;
            }

            return true;
        }

        private ulong ReadPointer(ulong address) {
            Span<byte> bytes = stackalloc byte[8];
            bytes = bytes.Slice(0, pointerSize);

            if (!space.TryReadPrivileged(address, bytes))
                return 0;

            return pointerSize == 4 ? BinaryPrimitives.ReadUInt32LittleEndian(bytes) : BinaryPrimitives.ReadUInt64LittleEndian(bytes);
        }

        private void WritePointer(ulong address, ulong value) {
            Span<byte> bytes = stackalloc byte[8];

            if (pointerSize == 4)
                BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)value);
            else
                BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);

            space.WritePrivileged(address, bytes.Slice(0, pointerSize));
        }

        /// <summary>
        /// What the VM allocated for one thread's TLS.
        /// </summary>
        private sealed class ThreadRecord {
            /// <summary>
            /// Its TlsExpansionSlots array, or 0.
            /// </summary>
            public ulong ExpansionSlots { get; set; }

            /// <summary>
            /// The array its TEB.ThreadLocalStoragePointer points to, or 0.
            /// </summary>
            public ulong StaticArray { get; set; }

            /// <summary>
            /// Its static TLS block for each index that has one.
            /// </summary>
            public Dictionary<int, ulong> StaticBlocks { get; } = new();
        }
    }
}
