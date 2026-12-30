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

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// The Windows subsystem an executable is made for: IMAGE_SUBSYSTEM_*.
    /// </summary>
    public enum VMSubsystem : ushort {
        Unknown = 0,

        /// <summary>
        /// None: a driver, or a program such as smss.exe that runs before any subsystem does.
        /// </summary>
        Native = 1,

        /// <summary>
        /// A program with windows, and no console.
        /// </summary>
        WindowsGui = 2,

        /// <summary>
        /// A console program.
        /// </summary>
        WindowsConsole = 3,
    }

    /// <summary>
    /// What an executable's headers say about it.
    /// </summary>
    /// <param name="Subsystem">The subsystem it's made for.</param>
    /// <param name="Bitness">32 or 64.</param>
    /// <param name="IsDll">Whether it's a DLL, which can't be started.</param>
    public sealed record VMImageInfo(VMSubsystem Subsystem, int Bitness, bool IsDll);
}
