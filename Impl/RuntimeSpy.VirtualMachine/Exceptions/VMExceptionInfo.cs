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

namespace RuntimeSpy.VirtualMachine.Exceptions {
    /// <summary>
    /// A Windows exception raised in the VM, as its EXCEPTION_RECORD describes it.
    /// </summary>
    public sealed class VMExceptionInfo {
        /// <summary>
        /// Describes an exception.
        /// </summary>
        /// <param name="code">The exception code, such as 0xC0000005 for an access violation.</param>
        /// <param name="flags">Exception flags, such as EXCEPTION_NONCONTINUABLE (1).</param>
        /// <param name="address">Where it happened: the faulting instruction, or where RaiseException returns to.</param>
        /// <param name="parameters">The exception's parameters (ExceptionInformation), at most 15.</param>
        public VMExceptionInfo(uint code, uint flags, ulong address, IReadOnlyList<ulong> parameters) {
            Code = code;
            Flags = flags;
            Address = address;
            Parameters = parameters;
        }

        /// <summary>
        /// The exception code.
        /// </summary>
        public uint Code { get; }

        /// <summary>
        /// Exception flags.
        /// </summary>
        public uint Flags { get; }

        /// <summary>
        /// Where it happened.
        /// </summary>
        public ulong Address { get; }

        /// <summary>
        /// The exception's parameters. For an access violation: 0 (read), 1 (write) or
        /// 8 (execute), then the address that was accessed.
        /// </summary>
        public IReadOnlyList<ulong> Parameters { get; }

        /// <summary>
        /// Copies the exception with another address.
        /// </summary>
        /// <param name="address">The new address.</param>
        /// <returns>The copy.</returns>
        internal VMExceptionInfo WithAddress(ulong address) => new(Code, Flags, address, Parameters);

        /// <summary>
        /// Describes the exception, for diagnostics.
        /// </summary>
        /// <returns>For example "exception 0xC0000005 at 0x4010AC (parameters: 0x1, 0x500010)".</returns>
        public override string ToString() {
            string parameters = Parameters.Count == 0
                ? string.Empty
                : $" (parameters: {string.Join(", ", Parameters.Select(p => $"0x{p:X}"))})";

            return $"exception 0x{Code:X8} at 0x{Address:X}{parameters}";
        }
    }
}
