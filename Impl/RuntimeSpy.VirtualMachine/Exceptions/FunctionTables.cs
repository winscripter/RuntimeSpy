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

namespace RuntimeSpy.VirtualMachine.Exceptions {
    /// <summary>
    /// What a lookup in the dynamic function tables found.
    /// </summary>
    internal enum FunctionTableMatch {
        /// <summary>
        /// No table covers the address.
        /// </summary>
        None,

        /// <summary>
        /// A table of RUNTIME_FUNCTIONs covers the address; the entry is known (or 0: none covers it).
        /// </summary>
        Entry,

        /// <summary>
        /// A callback covers the address: the program's callback must be called to get the entry.
        /// </summary>
        Callback,
    }

    /// <summary>
    /// 64-bit function tables the program registers for code outside any image, such as
    /// code a JIT compiler generates: RtlAddFunctionTable and RtlInstallFunctionTableCallback.
    /// Images' own exception directories are searched first, as on Windows.
    /// </summary>
    internal sealed class FunctionTables {
        /// <summary>
        /// Most tables at once, so a program can't use up the host's memory registering them.
        /// </summary>
        public const int MaxTables = 65536;

        private const int RuntimeFunctionSize = 12;

        private sealed class Table {
            /// <summary>
            /// The table's address, or for a callback, its identifier.
            /// </summary>
            public ulong Identifier { get; init; }

            /// <summary>
            /// The base the RVAs are relative to.
            /// </summary>
            public ulong Base { get; init; }

            /// <summary>
            /// The address range covered: [Start, End).
            /// </summary>
            public ulong Start { get; init; }
            public ulong End { get; init; }

            public uint EntryCount { get; init; }
            public bool Sorted { get; init; }

            /// <summary>
            /// For a callback table: PGET_RUNTIME_FUNCTION_CALLBACK and its context.
            /// </summary>
            public ulong Callback { get; init; }
            public ulong Context { get; init; }
        }

        // The newest table first, which is the one searched first.
        private readonly List<Table> tables = new();

        /// <summary>
        /// Registers a table of RUNTIME_FUNCTIONs, for RtlAddFunctionTable. It covers the
        /// range from its lowest BeginAddress to its highest EndAddress.
        /// </summary>
        /// <param name="memory">The program's memory.</param>
        /// <param name="functionTable">The table.</param>
        /// <param name="entryCount">How many entries it has.</param>
        /// <param name="baseAddress">The base its RVAs are relative to.</param>
        /// <returns>False if there are too many tables, or the table is empty.</returns>
        /// <exception cref="VMAccessViolationException">The table isn't readable; on Windows the program would crash too.</exception>
        public bool TryAdd(GuestMemory memory, ulong functionTable, uint entryCount, ulong baseAddress) {
            if (tables.Count >= MaxTables || entryCount == 0)
                return false;

            uint lowest = uint.MaxValue;
            uint highest = 0;
            uint previousBegin = 0;
            bool sorted = true;

            for (uint i = 0; i < entryCount; i++) {
                ReadEntry(memory, functionTable, i, out uint begin, out uint end);

                lowest = Math.Min(lowest, begin);
                highest = Math.Max(highest, end);
                sorted &= begin >= previousBegin;
                previousBegin = begin;
            }

            tables.Insert(0, new Table {
                Identifier = functionTable,
                Base = baseAddress,
                Start = baseAddress + lowest,
                End = baseAddress + highest,
                EntryCount = entryCount,
                Sorted = sorted,
            });

            return true;
        }

        /// <summary>
        /// Registers a callback that provides the RUNTIME_FUNCTIONs of a range, for
        /// RtlInstallFunctionTableCallback.
        /// </summary>
        /// <param name="identifier">The table's identifier; its two low bits must be set.</param>
        /// <param name="baseAddress">The range's start, and the base the RVAs are relative to.</param>
        /// <param name="length">The range's size in bytes.</param>
        /// <param name="callback">RUNTIME_FUNCTION *Callback(DWORD64 ControlPc, PVOID Context).</param>
        /// <param name="context">Passed to the callback.</param>
        /// <returns>False for a bad identifier, an empty range, or too many tables.</returns>
        public bool TryAddCallback(ulong identifier, ulong baseAddress, uint length, ulong callback, ulong context) {
            if ((identifier & 3) != 3 || length == 0 || callback == 0 || tables.Count >= MaxTables)
                return false;

            tables.Insert(0, new Table {
                Identifier = identifier,
                Base = baseAddress,
                Start = baseAddress,
                End = baseAddress + length,
                Callback = callback,
                Context = context,
            });

            return true;
        }

        /// <summary>
        /// Removes a table, for RtlDeleteFunctionTable.
        /// </summary>
        /// <param name="identifier">The table's address, or a callback table's identifier.</param>
        /// <returns>False if no table has it.</returns>
        public bool Remove(ulong identifier) {
            int index = tables.FindIndex(t => t.Identifier == identifier);

            if (index < 0)
                return false;

            tables.RemoveAt(index);
            return true;
        }

        /// <summary>
        /// Finds the table that covers an address, and in a table of entries, the entry.
        /// </summary>
        /// <param name="memory">The program's memory.</param>
        /// <param name="controlPc">The address.</param>
        /// <param name="imageBase">The base the table's RVAs are relative to.</param>
        /// <param name="functionEntry">For <see cref="FunctionTableMatch.Entry"/>: the RUNTIME_FUNCTION, or 0.</param>
        /// <param name="callback">For <see cref="FunctionTableMatch.Callback"/>: the callback to call.</param>
        /// <param name="context">For <see cref="FunctionTableMatch.Callback"/>: its context.</param>
        /// <returns>What was found.</returns>
        public FunctionTableMatch Find(GuestMemory memory, ulong controlPc, out ulong imageBase, out ulong functionEntry, out ulong callback, out ulong context) {
            imageBase = 0;
            functionEntry = 0;
            callback = 0;
            context = 0;

            foreach (Table table in tables) {
                if (controlPc < table.Start || controlPc >= table.End)
                    continue;

                imageBase = table.Base;

                if (table.Callback != 0) {
                    callback = table.Callback;
                    context = table.Context;
                    return FunctionTableMatch.Callback;
                }

                functionEntry = FindEntry(memory, table, (uint)(controlPc - table.Base));
                return FunctionTableMatch.Entry;
            }

            return FunctionTableMatch.None;
        }

        /// <summary>
        /// Finds the entry covering an RVA: by binary search in a sorted table, otherwise
        /// one entry at a time. An entry that can no longer be read ends the search.
        /// </summary>
        private static ulong FindEntry(GuestMemory memory, Table table, uint rva) {
            if (table.Sorted) {
                long low = 0;
                long high = (long)table.EntryCount - 1;

                while (low <= high) {
                    long middle = (low + high) / 2;

                    if (!TryReadEntry(memory, table.Identifier, (uint)middle, out uint begin, out uint end))
                        return 0;

                    if (rva < begin)
                        high = middle - 1;
                    else if (rva >= end)
                        low = middle + 1;
                    else
                        return table.Identifier + ((ulong)middle * RuntimeFunctionSize);
                }

                return 0;
            }

            for (uint i = 0; i < table.EntryCount; i++) {
                if (!TryReadEntry(memory, table.Identifier, i, out uint begin, out uint end))
                    return 0;

                if (rva >= begin && rva < end)
                    return table.Identifier + ((ulong)i * RuntimeFunctionSize);
            }

            return 0;
        }

        private static void ReadEntry(GuestMemory memory, ulong table, uint index, out uint begin, out uint end) {
            if (!TryReadEntry(memory, table, index, out begin, out end))
                throw new VMAccessViolationException(table + ((ulong)index * RuntimeFunctionSize), MemoryAccessKind.Read);
        }

        private static bool TryReadEntry(GuestMemory memory, ulong table, uint index, out uint begin, out uint end) {
            Span<byte> entry = stackalloc byte[8];
            begin = 0;
            end = 0;

            if (!memory.TryRead(table + ((ulong)index * RuntimeFunctionSize), entry))
                return false;

            begin = BinaryPrimitives.ReadUInt32LittleEndian(entry);
            end = BinaryPrimitives.ReadUInt32LittleEndian(entry.Slice(4));
            return true;
        }
    }
}
