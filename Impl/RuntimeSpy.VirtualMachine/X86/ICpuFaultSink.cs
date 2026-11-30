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

namespace RuntimeSpy.VirtualMachine.X86 {
    /// <summary>
    /// Receives the faults the CPU raises while executing, such as access violations,
    /// divide errors and breakpoints, so they can be turned into exceptions for the
    /// program instead of ending the emulation.
    /// </summary>
    internal interface ICpuFaultSink {
        /// <summary>
        /// Handles a fault. When this is called, the CPU's registers are as they were
        /// before the faulting instruction, and the instruction pointer points at it.
        /// </summary>
        /// <param name="instructionAddress">Address of the faulting instruction.</param>
        /// <param name="fault">The fault: a <see cref="Memory.VMAccessViolationException"/> or a <see cref="CpuException"/>.</param>
        void OnFault(ulong instructionAddress, Exception fault);
    }
}
