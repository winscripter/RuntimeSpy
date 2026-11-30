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

using System.Globalization;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// A call a program made to a Windows API function the VM implements, as it returned.
    /// </summary>
    /// <remarks>
    /// For a function that returns once guest code it calls has run (such as _initterm_e or
    /// InitOnceExecuteOnce), the return value is what it had before then; for a void
    /// function, it's whatever was in the register.
    /// </remarks>
    public readonly struct VMApiCall {
        public VMApiCall(string dll, string function, uint threadId, ulong returnValue, uint lastError, string? detail = null) {
            Dll = dll;
            Function = function;
            ThreadId = threadId;
            ReturnValue = returnValue;
            LastError = lastError;
            Detail = detail;
        }

        /// <summary>
        /// What the call was about, for the calls that say: such as the file name LoadLibrary
        /// or CreateFile was given. Null for the others.
        /// </summary>
        public string? Detail { get; }

        /// <summary>
        /// The DLL the program called it through, such as <c>api-ms-win-crt-heap-l1-1-0.dll</c>.
        /// </summary>
        public string Dll { get; }

        /// <summary>
        /// The function's name.
        /// </summary>
        public string Function { get; }

        /// <summary>
        /// The calling thread's ID.
        /// </summary>
        public uint ThreadId { get; }

        /// <summary>
        /// What it returned: RAX, or EAX for a 32-bit program.
        /// </summary>
        public ulong ReturnValue { get; }

        /// <summary>
        /// The thread's last error after the call.
        /// </summary>
        public uint LastError { get; }

        /// <summary>
        /// For example <c>[0x1004] kernel32.dll!LoadLibraryExW("mscorrc.dll") = 0x0 (last error 126)</c>.
        /// </summary>
        public override string ToString() {
            string detail = Detail is null ? string.Empty : "(\"" + Detail + "\")";
            return string.Format(CultureInfo.InvariantCulture, "[0x{0:X}] {1}!{2}{3} = 0x{4:X} (last error {5})", ThreadId, Dll, Function, detail, ReturnValue, LastError);
        }
    }
}
