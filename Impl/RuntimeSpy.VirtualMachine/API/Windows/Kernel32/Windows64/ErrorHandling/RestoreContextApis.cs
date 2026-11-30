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
    public partial class WindowsMethods {
        /// <summary>
        /// Exception codes RtlRestoreContext treats specially; not supported yet.
        /// </summary>
        private const uint STATUS_LONGJUMP = 0x80000026;
        private const uint STATUS_UNWIND_CONSOLIDATE = 0x80000029;

        private const uint STATUS_NOT_IMPLEMENTED = 0xC0000002;

        /// <summary>
        /// Resumes the thread with a CONTEXT, as unwinding does at its end: the call never
        /// returns. The sections the CONTEXT's ContextFlags names are loaded; the others
        /// keep the caller's values.
        /// </summary>
        /// <param name="ContextRecord">The CONTEXT.</param>
        /// <param name="ExceptionRecord">
        /// NULL, or a record whose code isn't STATUS_LONGJUMP or STATUS_UNWIND_CONSOLIDATE.
        /// Those two (longjmp's and C++ exception handling's) aren't supported yet and raise
        /// STATUS_NOT_IMPLEMENTED instead.
        /// </param>
        /// <exception cref="VMAccessViolationException">An argument isn't readable; on Windows the program would crash too.</exception>
        public void RtlRestoreContext(ulong ContextRecord, ulong ExceptionRecord) {
            if (ExceptionRecord != 0) {
                uint code = ReadGuestUInt32(ExceptionRecord);

                if (code is STATUS_LONGJUMP or STATUS_UNWIND_CONSOLIDATE) {
                    exceptions.RaiseException(STATUS_NOT_IMPLEMENTED, EXCEPTION_NONCONTINUABLE, ReadOnlySpan<ulong>.Empty);
                    return;
                }
            }

            byte[] context = ReadContextRecord(ContextRecord);
            uint flags = BinaryPrimitives.ReadUInt32LittleEndian(context.AsSpan(ExceptionLayouts.GetContextFlagsOffset(pointerSize)));
            exceptions.RestoreCallerContext(context, flags & ExceptionLayouts.GetSupportedSections(pointerSize) & ~ExceptionLayouts.ContextDebugRegisters);
        }
    }
}
