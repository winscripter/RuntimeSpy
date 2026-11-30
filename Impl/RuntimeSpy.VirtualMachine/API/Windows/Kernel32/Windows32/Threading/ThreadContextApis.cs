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

using RuntimeSpy.VirtualMachine.Exceptions;
using RuntimeSpy.VirtualMachine.Memory;
using System.Buffers.Binary;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Thread contexts. The calling thread's context is its state as it is right after the
    // call, and setting it takes effect once the call returns: with the control registers,
    // like NtContinue, the thread resumes where the CONTEXT says. Another thread's is the
    // state it'll continue with when it next runs: where it was switched out, which is
    // after an instruction or an API call, or at the start for one that hasn't run yet.
    // On Windows the thread should be suspended for its context to stay as read.
    //
    // XState: the processor doesn't report XSAVE, so the only state components are the
    // legacy x87 and SSE ones (GetEnabledXStateFeatures), which live in the CONTEXT itself:
    // FltSave on AMD64, ExtendedRegisters on i386. CONTEXT_XSTATE isn't supported.
    // The debug registers aren't emulated: they read as 0, and setting them does nothing.
    public partial class WindowsMethods {
        // XState features.
        private const uint XSTATE_LEGACY_FLOATING_POINT = 0;
        private const uint XSTATE_LEGACY_SSE = 1;
        private const ulong XSTATE_MASK_LEGACY = 0x3;

        /// <summary>
        /// The legacy x87 state at the start of an FXSAVE area: up to the XMM registers.
        /// </summary>
        private const uint LegacyFloatingPointLength = 160;

        /// <summary>
        /// Gets a thread's context: the sections ContextFlags asks for, as the thread's
        /// state will be when it next runs (for the calling thread, right after the call).
        /// Other sections are left as they are.
        /// </summary>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <param name="lpContext">The CONTEXT, with ContextFlags set.</param>
        /// <returns>
        /// Whether it succeeded: ERROR_INVALID_HANDLE, ERROR_INVALID_PARAMETER for bad flags,
        /// ERROR_NOT_SUPPORTED for CONTEXT_XSTATE, ERROR_ACCESS_DENIED for a thread that has exited.
        /// </returns>
        /// <exception cref="VMAccessViolationException">The CONTEXT isn't accessible; on Windows the program would crash too.</exception>
        public bool GetThreadContext(ulong hThread, ulong lpContext) {
            if (!TryGetThread(hThread, out ThreadObject? thread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            byte[] context = ReadContextRecord(lpContext);

            if (!TryGetContextSections(context, out uint sections))
                return false;

            byte[] state = new byte[context.Length];

            if (thread.Id != processService.CurrentThreadId) {
                uint error = threads.TryGetThreadContext(thread.Id, state);

                if (error != ERROR_SUCCESS) {
                    SetLastError(error);
                    return false;
                }
            } else if (!exceptions.TryCaptureCallerContext(state, 2)) {
                throw new VMAccessViolationException(lpContext, MemoryAccessKind.Read);
            }

            ExceptionLayouts.CopySections(state, context, sections, pointerSize);
            WriteContextRecord(lpContext, context);
            return true;
        }

        /// <summary>
        /// Sets a thread's context: the sections ContextFlags names are loaded when it next
        /// runs (for the calling thread, once the call returns). With CONTEXT_CONTROL, the
        /// thread continues where the CONTEXT says.
        /// </summary>
        /// <param name="hThread">The thread: its pseudo-handle or a real handle.</param>
        /// <param name="lpContext">The CONTEXT.</param>
        /// <returns>
        /// Whether it succeeded: ERROR_INVALID_HANDLE, ERROR_INVALID_PARAMETER for bad flags,
        /// ERROR_NOT_SUPPORTED for CONTEXT_XSTATE, ERROR_ACCESS_DENIED for a thread that has exited.
        /// </returns>
        /// <exception cref="VMAccessViolationException">The CONTEXT isn't readable; on Windows the program would crash too.</exception>
        public bool SetThreadContext(ulong hThread, ulong lpContext) {
            if (!TryGetThread(hThread, out ThreadObject? thread)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            byte[] context = ReadContextRecord(lpContext);

            if (!TryGetContextSections(context, out uint sections))
                return false;

            sections &= ~ExceptionLayouts.ContextDebugRegisters;

            if (thread.Id == processService.CurrentThreadId) {
                exceptions.RestoreCallerContext(context, sections);
                return true;
            }

            uint error = threads.TrySetThreadContext(thread.Id, context, sections);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Prepares a buffer to hold a CONTEXT: aligns it and sets ContextFlags.
        /// </summary>
        /// <param name="Buffer">The buffer, or NULL to ask for the size needed.</param>
        /// <param name="ContextFlags">The architecture bit and section flags. CONTEXT_XSTATE isn't supported.</param>
        /// <param name="Context">Receives the aligned CONTEXT's address.</param>
        /// <param name="ContextLength">In: the buffer's size. Out: the size needed.</param>
        /// <returns>
        /// Whether it succeeded: ERROR_INSUFFICIENT_BUFFER (with the size in
        /// <paramref name="ContextLength"/>), ERROR_INVALID_PARAMETER for bad flags,
        /// ERROR_NOT_SUPPORTED for CONTEXT_XSTATE.
        /// </returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public bool InitializeContext(ulong Buffer, uint ContextFlags, ulong Context, ulong ContextLength) {
            if (!TryCheckContextFlags(ContextFlags))
                return false;

            // AMD64 contexts must be 16-byte aligned, i386 ones 4-byte aligned.
            ulong alignment = pointerSize == 4 ? 4UL : 16UL;
            uint size = (uint)ExceptionLayouts.GetContextSize(pointerSize);
            uint needed = size + (uint)alignment - 1;
            uint length = ReadGuestUInt32(ContextLength);

            WriteGuestUInt32(ContextLength, needed);

            if (Buffer == 0 || length < needed) {
                SetLastError(ERROR_INSUFFICIENT_BUFFER);
                return false;
            }

            ulong aligned = (Buffer + alignment - 1) & ~(alignment - 1);
            byte[] context = new byte[size];
            BinaryPrimitives.WriteUInt32LittleEndian(context.AsSpan(ExceptionLayouts.GetContextFlagsOffset(pointerSize)), ContextFlags);
            WriteContextRecord(aligned, context);
            WriteGuestPointer(Context, aligned);
            return true;
        }

        /// <summary>
        /// Copies sections of one CONTEXT into another.
        /// </summary>
        /// <param name="Destination">The CONTEXT to copy into. Its ContextFlags gains the sections copied.</param>
        /// <param name="ContextFlags">The architecture bit and the sections to copy; only those the source has are.</param>
        /// <param name="Source">The CONTEXT to copy from.</param>
        /// <returns>Whether it succeeded: ERROR_INVALID_PARAMETER for bad flags, ERROR_NOT_SUPPORTED for CONTEXT_XSTATE.</returns>
        /// <exception cref="VMAccessViolationException">A CONTEXT isn't accessible; on Windows the program would crash too.</exception>
        public bool CopyContext(ulong Destination, uint ContextFlags, ulong Source) {
            if (!TryCheckContextFlags(ContextFlags))
                return false;

            byte[] source = ReadContextRecord(Source);
            byte[] destination = ReadContextRecord(Destination);
            int flagsOffset = ExceptionLayouts.GetContextFlagsOffset(pointerSize);
            uint sourceFlags = BinaryPrimitives.ReadUInt32LittleEndian(source.AsSpan(flagsOffset));
            uint sections = ContextFlags & sourceFlags & ExceptionLayouts.GetSupportedSections(pointerSize);

            ExceptionLayouts.CopySections(source, destination, sections, pointerSize);

            uint destinationFlags = BinaryPrimitives.ReadUInt32LittleEndian(destination.AsSpan(flagsOffset));
            BinaryPrimitives.WriteUInt32LittleEndian(destination.AsSpan(flagsOffset), destinationFlags | sections | ExceptionLayouts.GetArchitectureFlag(pointerSize));
            WriteContextRecord(Destination, destination);
            return true;
        }

        /// <summary>
        /// Finds a processor state component in a CONTEXT. Only the legacy ones exist,
        /// inside the CONTEXT's floating-point area.
        /// </summary>
        /// <param name="Context">The CONTEXT, with its floating-point section (CONTEXT_FLOATING_POINT, or CONTEXT_EXTENDED_REGISTERS on i386).</param>
        /// <param name="FeatureId">XSTATE_LEGACY_FLOATING_POINT (0) or XSTATE_LEGACY_SSE (1).</param>
        /// <param name="Length">Receives the component's size, or NULL.</param>
        /// <returns>The component's address, or NULL for another feature or a CONTEXT without the section.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public ulong LocateXStateFeature(ulong Context, uint FeatureId, ulong Length) {
            uint flags = ReadGuestUInt32(Context + (ulong)ExceptionLayouts.GetContextFlagsOffset(pointerSize));

            if (FeatureId > XSTATE_LEGACY_SSE || (flags & GetLegacyStateSection()) == 0)
                return 0;

            // The FXSAVE area: x87 state, then the XMM registers (8 on i386, 16 on AMD64).
            ulong area = Context + (pointerSize == 4 ? 0xCCUL : 0x100UL);
            ulong address = FeatureId == XSTATE_LEGACY_FLOATING_POINT ? area : area + LegacyFloatingPointLength;
            uint size = FeatureId == XSTATE_LEGACY_FLOATING_POINT ? LegacyFloatingPointLength : (pointerSize == 4 ? 128u : 256u);

            if (Length != 0)
                WriteGuestUInt32(Length, size);

            return address;
        }

        /// <summary>
        /// Gets which processor state components a CONTEXT holds.
        /// </summary>
        /// <param name="Context">The CONTEXT.</param>
        /// <param name="FeatureMask">Receives XSTATE_MASK_LEGACY if it has its floating-point section, otherwise 0.</param>
        /// <returns>TRUE.</returns>
        /// <exception cref="VMAccessViolationException">An argument isn't accessible; on Windows the program would crash too.</exception>
        public bool GetXStateFeaturesMask(ulong Context, ulong FeatureMask) {
            uint flags = ReadGuestUInt32(Context + (ulong)ExceptionLayouts.GetContextFlagsOffset(pointerSize));
            WriteGuestUInt64(FeatureMask, (flags & GetLegacyStateSection()) != 0 ? XSTATE_MASK_LEGACY : 0);
            return true;
        }

        /// <summary>
        /// Sets which processor state components a CONTEXT holds: the legacy ones turn its
        /// floating-point section on or off.
        /// </summary>
        /// <param name="Context">The CONTEXT.</param>
        /// <param name="FeatureMask">XSTATE_MASK_LEGACY bits.</param>
        /// <returns>Whether it succeeded; ERROR_INVALID_PARAMETER for features the processor doesn't have.</returns>
        /// <exception cref="VMAccessViolationException">The CONTEXT isn't accessible; on Windows the program would crash too.</exception>
        public bool SetXStateFeaturesMask(ulong Context, ulong FeatureMask) {
            if ((FeatureMask & ~XSTATE_MASK_LEGACY) != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            ulong field = Context + (ulong)ExceptionLayouts.GetContextFlagsOffset(pointerSize);
            uint flags = ReadGuestUInt32(field);
            uint section = GetLegacyStateSection();
            WriteGuestUInt32(field, FeatureMask != 0 ? flags | section : flags & ~section);
            return true;
        }

        /// <summary>
        /// The section holding the legacy x87 and SSE state: FltSave on AMD64,
        /// ExtendedRegisters (and FloatSave) on i386.
        /// </summary>
        private uint GetLegacyStateSection() {
            return pointerSize == 4
                ? ExceptionLayouts.ContextExtendedRegisters | ExceptionLayouts.ContextFloatingPoint
                : ExceptionLayouts.ContextFloatingPoint;
        }

        /// <summary>
        /// Checks a CONTEXT's ContextFlags and gets its sections. Sets the last error on failure.
        /// </summary>
        private bool TryGetContextSections(byte[] context, out uint sections) {
            uint flags = BinaryPrimitives.ReadUInt32LittleEndian(context.AsSpan(ExceptionLayouts.GetContextFlagsOffset(pointerSize)));
            sections = flags & ExceptionLayouts.GetSupportedSections(pointerSize);
            return TryCheckContextFlags(flags);
        }

        /// <summary>
        /// Checks ContextFlags: the right architecture bit, and only known sections.
        /// Sets the last error on failure.
        /// </summary>
        private bool TryCheckContextFlags(uint flags) {
            uint architecture = ExceptionLayouts.GetArchitectureFlag(pointerSize);

            if ((flags & ExceptionLayouts.ContextXState) != 0) {
                SetLastError(ERROR_NOT_SUPPORTED);
                return false;
            }

            if ((flags & architecture) == 0 || (flags & ~(architecture | ExceptionLayouts.GetSupportedSections(pointerSize))) != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            return true;
        }

        private byte[] ReadContextRecord(ulong address) {
            byte[] context = new byte[ExceptionLayouts.GetContextSize(pointerSize)];

            if (!memory.TryRead(address, context))
                throw new VMAccessViolationException(address, MemoryAccessKind.Read);

            return context;
        }

        private void WriteContextRecord(ulong address, byte[] context) {
            if (!memory.TryWrite(address, context))
                throw new VMAccessViolationException(address, MemoryAccessKind.Write);
        }
    }
}
