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
using RuntimeSpy.VirtualMachine.X86;
using System.Buffers.Binary;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The VM has one processor: number 0 of group 0, in NUMA node 0, as GetSystemInfo
    // reports. Its features are the ones the emulator implements, the same CPUID shows.
    public partial class WindowsMethods {
        // PF_* (winnt.h).
        private const uint PF_COMPARE_EXCHANGE_DOUBLE = 2;
        private const uint PF_MMX_INSTRUCTIONS_AVAILABLE = 3;
        private const uint PF_XMMI_INSTRUCTIONS_AVAILABLE = 6;
        private const uint PF_RDTSC_INSTRUCTION_AVAILABLE = 8;
        private const uint PF_PAE_ENABLED = 9;
        private const uint PF_XMMI64_INSTRUCTIONS_AVAILABLE = 10;
        private const uint PF_NX_ENABLED = 12;
        private const uint PF_SSE3_INSTRUCTIONS_AVAILABLE = 13;
        private const uint PF_COMPARE_EXCHANGE128 = 14;
        private const uint PF_XSAVE_ENABLED = 17;
        private const uint PF_RDRAND_INSTRUCTION_AVAILABLE = 28;
        private const uint PF_SSSE3_INSTRUCTIONS_AVAILABLE = 36;
        private const uint PF_SSE4_1_INSTRUCTIONS_AVAILABLE = 37;
        private const uint PF_SSE4_2_INSTRUCTIONS_AVAILABLE = 38;
        private const uint PF_AVX_INSTRUCTIONS_AVAILABLE = 39;
        private const uint PF_AVX2_INSTRUCTIONS_AVAILABLE = 40;
        private const uint PF_AVX512F_INSTRUCTIONS_AVAILABLE = 41;

        /// <summary>
        /// Whether the processor (or the system) has a feature.
        /// </summary>
        /// <param name="ProcessorFeature">A PF_* constant.</param>
        /// <returns>
        /// For instruction set features, what CPUID reports. PAE and NX are always on, as
        /// on 64-bit Windows; the VM enforces NX. Everything else, including features this
        /// list doesn't know, is FALSE.
        /// </returns>
        public bool IsProcessorFeaturePresent(uint ProcessorFeature) {
            (_, _, uint ecx1, uint edx1) = Cpu.QueryCpuid(1, 0);
            (_, uint ebx7, _, _) = Cpu.QueryCpuid(7, 0);

            static bool Bit(uint value, int bit) => (value & (1u << bit)) != 0;

            return ProcessorFeature switch {
                PF_COMPARE_EXCHANGE_DOUBLE => Bit(edx1, 8),
                PF_MMX_INSTRUCTIONS_AVAILABLE => Bit(edx1, 23),
                PF_XMMI_INSTRUCTIONS_AVAILABLE => Bit(edx1, 25),
                PF_RDTSC_INSTRUCTION_AVAILABLE => Bit(edx1, 4),
                PF_PAE_ENABLED => true,
                PF_XMMI64_INSTRUCTIONS_AVAILABLE => Bit(edx1, 26),
                PF_NX_ENABLED => true,
                PF_SSE3_INSTRUCTIONS_AVAILABLE => Bit(ecx1, 0),
                PF_COMPARE_EXCHANGE128 => Bit(ecx1, 13),
                PF_XSAVE_ENABLED => Bit(ecx1, 26),
                PF_RDRAND_INSTRUCTION_AVAILABLE => Bit(ecx1, 30),
                PF_SSSE3_INSTRUCTIONS_AVAILABLE => Bit(ecx1, 9),
                PF_SSE4_1_INSTRUCTIONS_AVAILABLE => Bit(ecx1, 19),
                PF_SSE4_2_INSTRUCTIONS_AVAILABLE => Bit(ecx1, 20),
                PF_AVX_INSTRUCTIONS_AVAILABLE => Bit(ecx1, 28),
                PF_AVX2_INSTRUCTIONS_AVAILABLE => Bit(ebx7, 5),
                PF_AVX512F_INSTRUCTIONS_AVAILABLE => Bit(ebx7, 16),
                _ => false,
            };
        }

        /// <summary>
        /// Gets the processor state components the system saves with a thread's context.
        /// </summary>
        /// <returns>XSTATE_MASK_LEGACY: x87 and SSE, as XGETBV reports. There's no AVX.</returns>
        public ulong GetEnabledXStateFeatures() {
            return 0x3;
        }

        /// <summary>
        /// Gets the number of the processor the thread runs on.
        /// </summary>
        /// <returns>0: there's one processor.</returns>
        public uint GetCurrentProcessorNumber() {
            return 0;
        }

        /// <summary>
        /// Gets the group and number of the processor the thread runs on.
        /// </summary>
        /// <param name="ProcNumber">Receives the PROCESSOR_NUMBER: group 0, number 0.</param>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        public void GetCurrentProcessorNumberEx(ulong ProcNumber) {
            WriteProcessorNumber(ProcNumber, 0, 0);
        }

        /// <summary>
        /// Gets the number of processor groups.
        /// </summary>
        /// <returns>1.</returns>
        public ushort GetActiveProcessorGroupCount() {
            return 1;
        }

        /// <summary>
        /// Gets the NUMA node of a processor.
        /// </summary>
        /// <param name="Processor">The PROCESSOR_NUMBER.</param>
        /// <param name="NodeNumber">Receives the node: 0, or 0xFFFF for a processor that doesn't exist.</param>
        /// <returns>Whether the processor exists; otherwise ERROR_INVALID_PARAMETER.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public bool GetNumaProcessorNodeEx(ulong Processor, ulong NodeNumber) {
            bool exists = IsOnlyProcessor(Processor);
            Span<byte> node = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16LittleEndian(node, exists ? (ushort)0 : ushort.MaxValue);

            if (!memory.TryWrite(NodeNumber, node))
                throw new VMAccessViolationException(NodeNumber, MemoryAccessKind.Write);

            if (!exists)
                SetLastError(ERROR_INVALID_PARAMETER);

            return exists;
        }

        /// <summary>
        /// Gets a thread's ideal processor: the only one.
        /// </summary>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <param name="lpIdealProcessor">Receives the PROCESSOR_NUMBER.</param>
        /// <returns>Whether it's a thread handle; otherwise ERROR_INVALID_HANDLE.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="lpIdealProcessor"/> isn't writable; on Windows the program would crash too.</exception>
        public bool GetThreadIdealProcessorEx(ulong hThread, ulong lpIdealProcessor) {
            if (!IsThread(hThread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            WriteProcessorNumber(lpIdealProcessor, 0, 0);
            return true;
        }

        /// <summary>
        /// Sets a thread's ideal processor, which can only be the one processor there is.
        /// </summary>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <param name="lpIdealProcessor">The PROCESSOR_NUMBER.</param>
        /// <param name="lpPreviousIdealProcessor">Receives the previous one, or NULL.</param>
        /// <returns>Whether it succeeded: ERROR_INVALID_HANDLE for a bad handle, ERROR_INVALID_PARAMETER for another processor.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public bool SetThreadIdealProcessorEx(ulong hThread, ulong lpIdealProcessor, ulong lpPreviousIdealProcessor) {
            if (!IsThread(hThread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if (!IsOnlyProcessor(lpIdealProcessor)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            if (lpPreviousIdealProcessor != 0)
                WriteProcessorNumber(lpPreviousIdealProcessor, 0, 0);

            return true;
        }

        /// <summary>
        /// Whether a PROCESSOR_NUMBER names the only processor: group 0, number 0.
        /// </summary>
        /// <exception cref="VMAccessViolationException">It isn't readable; on Windows the program would crash too.</exception>
        private bool IsOnlyProcessor(ulong processorNumber) {
            Span<byte> bytes = stackalloc byte[3];

            if (!memory.TryRead(processorNumber, bytes))
                throw new VMAccessViolationException(processorNumber, MemoryAccessKind.Read);

            return BinaryPrimitives.ReadUInt16LittleEndian(bytes) == 0 && bytes[2] == 0;
        }

        /// <summary>
        /// Writes a PROCESSOR_NUMBER: WORD Group, BYTE Number, BYTE Reserved.
        /// </summary>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        private void WriteProcessorNumber(ulong address, ushort group, byte number) {
            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt16LittleEndian(bytes, group);
            bytes[2] = number;
            bytes[3] = 0;

            if (!memory.TryWrite(address, bytes))
                throw new VMAccessViolationException(address, MemoryAccessKind.Write);
        }
    }
}
