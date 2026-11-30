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

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// Provides access to the registers that the 32-bit Windows calling
    /// conventions (such as <c>__stdcall</c>) read from and write to.
    /// </summary>
    public interface IVMABIWin32Registers {
        /// <summary>
        /// Integer and pointer return values.
        /// </summary>
        uint Eax { get; set; }

        /// <summary>
        /// Upper half of 64-bit integer return values (EDX:EAX).
        /// </summary>
        uint Edx { get; set; }

        /// <summary>
        /// Stack pointer. On entry to a function it points to the return address,
        /// followed by the arguments.
        /// </summary>
        uint Esp { get; set; }

        /// <summary>
        /// Instruction pointer.
        /// </summary>
        uint Eip { get; set; }

        /// <summary>
        /// Pushes a value onto the x87 register stack. Floating-point values are
        /// returned in ST(0).
        /// </summary>
        void FpuPush(double value);
    }
}
