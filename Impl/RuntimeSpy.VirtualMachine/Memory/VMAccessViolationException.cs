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

namespace RuntimeSpy.VirtualMachine.Memory {
    /// <summary>
    /// Why an access faulted.
    /// </summary>
    public enum MemoryFaultKind {
        /// <summary>
        /// The memory isn't committed or doesn't allow the access: STATUS_ACCESS_VIOLATION.
        /// </summary>
        AccessViolation,

        /// <summary>
        /// The page was a guard page, which it no longer is: STATUS_GUARD_PAGE_VIOLATION.
        /// </summary>
        GuardPage,

        /// <summary>
        /// The thread's stack couldn't grow any further: STATUS_STACK_OVERFLOW.
        /// </summary>
        StackOverflow,
    }

    /// <summary>
    /// Thrown when the program running in the VM accesses memory that isn't committed
    /// or doesn't allow the access, like an access violation (0xC0000005) on Windows; or
    /// touches a guard page, or runs out of stack.
    /// </summary>
    public sealed class VMAccessViolationException : Exception {
        /// <summary>
        /// Creates the exception for a faulting access.
        /// </summary>
        /// <param name="address">The address that was accessed.</param>
        /// <param name="access">What the access tried to do.</param>
        /// <param name="kind">Why it faulted.</param>
        internal VMAccessViolationException(ulong address, MemoryAccessKind access, MemoryFaultKind kind = MemoryFaultKind.AccessViolation) {
            Address = address;
            Access = access;
            Kind = kind;
        }

        /// <summary>
        /// Why the access faulted.
        /// </summary>
        public MemoryFaultKind Kind { get; }

        /// <summary>
        /// The address that was accessed.
        /// </summary>
        public ulong Address { get; }

        /// <summary>
        /// What the access tried to do.
        /// </summary>
        public MemoryAccessKind Access { get; }

        /// <summary>
        /// Address of the instruction that faulted, filled in by the CPU. For a fault
        /// inside a managed API implementation, the address of the import thunk.
        /// </summary>
        public ulong? InstructionPointer { get; internal set; }

        /// <summary>
        /// Describes the fault.
        /// </summary>
        public override string Message {
            get {
                string verb = Access switch {
                    MemoryAccessKind.Read => "reading",
                    MemoryAccessKind.Write => "writing",
                    _ => "executing",
                };

                string location = InstructionPointer is ulong ip ? $" at instruction 0x{ip:X}" : string.Empty;
                string what = Kind switch {
                    MemoryFaultKind.GuardPage => "Guard page violation",
                    MemoryFaultKind.StackOverflow => "Stack overflow",
                    _ => "Access violation",
                };

                return $"{what} {verb} 0x{Address:X}{location}.";
            }
        }
    }
}
