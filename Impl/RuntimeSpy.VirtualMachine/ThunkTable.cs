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
using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// A function that guest code reaches through a thunk: an emulated API, or one of
    /// the VM's own entry points.
    /// </summary>
    internal sealed class ImportedSymbol {
        public ImportedSymbol(string dll, string name) {
            Dll = dll;
            Name = name;
        }

        public string Dll { get; }
        public string Name { get; }
    }

    /// <summary>
    /// The thunks of the process: addresses that contain no guest code. When the CPU is
    /// about to execute one, the managed function it stands for runs instead.
    /// </summary>
    /// <remarks>
    /// Thunks are created on demand and shared: the same function always gets the same
    /// address, whether it's reached through an import table or GetProcAddress. They
    /// live in execute-only regions that count as images, so programs can't free them.
    /// </remarks>
    internal sealed class ThunkTable {
        /// <summary>
        /// Pseudo-DLL name of the VM's own thunks.
        /// </summary>
        public const string RuntimeDll = "<runtimespy>";

        public const string ProcessExitSymbol = "ProcessExit";

        /// <summary>
        /// Where a process's main thread starts: its DLLs' DLL_PROCESS_ATTACH, then the entry point.
        /// </summary>
        public const string ProcessStartSymbol = "ProcessStart";
        public const string ExceptionReturnSymbol = "ExceptionHandlerReturn";
        public const string GuestCallReturnSymbol = "GuestCallReturn";

        /// <summary>
        /// Where a thread procedure returns to: the thread exits with its return value.
        /// </summary>
        public const string ThreadExitSymbol = "ThreadExit";

        /// <summary>
        /// Where a new thread starts: it notifies the DLLs, then calls its procedure.
        /// </summary>
        public const string ThreadStartSymbol = "ThreadStart";

        /// <summary>
        /// Where the thread pool's worker thread runs its loop.
        /// </summary>
        public const string ThreadPoolWorkerSymbol = "ThreadPoolWorker";

        private const int ThunkSize = 16;
        private const ulong RegionSize = VirtualMemory.AllocationGranularity;

        private readonly VirtualMemory memory;
        private readonly Dictionary<ulong, ImportedSymbol> byAddress = new();
        private readonly Dictionary<(string Dll, string Name), ulong> bySymbol = new();
        private ulong next;
        private ulong end;

        /// <summary>
        /// Creates the table, with no thunks yet.
        /// </summary>
        /// <param name="memory">The address space the thunks live in.</param>
        public ThunkTable(VirtualMemory memory) {
            this.memory = memory;
        }

        /// <summary>
        /// Gets the thunk for a function, creating it if needed.
        /// </summary>
        /// <param name="dll">The DLL's name; matched case-insensitively.</param>
        /// <param name="name">The function's name.</param>
        /// <returns>The thunk's address.</returns>
        /// <exception cref="OutOfMemoryException">There is no memory for another thunk region.</exception>
        public ulong GetOrCreate(string dll, string name) {
            (string, string) key = (dll.ToLowerInvariant(), name);

            if (bySymbol.TryGetValue(key, out ulong existing))
                return existing;

            if (next == end)
                AddRegion();

            ulong thunk = next;
            next += ThunkSize;

            // Rewrite its INT3s: if a stray jump ran them before the thunk existed, the CPU
            // may have cached them as decoded instructions, and a write makes it decode again
            // (when it reaches the thunk now, it finds it isn't code, and intercepts it).
            Span<byte> fill = stackalloc byte[ThunkSize];
            fill.Fill(0xCC);
            memory.WritePrivileged(thunk, fill);

            bySymbol.Add(key, thunk);
            byAddress.Add(thunk, new ImportedSymbol(dll, name));
            return thunk;
        }

        /// <summary>
        /// Finds the function a thunk stands for.
        /// </summary>
        /// <param name="address">An address the CPU is about to execute.</param>
        /// <param name="symbol">The function, or null.</param>
        /// <returns>Whether the address is a thunk.</returns>
        public bool TryGet(ulong address, [NotNullWhen(true)] out ImportedSymbol? symbol) {
            return byAddress.TryGetValue(address, out symbol);
        }

        private void AddRegion() {
            if (memory.Reserve(0, RegionSize, PageProtection.Execute, RegionType.Image, out ulong region) != MemoryResult.Success)
                throw new OutOfMemoryException("Not enough address space for import thunks.");

            if (memory.Commit(region, RegionSize, PageProtection.ReadWrite, out _) != MemoryResult.Success) {
                memory.Unmap(region);
                throw new OutOfMemoryException("Not enough VM memory for import thunks.");
            }

            // Thunks are never decoded (the CPU intercepts them first), but fill them
            // with INT3 so that a stray jump into the middle of one, or to one not yet
            // created, traps.
            byte[] fill = new byte[RegionSize];
            Array.Fill(fill, (byte)0xCC);
            memory.WritePrivileged(region, fill);
            memory.Protect(region, RegionSize, PageProtection.Execute, out _);

            next = region;
            end = region + RegionSize;
        }
    }
}
