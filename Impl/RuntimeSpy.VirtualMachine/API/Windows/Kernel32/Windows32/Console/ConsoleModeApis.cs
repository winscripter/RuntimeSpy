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

using RuntimeSpy.Contracts.VirtualMachine;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Console modes. They're fixed: the defaults of a Windows console, with virtual
    // terminal sequences on for output, since the VM's console is a terminal that
    // understands them (such as xterm in the IDE).
    //
    // GetConsoleMode is also how programs tell whether a handle is the console at all:
    // a handle to a file or pipe fails with ERROR_INVALID_HANDLE.
    public partial class WindowsMethods {
        // Input: ENABLE_PROCESSED_INPUT | ENABLE_LINE_INPUT | ENABLE_ECHO_INPUT |
        // ENABLE_MOUSE_INPUT | ENABLE_INSERT_MODE | ENABLE_QUICK_EDIT_MODE |
        // ENABLE_EXTENDED_FLAGS | ENABLE_AUTO_POSITION.
        private const uint DefaultConsoleInputMode = 0x1F7;

        // Output: ENABLE_PROCESSED_OUTPUT | ENABLE_WRAP_AT_EOL_OUTPUT |
        // ENABLE_VIRTUAL_TERMINAL_PROCESSING.
        private const uint DefaultConsoleOutputMode = 0x7;

        /// <summary>
        /// Gets a console handle's mode.
        /// </summary>
        /// <param name="hConsoleHandle">A console input or output handle.</param>
        /// <param name="lpMode">Receives the mode.</param>
        /// <returns>Whether it's a console handle; otherwise ERROR_INVALID_HANDLE, or ERROR_NOACCESS if <paramref name="lpMode"/> isn't writable.</returns>
        public bool GetConsoleMode(ulong hConsoleHandle, ulong lpMode) {
            if (!handles.TryGet(hConsoleHandle, out ConsoleObject? target)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            uint mode = target.Stream == VMStandardStream.Input ? DefaultConsoleInputMode : DefaultConsoleOutputMode;

            if (!memory.TryWriteUInt32(lpMode, mode)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }
    }
}
