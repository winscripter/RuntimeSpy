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
    /// Decides whether an executable or DLL on the VM's disk may be loaded.
    /// </summary>
    /// <remarks>
    /// Loading reads the whole file into host memory to parse it, so this is asked
    /// before the file is read, to keep a huge file from starving the host's RAM. What
    /// the image maps into the VM is limited separately, by the VM's memory.
    /// </remarks>
    public interface IVMDllLoadSafetyCheck {
        /// <summary>
        /// Decides whether a file may be read and loaded.
        /// </summary>
        /// <param name="path">The file's full path inside the VM, such as <c>C:\Tests\TestDll.dll</c>.</param>
        /// <param name="fileSize">The file's size in bytes.</param>
        /// <returns>Whether it may be loaded.</returns>
        bool IsSafeToLoad(string path, long fileSize);
    }
}
