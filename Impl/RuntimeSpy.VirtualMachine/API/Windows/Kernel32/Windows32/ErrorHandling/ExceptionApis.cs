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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    public partial class WindowsMethods {
        /// <summary>
        /// Most parameters an exception can carry (EXCEPTION_MAXIMUM_PARAMETERS).
        /// </summary>
        private const int EXCEPTION_MAXIMUM_PARAMETERS = 15;

        /// <summary>
        /// Registers a vectored exception handler.
        /// </summary>
        /// <param name="First">Nonzero to call the handler before those registered so far.</param>
        /// <param name="Handler">The handler: LONG CALLBACK Handler(EXCEPTION_POINTERS *).</param>
        /// <returns>A handle for RemoveVectoredExceptionHandler, or NULL if no more handlers can be registered.</returns>
        public ulong AddVectoredExceptionHandler(uint First, ulong Handler) {
            return exceptions.AddVectoredExceptionHandler(First != 0, Handler);
        }

        /// <summary>
        /// Unregisters a vectored exception handler.
        /// </summary>
        /// <param name="Handle">The handle AddVectoredExceptionHandler returned.</param>
        /// <returns>Nonzero on success, 0 if no handler has that handle.</returns>
        public uint RemoveVectoredExceptionHandler(ulong Handle) {
            return exceptions.RemoveVectoredExceptionHandler(Handle) ? 1u : 0u;
        }

        /// <summary>
        /// Raises a software exception. If a handler continues it, RaiseException returns.
        /// </summary>
        /// <param name="dwExceptionCode">The exception code.</param>
        /// <param name="dwExceptionFlags">0, or EXCEPTION_NONCONTINUABLE.</param>
        /// <param name="nNumberOfArguments">Number of parameters; at most 15 are used. Ignored if <paramref name="lpArguments"/> is NULL.</param>
        /// <param name="lpArguments">Pointer-sized parameters, or NULL.</param>
        /// <exception cref="VMAccessViolationException"><paramref name="lpArguments"/> isn't readable; on Windows the program would crash too.</exception>
        public void RaiseException(uint dwExceptionCode, uint dwExceptionFlags, uint nNumberOfArguments, ulong lpArguments) {
            int count = lpArguments == 0 ? 0 : (int)Math.Min(nNumberOfArguments, EXCEPTION_MAXIMUM_PARAMETERS);
            Span<ulong> arguments = stackalloc ulong[EXCEPTION_MAXIMUM_PARAMETERS];

            for (int i = 0; i < count; i++) {
                ulong address = lpArguments + (ulong)(i * pointerSize);
                bool read;

                if (pointerSize == 4) {
                    read = memory.TryReadUInt32(address, out uint value);
                    arguments[i] = value;
                } else {
                    read = memory.TryReadUInt64(address, out arguments[i]);
                }

                if (!read)
                    throw new VMAccessViolationException(address, MemoryAccessKind.Read);
            }

            exceptions.RaiseException(dwExceptionCode, dwExceptionFlags, arguments.Slice(0, count));
        }

        /// <summary>
        /// Sets the filter called for exceptions that no handler handles.
        /// </summary>
        /// <param name="lpTopLevelExceptionFilter">The filter: LONG WINAPI Filter(EXCEPTION_POINTERS *), or NULL.</param>
        /// <returns>The previous filter, or NULL.</returns>
        public ulong SetUnhandledExceptionFilter(ulong lpTopLevelExceptionFilter) {
            return exceptions.SetUnhandledExceptionFilter(lpTopLevelExceptionFilter);
        }
    }
}
