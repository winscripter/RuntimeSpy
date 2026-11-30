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

using RuntimeSpy.VirtualMachine.X86;
using System.Buffers.Binary;
using System.Runtime.Intrinsics;

namespace RuntimeSpy.VirtualMachine.Exceptions {
    /// <summary>
    /// The memory layouts of CONTEXT and EXCEPTION_RECORD (winnt.h), for 32-bit (i386)
    /// and 64-bit (AMD64) programs.
    /// </summary>
    /// <remarks>
    /// The x87 state isn't captured yet: FloatSave stays zero, and continuing from a
    /// CONTEXT leaves the x87 registers as they are. On AMD64, the XMM registers and
    /// MXCSR are captured and restored.
    /// </remarks>
    internal static class ExceptionLayouts {
        public const int MaxParameters = 15;

        // CONTEXT (i386).
        private const int Context32Size = 0x2CC;
        private const uint CONTEXT_i386_FULL = 0x10007; // CONTEXT_i386 | CONTROL | INTEGER | SEGMENTS
        private const int Context32Edi = 0x9C;           // Followed by Esi, Ebx, Edx, Ecx, Eax.
        private const int Context32Ebp = 0xB4;
        private const int Context32Eip = 0xB8;
        private const int Context32SegCs = 0xBC;
        private const int Context32EFlags = 0xC0;
        private const int Context32Esp = 0xC4;
        private const int Context32SegSs = 0xC8;
        private const int Context32SegGs = 0x8C;         // Followed by SegFs, SegEs, SegDs.

        // CONTEXT (AMD64). It must be 16-byte aligned.
        private const int Context64Size = 0x4D0;
        private const uint CONTEXT_AMD64_FULL = 0x10000F; // CONTEXT_AMD64 | CONTROL | INTEGER | SEGMENTS | FLOATING_POINT
        private const int Context64ContextFlags = 0x30;
        private const int Context64MxCsr = 0x34;
        private const int Context64SegCs = 0x38;          // Followed by SegDs, SegEs, SegFs, SegGs, SegSs (2 bytes each).
        private const int Context64EFlags = 0x44;
        private const int Context64Rax = 0x78;            // Then the other 15 registers in encoding order.
        private const int Context64Rip = 0xF8;
        private const int Context64FltSaveMxCsr = 0x118;
        private const int Context64Xmm0 = 0x1A0;

        // CONTEXT (i386) ExtendedRegisters: an FXSAVE area, with MXCSR and XMM0-7.
        private const int Context32ExtendedRegisters = 0xCC;
        private const int FxSaveMxCsr = 0x18;
        private const int FxSaveXmm0 = 0xA0;

        // EXCEPTION_RECORD.
        private const int Record32Size = 0x50;
        private const int Record64Size = 0x98;

        // CONTEXT_* section flags, without the architecture bit.
        public const uint ContextControl = 0x01;
        public const uint ContextInteger = 0x02;
        public const uint ContextSegments = 0x04;
        public const uint ContextFloatingPoint = 0x08;
        public const uint ContextDebugRegisters = 0x10;
        public const uint ContextExtendedRegisters = 0x20; // i386 only.
        public const uint ContextXState = 0x40;

        /// <summary>
        /// The byte ranges of an i386 CONTEXT each section flag covers.
        /// </summary>
        private static readonly (uint Section, int Offset, int Length)[] Sections32 = {
            (ContextControl, 0xB4, 0x18),            // Ebp, Eip, SegCs, EFlags, Esp, SegSs
            (ContextInteger, 0x9C, 0x18),            // Edi, Esi, Ebx, Edx, Ecx, Eax
            (ContextSegments, 0x8C, 0x10),           // SegGs, SegFs, SegEs, SegDs
            (ContextFloatingPoint, 0x1C, 0x70),      // FloatSave
            (ContextDebugRegisters, 0x04, 0x18),     // Dr0-Dr3, Dr6, Dr7
            (ContextExtendedRegisters, 0xCC, 0x200), // ExtendedRegisters
        };

        /// <summary>
        /// The byte ranges of an AMD64 CONTEXT each section flag covers.
        /// </summary>
        private static readonly (uint Section, int Offset, int Length)[] Sections64 = {
            (ContextControl, 0x38, 2),               // SegCs
            (ContextControl, 0x42, 2),               // SegSs
            (ContextControl, 0x44, 4),               // EFlags
            (ContextControl, 0x98, 8),               // Rsp
            (ContextControl, 0xF8, 8),               // Rip
            (ContextInteger, 0x78, 0x20),            // Rax, Rcx, Rdx, Rbx
            (ContextInteger, 0xA0, 0x58),            // Rbp, Rsi, Rdi, R8-R15
            (ContextSegments, 0x3A, 8),              // SegDs, SegEs, SegFs, SegGs
            (ContextFloatingPoint, 0x34, 4),         // MxCsr
            (ContextFloatingPoint, 0x100, 0x200),    // FltSave
            (ContextDebugRegisters, 0x48, 0x30),     // Dr0-Dr3, Dr6, Dr7
        };

        /// <summary>
        /// CONTEXT_i386 or CONTEXT_AMD64: the architecture bit every ContextFlags value has.
        /// </summary>
        /// <param name="pointerSize">The program's pointer size: 4 or 8.</param>
        /// <returns>The flag.</returns>
        public static uint GetArchitectureFlag(int pointerSize) => pointerSize == 4 ? 0x00010000u : 0x00100000u;

        /// <summary>
        /// The section flags a CONTEXT of this architecture can have, XState excluded.
        /// </summary>
        /// <param name="pointerSize">The program's pointer size: 4 or 8.</param>
        /// <returns>The flags, without the architecture bit.</returns>
        public static uint GetSupportedSections(int pointerSize) => pointerSize == 4 ? 0x3Fu : 0x1Fu;

        /// <summary>
        /// Where ContextFlags is in a CONTEXT.
        /// </summary>
        /// <param name="pointerSize">The program's pointer size: 4 or 8.</param>
        /// <returns>The offset.</returns>
        public static int GetContextFlagsOffset(int pointerSize) => pointerSize == 4 ? 0 : Context64ContextFlags;

        /// <summary>
        /// Copies sections of one CONTEXT into another, leaving the rest, ContextFlags
        /// included, as it is.
        /// </summary>
        /// <param name="source">The CONTEXT to copy from; exactly <see cref="GetContextSize"/> bytes.</param>
        /// <param name="destination">The CONTEXT to copy into; the same size.</param>
        /// <param name="sections">CONTEXT_CONTROL, CONTEXT_INTEGER and the other section flags.</param>
        /// <param name="pointerSize">The program's pointer size: 4 or 8.</param>
        public static void CopySections(ReadOnlySpan<byte> source, Span<byte> destination, uint sections, int pointerSize) {
            foreach ((uint section, int offset, int length) in pointerSize == 4 ? Sections32 : Sections64) {
                if ((sections & section) != 0)
                    source.Slice(offset, length).CopyTo(destination.Slice(offset, length));
            }
        }

        /// <summary>
        /// Size of CONTEXT.
        /// </summary>
        /// <param name="pointerSize">The program's pointer size: 4 or 8.</param>
        /// <returns>The size in bytes.</returns>
        public static int GetContextSize(int pointerSize) => pointerSize == 4 ? Context32Size : Context64Size;

        /// <summary>
        /// Size of EXCEPTION_RECORD.
        /// </summary>
        /// <param name="pointerSize">The program's pointer size: 4 or 8.</param>
        /// <returns>The size in bytes.</returns>
        public static int GetRecordSize(int pointerSize) => pointerSize == 4 ? Record32Size : Record64Size;

        /// <summary>
        /// Captures the CPU's state as a CONTEXT.
        /// </summary>
        /// <param name="buffer">Receives the CONTEXT; exactly <see cref="GetContextSize"/> bytes.</param>
        /// <param name="cpu">The CPU.</param>
        /// <param name="pointerSize">The program's pointer size: 4 or 8.</param>
        public static void WriteContext(Span<byte> buffer, Cpu cpu, int pointerSize) {
            buffer.Clear();

            if (pointerSize == 4) {
                BinaryPrimitives.WriteUInt32LittleEndian(buffer, CONTEXT_i386_FULL);

                // Edi, Esi, Ebx, Edx, Ecx, Eax: register numbers 7, 6, 3, 2, 1, 0.
                ReadOnlySpan<int> order = stackalloc int[] { 7, 6, 3, 2, 1, 0 };

                for (int i = 0; i < order.Length; i++)
                    BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32Edi + (4 * i)), (uint)cpu.Regs[order[i]]);

                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32Ebp), (uint)cpu.Regs[5]);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32Eip), (uint)cpu.Rip);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32EFlags), (uint)cpu.Flags.Value);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32Esp), (uint)cpu.Regs[4]);

                // The selectors a 32-bit program sees on 64-bit Windows.
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32SegGs), 0x2B);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32SegGs + 4), 0x53);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32SegGs + 8), 0x2B);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32SegGs + 12), 0x2B);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32SegCs), 0x23);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32SegSs), 0x2B);

                // ExtendedRegisters holds the SSE state, in FXSAVE layout.
                Span<byte> extended = buffer.Slice(Context32ExtendedRegisters, 0x200);
                BinaryPrimitives.WriteUInt32LittleEndian(extended.Slice(FxSaveMxCsr), cpu.Mxcsr);

                for (int i = 0; i < 8; i++) {
                    Vector128<ulong> xmm = cpu.Xmm[i];
                    BinaryPrimitives.WriteUInt64LittleEndian(extended.Slice(FxSaveXmm0 + (16 * i)), xmm.GetElement(0));
                    BinaryPrimitives.WriteUInt64LittleEndian(extended.Slice(FxSaveXmm0 + (16 * i) + 8), xmm.GetElement(1));
                }

                return;
            }

            BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context64ContextFlags), CONTEXT_AMD64_FULL);
            BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context64MxCsr), cpu.Mxcsr);
            BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context64FltSaveMxCsr), cpu.Mxcsr);

            // SegCs, SegDs, SegEs, SegFs, SegGs, SegSs as 64-bit Windows uses them.
            ReadOnlySpan<ushort> selectors = stackalloc ushort[] { 0x33, 0x2B, 0x2B, 0x53, 0x2B, 0x2B };

            for (int i = 0; i < selectors.Length; i++)
                BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(Context64SegCs + (2 * i)), selectors[i]);

            BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context64EFlags), (uint)cpu.Flags.Value);

            for (int i = 0; i < 16; i++)
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(Context64Rax + (8 * i)), cpu.Regs[i]);

            BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(Context64Rip), cpu.Rip);

            for (int i = 0; i < 16; i++) {
                Vector128<ulong> xmm = cpu.Xmm[i];
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(Context64Xmm0 + (16 * i)), xmm.GetElement(0));
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(Context64Xmm0 + (16 * i) + 8), xmm.GetElement(1));
            }
        }

        /// <summary>
        /// Loads a CONTEXT into the CPU, as continuing an exception does. Only the
        /// flags a program may change are taken from the CONTEXT's EFlags.
        /// </summary>
        /// <param name="buffer">The CONTEXT; exactly <see cref="GetContextSize"/> bytes.</param>
        /// <param name="cpu">The CPU.</param>
        /// <param name="pointerSize">The program's pointer size: 4 or 8.</param>
        public static void ReadContext(ReadOnlySpan<byte> buffer, Cpu cpu, int pointerSize) {
            ulong flags;

            if (pointerSize == 4) {
                ReadOnlySpan<int> order = stackalloc int[] { 7, 6, 3, 2, 1, 0 };

                for (int i = 0; i < order.Length; i++)
                    cpu.Regs[order[i]] = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(Context32Edi + (4 * i)));

                cpu.Regs[5] = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(Context32Ebp));
                cpu.Regs[4] = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(Context32Esp));
                cpu.Rip = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(Context32Eip));
                flags = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(Context32EFlags));

                ReadOnlySpan<byte> extended = buffer.Slice(Context32ExtendedRegisters, 0x200);
                cpu.Mxcsr = BinaryPrimitives.ReadUInt32LittleEndian(extended.Slice(FxSaveMxCsr)) & 0xFFFF;

                for (int i = 0; i < 8; i++) {
                    ulong low = BinaryPrimitives.ReadUInt64LittleEndian(extended.Slice(FxSaveXmm0 + (16 * i)));
                    ulong high = BinaryPrimitives.ReadUInt64LittleEndian(extended.Slice(FxSaveXmm0 + (16 * i) + 8));
                    cpu.Xmm[i] = Vector128.Create(low, high);
                }
            } else {
                for (int i = 0; i < 16; i++)
                    cpu.Regs[i] = BinaryPrimitives.ReadUInt64LittleEndian(buffer.Slice(Context64Rax + (8 * i)));

                cpu.Rip = BinaryPrimitives.ReadUInt64LittleEndian(buffer.Slice(Context64Rip));
                cpu.Mxcsr = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(Context64MxCsr)) & 0xFFFF;
                flags = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(Context64EFlags));

                for (int i = 0; i < 16; i++) {
                    ulong low = BinaryPrimitives.ReadUInt64LittleEndian(buffer.Slice(Context64Xmm0 + (16 * i)));
                    ulong high = BinaryPrimitives.ReadUInt64LittleEndian(buffer.Slice(Context64Xmm0 + (16 * i) + 8));
                    cpu.Xmm[i] = Vector128.Create(low, high);
                }
            }

            cpu.Flags = new RFlags((flags & RFlags.UserMask) | (cpu.Flags.Value & ~RFlags.UserMask));
        }

        /// <summary>
        /// Sets the instruction and stack pointer of a CONTEXT.
        /// </summary>
        /// <param name="buffer">The CONTEXT; exactly <see cref="GetContextSize"/> bytes.</param>
        /// <param name="pointerSize">The program's pointer size: 4 or 8.</param>
        /// <param name="instructionPointer">The new Eip or Rip.</param>
        /// <param name="stackPointer">The new Esp or Rsp.</param>
        public static void SetInstructionAndStackPointer(Span<byte> buffer, int pointerSize, ulong instructionPointer, ulong stackPointer) {
            if (pointerSize == 4) {
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32Eip), (uint)instructionPointer);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(Context32Esp), (uint)stackPointer);
            } else {
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(Context64Rip), instructionPointer);
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(Context64Rax + (8 * 4)), stackPointer);
            }
        }

        /// <summary>
        /// Reads the registers unwinding works on from an AMD64 CONTEXT.
        /// </summary>
        /// <param name="buffer">The CONTEXT; exactly 0x4D0 bytes.</param>
        /// <returns>The registers, with no restore locations recorded.</returns>
        public static UnwindContext ReadUnwindContext(ReadOnlySpan<byte> buffer) {
            UnwindContext context = new();

            for (int i = 0; i < 16; i++) {
                context.Gpr[i] = BinaryPrimitives.ReadUInt64LittleEndian(buffer.Slice(Context64Rax + (8 * i)));

                ulong low = BinaryPrimitives.ReadUInt64LittleEndian(buffer.Slice(Context64Xmm0 + (16 * i)));
                ulong high = BinaryPrimitives.ReadUInt64LittleEndian(buffer.Slice(Context64Xmm0 + (16 * i) + 8));
                context.Xmm[i] = Vector128.Create(low, high);
            }

            context.Rip = BinaryPrimitives.ReadUInt64LittleEndian(buffer.Slice(Context64Rip));
            return context;
        }

        /// <summary>
        /// Writes unwound registers back into an AMD64 CONTEXT, leaving its other fields as they are.
        /// </summary>
        /// <param name="buffer">The CONTEXT; exactly 0x4D0 bytes.</param>
        /// <param name="context">The registers.</param>
        public static void WriteUnwindContext(Span<byte> buffer, UnwindContext context) {
            for (int i = 0; i < 16; i++) {
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(Context64Rax + (8 * i)), context.Gpr[i]);
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(Context64Xmm0 + (16 * i)), context.Xmm[i].GetElement(0));
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(Context64Xmm0 + (16 * i) + 8), context.Xmm[i].GetElement(1));
            }

            BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(Context64Rip), context.Rip);
        }

        /// <summary>
        /// Writes an EXCEPTION_RECORD.
        /// </summary>
        /// <param name="buffer">Receives the record; exactly <see cref="GetRecordSize"/> bytes.</param>
        /// <param name="exception">The exception to describe.</param>
        /// <param name="pointerSize">The program's pointer size: 4 or 8.</param>
        public static void WriteRecord(Span<byte> buffer, VMExceptionInfo exception, int pointerSize) {
            buffer.Clear();

            int count = Math.Min(exception.Parameters.Count, MaxParameters);

            BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(0), exception.Code);
            BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(4), exception.Flags);

            // ExceptionRecord (a chained record) stays NULL.
            if (pointerSize == 4) {
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(0x0C), (uint)exception.Address);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(0x10), (uint)count);

                for (int i = 0; i < count; i++)
                    BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(0x14 + (4 * i)), (uint)exception.Parameters[i]);
            } else {
                BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(0x10), exception.Address);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(0x18), (uint)count);

                for (int i = 0; i < count; i++)
                    BinaryPrimitives.WriteUInt64LittleEndian(buffer.Slice(0x20 + (8 * i)), exception.Parameters[i]);
            }
        }
    }
}
