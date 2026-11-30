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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        /// <summary>
        /// The exception code of a fail-fast without an exception record.
        /// </summary>
        private const uint STATUS_FAIL_FAST_EXCEPTION = 0xC0000602;

        /// <summary>
        /// The flags SetThreadErrorMode accepts.
        /// </summary>
        private const uint ThreadErrorModeFlags = SEM_FAILCRITICALERRORS | SEM_NOGPFAULTERRORBOX | SEM_NOOPENFILEERRORBOX;

        /// <summary>
        /// Ends the process right away for an exception, without calling any exception
        /// handler or filter. The process ends as if the exception were unhandled.
        /// </summary>
        /// <param name="pExceptionRecord">The exception, or NULL for STATUS_FAIL_FAST_EXCEPTION.</param>
        /// <param name="pContextRecord">The context; not used.</param>
        /// <param name="dwFlags">FAIL_FAST_* flags; not used.</param>
        public void RaiseFailFastException(ulong pExceptionRecord, ulong pContextRecord, uint dwFlags) {
            uint code = STATUS_FAIL_FAST_EXCEPTION;
            ulong address = 0;
            Span<ulong> parameters = stackalloc ulong[EXCEPTION_MAXIMUM_PARAMETERS];
            int count = 0;

            // EXCEPTION_RECORD: DWORD ExceptionCode, DWORD ExceptionFlags, pointer
            // ExceptionRecord, pointer ExceptionAddress, DWORD NumberParameters, then
            // ExceptionInformation, aligned to a pointer. A record that can't be read
            // still ends the process, with the default code.
            if (pExceptionRecord != 0 && memory.TryReadUInt32(pExceptionRecord, out uint recordCode)) {
                code = recordCode;
                ulong p = (ulong)pointerSize;

                if (TryReadPointerSized(pExceptionRecord + 8 + p, out ulong recordAddress))
                    address = recordAddress;

                if (memory.TryReadUInt32(pExceptionRecord + 8 + (2 * p), out uint number)) {
                    ulong information = pExceptionRecord + (pointerSize == 4 ? 20UL : 32UL);

                    int limit = (int)Math.Min(number, (uint)EXCEPTION_MAXIMUM_PARAMETERS);

                    while (count < limit &&
                        TryReadPointerSized(information + ((ulong)count * p), out parameters[count]))
                        count++;
                }
            }

            exceptions.FailFast(code, address, parameters.Slice(0, count));
        }

        /// <summary>
        /// Sets the calling thread's error mode.
        /// </summary>
        /// <param name="dwNewMode">SEM_FAILCRITICALERRORS, SEM_NOGPFAULTERRORBOX and SEM_NOOPENFILEERRORBOX.</param>
        /// <param name="lpOldMode">Receives the previous mode, or NULL.</param>
        /// <returns>Whether it succeeded; ERROR_INVALID_PARAMETER for other flags.</returns>
        /// <exception cref="Memory.VMAccessViolationException"><paramref name="lpOldMode"/> isn't writable; on Windows the program would crash too.</exception>
        public bool SetThreadErrorMode(uint dwNewMode, ulong lpOldMode) {
            if ((dwNewMode & ~ThreadErrorModeFlags) != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            if (lpOldMode != 0)
                WriteGuestUInt32(lpOldMode, CurrentThreadObject.ErrorMode);

            CurrentThreadObject.ErrorMode = dwNewMode;
            return true;
        }

        /// <summary>
        /// Gets the calling thread's error mode.
        /// </summary>
        /// <returns>The SEM_* flags.</returns>
        public uint GetThreadErrorMode() => CurrentThreadObject.ErrorMode;

        private bool TryReadPointerSized(ulong address, out ulong value) {
            if (pointerSize == 4) {
                bool read = memory.TryReadUInt32(address, out uint narrow);
                value = narrow;
                return read;
            }

            return memory.TryReadUInt64(address, out value);
        }
    }
}
