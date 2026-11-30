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

using System.Buffers.Binary;
using System.Runtime.Intrinsics;

namespace RuntimeSpy.VirtualMachine.Exceptions {
    /// <summary>
    /// The registers that unwinding works on, and where each restored register was read
    /// from (KNONVOLATILE_CONTEXT_POINTERS).
    /// </summary>
    internal sealed class UnwindContext {
        /// <summary>
        /// General-purpose registers in encoding order (RAX, RCX, RDX, RBX, RSP, …, R15).
        /// </summary>
        public ulong[] Gpr { get; } = new ulong[16];

        public Vector128<ulong>[] Xmm { get; } = new Vector128<ulong>[16];

        /// <summary>
        /// Address each general-purpose register was restored from, or 0 if it wasn't.
        /// </summary>
        public ulong[] GprLocations { get; } = new ulong[16];

        /// <summary>
        /// Address each XMM register was restored from, or 0 if it wasn't.
        /// </summary>
        public ulong[] XmmLocations { get; } = new ulong[16];

        public ulong Rip { get; set; }

        public ulong Rsp {
            get => Gpr[4];
            set => Gpr[4] = value;
        }

        /// <summary>
        /// Copies the registers and restore locations.
        /// </summary>
        /// <returns>The copy.</returns>
        public UnwindContext Clone() {
            UnwindContext copy = new() { Rip = Rip };
            Array.Copy(Gpr, copy.Gpr, 16);
            Array.Copy(Xmm, copy.Xmm, 16);
            Array.Copy(GprLocations, copy.GprLocations, 16);
            Array.Copy(XmmLocations, copy.XmmLocations, 16);
            return copy;
        }
    }

    /// <summary>
    /// Table-based unwinding of 64-bit code: finds a function's RUNTIME_FUNCTION in the
    /// image's exception directory (.pdata) and undoes its prolog using the UNWIND_INFO
    /// codes (.xdata) to get the caller's registers, as RtlLookupFunctionEntry and
    /// RtlVirtualUnwind do.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every read goes through <see cref="GuestMemory"/> with the program's own access
    /// rights, and every structure comes from the program, so malformed data makes an
    /// operation fail instead of throwing or looping: chains and code counts are bounded.
    /// </para>
    /// <para>
    /// Not supported yet: recognizing that the address is inside an epilog (Windows then
    /// emulates the rest of the epilog instead of undoing the prolog). That only matters
    /// for the frame that faulted, and only when it faulted in its epilog.
    /// </para>
    /// </remarks>
    internal static class Unwinder {
        public const uint UNW_FLAG_NHANDLER = 0;
        public const uint UNW_FLAG_EHANDLER = 1;
        public const uint UNW_FLAG_UHANDLER = 2;
        public const uint UNW_FLAG_CHAININFO = 4;

        // Unwind operations (UNWIND_CODE.UnwindOp).
        private const int UWOP_PUSH_NONVOL = 0;
        private const int UWOP_ALLOC_LARGE = 1;
        private const int UWOP_ALLOC_SMALL = 2;
        private const int UWOP_SET_FPREG = 3;
        private const int UWOP_SAVE_NONVOL = 4;
        private const int UWOP_SAVE_NONVOL_FAR = 5;
        private const int UWOP_EPILOG = 6;      // Version 2; UWOP_SAVE_XMM in version 1.
        private const int UWOP_SPARE_CODE = 7;  // Version 2; UWOP_SAVE_XMM_FAR in version 1.
        private const int UWOP_SAVE_XMM128 = 8;
        private const int UWOP_SAVE_XMM128_FAR = 9;
        private const int UWOP_PUSH_MACHFRAME = 10;

        private const int RuntimeFunctionSize = 12;
        private const int MaxChainDepth = 32;
        private const int ExceptionDirectoryIndex = 3;

        /// <summary>
        /// One UNWIND_INFO, read from guest memory.
        /// </summary>
        private sealed class UnwindInfo {
            public int Version { get; set; }
            public uint Flags { get; set; }
            public int SizeOfProlog { get; set; }
            public int FrameRegister { get; set; }
            public int FrameOffset { get; set; }
            public ushort[] Codes { get; set; } = Array.Empty<ushort>();

            /// <summary>
            /// Address right after the (even-padded) codes: the chained RUNTIME_FUNCTION,
            /// or the exception handler's RVA followed by its data.
            /// </summary>
            public ulong TrailerAddress { get; set; }
        }

        /// <summary>
        /// Finds the RUNTIME_FUNCTION that covers <paramref name="controlPc"/> in an
        /// image's exception directory, by binary search as Windows does.
        /// </summary>
        /// <param name="memory">The program's memory.</param>
        /// <param name="imageBase">Base address of the image containing <paramref name="controlPc"/>.</param>
        /// <param name="controlPc">The instruction address.</param>
        /// <param name="functionEntry">Guest address of the RUNTIME_FUNCTION, or 0.</param>
        /// <returns>False if the image has no entry for the address (it's then a leaf function).</returns>
        public static bool TryLookupFunctionEntry(GuestMemory memory, ulong imageBase, ulong controlPc, out ulong functionEntry) {
            functionEntry = 0;

            if (controlPc < imageBase || controlPc - imageBase > uint.MaxValue)
                return false;

            uint rva = (uint)(controlPc - imageBase);

            if (!TryGetExceptionDirectory(memory, imageBase, out uint directory, out uint size))
                return false;

            long low = 0;
            long high = (size / RuntimeFunctionSize) - 1;

            while (low <= high) {
                long middle = (low + high) / 2;
                ulong entry = imageBase + directory + (ulong)(middle * RuntimeFunctionSize);

                if (!TryReadRuntimeFunction(memory, entry, out uint begin, out uint end, out _))
                    return false;

                if (rva < begin) {
                    high = middle - 1;
                } else if (rva >= end) {
                    low = middle + 1;
                } else {
                    functionEntry = entry;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Unwinds a leaf function, which has no unwind data and doesn't touch the stack:
        /// the return address is at RSP.
        /// </summary>
        /// <param name="memory">The program's memory.</param>
        /// <param name="context">The registers; updated to the caller's.</param>
        /// <returns>False if the stack isn't readable.</returns>
        public static bool TryUnwindLeaf(GuestMemory memory, UnwindContext context) {
            if (!memory.TryReadUInt64(context.Rsp, out ulong returnAddress))
                return false;

            context.Rip = returnAddress;
            context.Rsp += 8;
            return true;
        }

        /// <summary>
        /// Unwinds one frame, as RtlVirtualUnwind does: undoes the function's prolog (only
        /// the part that has run, if <paramref name="controlPc"/> is inside it), follows
        /// chained unwind info, then pops the return address.
        /// </summary>
        /// <param name="memory">The program's memory.</param>
        /// <param name="handlerType">UNW_FLAG_EHANDLER or UNW_FLAG_UHANDLER to get that kind of language handler, or 0.</param>
        /// <param name="imageBase">Base address of the image containing the function.</param>
        /// <param name="controlPc">The instruction address in the function.</param>
        /// <param name="functionEntry">Guest address of the function's RUNTIME_FUNCTION.</param>
        /// <param name="context">The function's registers; updated to the caller's.</param>
        /// <param name="handler">The language handler of the requested kind, or 0. Never returned while inside the prolog.</param>
        /// <param name="handlerData">Address of the handler's data, or 0.</param>
        /// <param name="establisherFrame">The function's frame pointer: the frame register's value minus its offset, or RSP if it has none.</param>
        /// <returns>False if the unwind data or the stack can't be read or is malformed.</returns>
        public static bool TryVirtualUnwind(GuestMemory memory, uint handlerType, ulong imageBase, ulong controlPc, ulong functionEntry,
            UnwindContext context, out ulong handler, out ulong handlerData, out ulong establisherFrame) {
            handler = 0;
            handlerData = 0;
            establisherFrame = 0;

            if (!TryReadRuntimeFunction(memory, functionEntry, out uint begin, out _, out uint unwindRva) ||
                !TryReadUnwindInfo(memory, imageBase + unwindRva, out UnwindInfo primary))
                return false;

            ulong functionStart = imageBase + begin;
            ulong prologOffset = controlPc >= functionStart ? controlPc - functionStart : ulong.MaxValue;
            bool inProlog = prologOffset < (ulong)primary.SizeOfProlog;

            establisherFrame = GetFrameBase(primary, inProlog ? prologOffset : ulong.MaxValue, context);

            if (!TryApplyCodes(memory, primary, inProlog ? prologOffset : ulong.MaxValue, establisherFrame, context, out bool machineFrame))
                return false;

            // Chained unwind info describes the rest of the function's prolog, which has
            // fully run by the time the chained part runs.
            UnwindInfo current = primary;

            for (int depth = 0; (current.Flags & UNW_FLAG_CHAININFO) != 0; depth++) {
                if (depth >= MaxChainDepth ||
                    !TryReadRuntimeFunction(memory, current.TrailerAddress, out _, out _, out uint chainedRva) ||
                    !TryReadUnwindInfo(memory, imageBase + chainedRva, out UnwindInfo chained))
                    return false;

                ulong frameBase = GetFrameBase(chained, ulong.MaxValue, context);

                if (!TryApplyCodes(memory, chained, ulong.MaxValue, frameBase, context, out bool chainedMachineFrame))
                    return false;

                machineFrame |= chainedMachineFrame;
                current = chained;
            }

            // A machine frame already restored RIP and RSP.
            if (!machineFrame && !TryUnwindLeaf(memory, context))
                return false;

            uint handlerFlags = primary.Flags & (UNW_FLAG_EHANDLER | UNW_FLAG_UHANDLER);

            if (!inProlog && (handlerFlags & handlerType) != 0) {
                if (!memory.TryReadUInt32(primary.TrailerAddress, out uint handlerRva))
                    return false;

                handler = imageBase + handlerRva;
                handlerData = primary.TrailerAddress + 4;
            }

            return true;
        }

        /// <summary>
        /// The frame base that frame-relative unwind codes (UWOP_SAVE_NONVOL and the like)
        /// are relative to: the frame register minus its offset once UWOP_SET_FPREG has run,
        /// otherwise RSP.
        /// </summary>
        private static ulong GetFrameBase(UnwindInfo info, ulong prologOffset, UnwindContext context) {
            if (info.FrameRegister == 0)
                return context.Rsp;

            ulong framePointer = context.Gpr[info.FrameRegister] - (ulong)(info.FrameOffset * 16);

            if (prologOffset == ulong.MaxValue)
                return framePointer;

            // Inside the prolog, only if the instruction that set the frame register has run.
            for (int i = 0; i < info.Codes.Length; i += Math.Max(1, GetSlotCount(info.Codes[i], info.Version))) {
                if (((info.Codes[i] >> 8) & 0xF) == UWOP_SET_FPREG && (info.Codes[i] & 0xFF) <= (int)prologOffset)
                    return framePointer;
            }

            return context.Rsp;
        }

        /// <summary>
        /// Applies the unwind codes in order, skipping codes for prolog instructions that
        /// haven't run yet (whose offset is past <paramref name="prologOffset"/>).
        /// </summary>
        private static bool TryApplyCodes(GuestMemory memory, UnwindInfo info, ulong prologOffset, ulong frameBase, UnwindContext context, out bool machineFrame) {
            machineFrame = false;
            ushort[] codes = info.Codes;

            for (int i = 0; i < codes.Length;) {
                int codeOffset = codes[i] & 0xFF;
                int operation = (codes[i] >> 8) & 0xF;
                int operationInfo = codes[i] >> 12;
                int slots = GetSlotCount(codes[i], info.Version);

                if (slots == 0 || i + slots > codes.Length)
                    return false;

                if ((ulong)codeOffset > prologOffset) {
                    i += slots;
                    continue;
                }

                switch (operation) {
                    case UWOP_PUSH_NONVOL:
                        if (!TryRestore(memory, context, operationInfo, context.Rsp))
                            return false;

                        context.Rsp += 8;
                        break;

                    case UWOP_ALLOC_LARGE:
                        context.Rsp += operationInfo == 0
                            ? (ulong)codes[i + 1] * 8
                            : codes[i + 1] | ((ulong)codes[i + 2] << 16);
                        break;

                    case UWOP_ALLOC_SMALL:
                        context.Rsp += (ulong)((operationInfo * 8) + 8);
                        break;

                    case UWOP_SET_FPREG:
                        context.Rsp = context.Gpr[info.FrameRegister] - (ulong)(info.FrameOffset * 16);
                        break;

                    case UWOP_SAVE_NONVOL:
                        if (!TryRestore(memory, context, operationInfo, frameBase + ((ulong)codes[i + 1] * 8)))
                            return false;
                        break;

                    case UWOP_SAVE_NONVOL_FAR:
                        if (!TryRestore(memory, context, operationInfo, frameBase + (codes[i + 1] | ((ulong)codes[i + 2] << 16))))
                            return false;
                        break;

                    case UWOP_SAVE_XMM128:
                        if (!TryRestoreXmm(memory, context, operationInfo, frameBase + ((ulong)codes[i + 1] * 16)))
                            return false;
                        break;

                    case UWOP_SAVE_XMM128_FAR:
                        if (!TryRestoreXmm(memory, context, operationInfo, frameBase + (codes[i + 1] | ((ulong)codes[i + 2] << 16))))
                            return false;
                        break;

                    case UWOP_PUSH_MACHFRAME:
                        // RIP, CS, EFLAGS, old RSP and SS, optionally preceded by an error code.
                        if (operationInfo == 1)
                            context.Rsp += 8;

                        if (!memory.TryReadUInt64(context.Rsp, out ulong rip) || !memory.TryReadUInt64(context.Rsp + 24, out ulong rsp))
                            return false;

                        context.Rip = rip;
                        context.Rsp = rsp;
                        machineFrame = true;
                        break;

                    case UWOP_EPILOG:
                    case UWOP_SPARE_CODE:
                        // Epilog descriptions (version 2) and obsolete codes: nothing to undo.
                        break;

                    default:
                        return false;
                }

                i += slots;
            }

            return true;
        }

        /// <summary>
        /// Number of 2-byte slots an unwind code occupies, or 0 for an unknown operation.
        /// </summary>
        private static int GetSlotCount(ushort code, int version) {
            int operation = (code >> 8) & 0xF;
            int operationInfo = code >> 12;

            return operation switch {
                UWOP_PUSH_NONVOL => 1,
                UWOP_ALLOC_LARGE => operationInfo == 0 ? 2 : 3,
                UWOP_ALLOC_SMALL => 1,
                UWOP_SET_FPREG => 1,
                UWOP_SAVE_NONVOL => 2,
                UWOP_SAVE_NONVOL_FAR => 3,
                UWOP_EPILOG => version >= 2 ? 1 : 2,
                UWOP_SPARE_CODE => version >= 2 ? 2 : 3,
                UWOP_SAVE_XMM128 => 2,
                UWOP_SAVE_XMM128_FAR => 3,
                UWOP_PUSH_MACHFRAME => 1,
                _ => 0,
            };
        }

        private static bool TryRestore(GuestMemory memory, UnwindContext context, int register, ulong address) {
            if (!memory.TryReadUInt64(address, out ulong value))
                return false;

            context.Gpr[register] = value;
            context.GprLocations[register] = address;
            return true;
        }

        private static bool TryRestoreXmm(GuestMemory memory, UnwindContext context, int register, ulong address) {
            Span<byte> bytes = stackalloc byte[16];

            if (!memory.TryRead(address, bytes))
                return false;

            context.Xmm[register] = Vector128.Create(BinaryPrimitives.ReadUInt64LittleEndian(bytes), BinaryPrimitives.ReadUInt64LittleEndian(bytes.Slice(8)));
            context.XmmLocations[register] = address;
            return true;
        }

        private static bool TryReadRuntimeFunction(GuestMemory memory, ulong address, out uint begin, out uint end, out uint unwindRva) {
            Span<byte> bytes = stackalloc byte[RuntimeFunctionSize];
            begin = end = unwindRva = 0;

            if (!memory.TryRead(address, bytes))
                return false;

            begin = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
            end = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(4));
            unwindRva = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(8));
            return begin < end;
        }

        private static bool TryReadUnwindInfo(GuestMemory memory, ulong address, out UnwindInfo info) {
            info = new UnwindInfo();
            Span<byte> header = stackalloc byte[4];

            if (!memory.TryRead(address, header))
                return false;

            info.Version = header[0] & 0x7;
            info.Flags = (uint)(header[0] >> 3);
            info.SizeOfProlog = header[1];
            info.FrameRegister = header[3] & 0xF;
            info.FrameOffset = header[3] >> 4;

            if (info.Version is not 1 and not 2)
                return false;

            int count = header[2];
            Span<byte> codes = stackalloc byte[count * 2];

            if (!memory.TryRead(address + 4, codes))
                return false;

            info.Codes = new ushort[count];

            for (int i = 0; i < count; i++)
                info.Codes[i] = BinaryPrimitives.ReadUInt16LittleEndian(codes.Slice(2 * i));

            // The codes array is padded to an even number of slots.
            info.TrailerAddress = address + 4 + (ulong)(((count + 1) & ~1) * 2);
            return true;
        }

        /// <summary>
        /// Reads the exception directory (.pdata) of a PE32+ image from its mapped headers.
        /// </summary>
        private static bool TryGetExceptionDirectory(GuestMemory memory, ulong imageBase, out uint rva, out uint size) {
            rva = size = 0;
            Span<byte> directory = stackalloc byte[8];

            if (!memory.TryReadUInt32(imageBase + 0x3C, out uint ntOffset) ||
                !memory.TryReadUInt32(imageBase + ntOffset, out uint signature) || signature != 0x00004550 ||
                !memory.TryRead(imageBase + ntOffset + 24, directory.Slice(0, 2)) ||
                BinaryPrimitives.ReadUInt16LittleEndian(directory) != 0x20B)
                return false;

            // PE32+ optional header: the data directories start 112 bytes in.
            if (!memory.TryRead(imageBase + ntOffset + 24 + 112 + (ExceptionDirectoryIndex * 8), directory))
                return false;

            rva = BinaryPrimitives.ReadUInt32LittleEndian(directory);
            size = BinaryPrimitives.ReadUInt32LittleEndian(directory.Slice(4));
            return rva != 0 && size >= RuntimeFunctionSize;
        }
    }
}
