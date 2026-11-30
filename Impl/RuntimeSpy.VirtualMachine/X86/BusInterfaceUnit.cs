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

using Iced.Intel;
using RuntimeSpy.VirtualMachine.Memory;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RuntimeSpy.VirtualMachine.X86 {
    /// <summary>
    /// The CPU's only path to memory. Every access is translated through the virtual
    /// address space and checked against the page's protection.
    /// </summary>
    public sealed class BusInterfaceUnit {
        private readonly VirtualMemory memory;
        private readonly PhysicalMemory physical;
        private readonly byte[] ram;

        public ulong Ip;

        /// <summary>
        /// Creates a bus on top of an address space.
        /// </summary>
        /// <param name="memory">The address space the CPU sees.</param>
        internal BusInterfaceUnit(VirtualMemory memory) {
            this.memory = memory;
            physical = memory.Physical;
            ram = memory.Ram;
        }

        /// <summary>
        /// Reads a value.
        /// </summary>
        /// <typeparam name="T">The value's type.</typeparam>
        /// <param name="address">The virtual address.</param>
        /// <returns>The value.</returns>
        /// <exception cref="VMAccessViolationException">Part of the value isn't readable.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T Read<T>(ulong address) where T : unmanaged => ReadCore<T>(address, MemoryAccessKind.Read);

        /// <summary>
        /// Writes a value. If part of it isn't writable, nothing is written.
        /// </summary>
        /// <typeparam name="T">The value's type.</typeparam>
        /// <param name="address">The virtual address.</param>
        /// <param name="value">The value.</param>
        /// <exception cref="VMAccessViolationException">Part of the value isn't writable.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Write<T>(ulong address, T value) where T : unmanaged {
            int size = Unsafe.SizeOf<T>();

            if ((int)(address & VirtualMemory.PageMask) <= VirtualMemory.PageSize - size) {
                int offset = memory.Translate(address, MemoryAccessKind.Write);
                physical.NoteWrite(offset);
                MemoryMarshal.Write(ram.AsSpan(offset, size), in value);
                return;
            }

            WriteAcrossPages(address, value);
        }

        /// <summary>
        /// Reads a value at the instruction pointer and advances it, with execute access.
        /// </summary>
        /// <typeparam name="T">The value's type.</typeparam>
        /// <returns>The value.</returns>
        /// <exception cref="VMAccessViolationException">Part of the value isn't executable.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T Fetch<T>() where T : unmanaged {
            T value = ReadCore<T>(Ip, MemoryAccessKind.Execute);
            Ip += (ulong)Unsafe.SizeOf<T>();
            return value;
        }

        public byte ReadByte() => Fetch<byte>();
        public ushort ReadWord() => Fetch<ushort>();
        public uint ReadDWord() => Fetch<uint>();
        public ulong ReadQWord() => Fetch<ulong>();

        /// <summary>
        /// Creates a reader that feeds the instruction decoder from the instruction
        /// pointer, with execute access.
        /// </summary>
        /// <returns>The reader.</returns>
        public CodeReader GetCodeReader() => new BiuCodeReader(this);

        /// <summary>
        /// Translates an instruction's address, with execute access, for the CPU's cache of decoded instructions.
        /// </summary>
        /// <param name="address">The instruction's address.</param>
        /// <returns>Its offset in RAM, which tells which frame it's in.</returns>
        /// <exception cref="VMAccessViolationException">The address isn't executable.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int TranslateCode(ulong address) => memory.Translate(address, MemoryAccessKind.Execute);

        /// <summary>
        /// The code version of the frame a byte of RAM is in (see <see cref="PhysicalMemory.GetCodeVersion"/>).
        /// </summary>
        /// <param name="ramOffset">The byte's offset in RAM.</param>
        /// <returns>The version.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int GetCodeVersion(int ramOffset) => physical.GetCodeVersion(ramOffset);

        /// <summary>
        /// Marks the frame a byte of RAM is in as holding cached code (see <see cref="PhysicalMemory.MarkCode"/>).
        /// </summary>
        /// <param name="ramOffset">The byte's offset in RAM.</param>
        internal void MarkCode(int ramOffset) => physical.MarkCode(ramOffset);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private T ReadCore<T>(ulong address, MemoryAccessKind access) where T : unmanaged {
            int size = Unsafe.SizeOf<T>();

            if ((int)(address & VirtualMemory.PageMask) <= VirtualMemory.PageSize - size)
                return MemoryMarshal.Read<T>(ram.AsSpan(memory.Translate(address, access), size));

            return ReadAcrossPages<T>(address, access);
        }

        private T ReadAcrossPages<T>(ulong address, MemoryAccessKind access) where T : unmanaged {
            Span<byte> buffer = stackalloc byte[Unsafe.SizeOf<T>()];

            for (int i = 0; i < buffer.Length; i++)
                buffer[i] = ram[memory.Translate(address + (ulong)i, access)];

            return MemoryMarshal.Read<T>(buffer);
        }

        private void WriteAcrossPages<T>(ulong address, T value) where T : unmanaged {
            int size = Unsafe.SizeOf<T>();

            // Check both pages before writing anything, so a faulting write changes nothing.
            memory.Translate(address, MemoryAccessKind.Write);
            memory.Translate(address + (ulong)size - 1, MemoryAccessKind.Write);

            Span<byte> buffer = stackalloc byte[size];
            MemoryMarshal.Write(buffer, in value);

            for (int i = 0; i < size; i++) {
                int offset = memory.Translate(address + (ulong)i, MemoryAccessKind.Write);
                physical.NoteWrite(offset);
                ram[offset] = buffer[i];
            }
        }

        private sealed class BiuCodeReader : CodeReader {
            private readonly BusInterfaceUnit biu;

            public BiuCodeReader(BusInterfaceUnit biu) => this.biu = biu;

            public override int ReadByte() {
                int offset = biu.memory.Translate(biu.Ip, MemoryAccessKind.Execute);
                biu.Ip++;
                return biu.ram[offset];
            }
        }
    }
}
