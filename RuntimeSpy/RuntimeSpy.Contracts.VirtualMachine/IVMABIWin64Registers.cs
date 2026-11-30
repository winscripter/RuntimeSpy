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
    /// General-purpose registers, numbered in x86-64 encoding order.
    /// </summary>
    public enum Win64Gpr {
        Rax, Rcx, Rdx, Rbx, Rsp, Rbp, Rsi, Rdi,
        R8, R9, R10, R11, R12, R13, R14, R15
    }

    /// <summary>
    /// Provides access to the registers that the Microsoft x64 calling convention
    /// reads from and writes to.
    /// </summary>
    public interface IVMABIWin64Registers {
        ulong GetGpr(Win64Gpr register);
        void SetGpr(Win64Gpr register, ulong value);

        /// <summary>
        /// Low 64 bits of XMM<paramref name="index"/> (floating-point arguments and returns).
        /// </summary>
        ulong GetXmmLow(int index);

        /// <summary>
        /// Sets the low 64 bits of XMM<paramref name="index"/>; the upper bits are preserved.
        /// </summary>
        void SetXmmLow(int index, ulong value);

        /// <summary>
        /// Stack pointer. On entry to a function it points to the return address,
        /// followed by 32 bytes of shadow space and then any stack arguments.
        /// </summary>
        ulong Rsp { get; }
    }
}
