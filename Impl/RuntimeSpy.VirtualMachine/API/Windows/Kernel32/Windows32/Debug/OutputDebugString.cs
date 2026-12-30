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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Messages go to the VM's debug service. On Windows a message that can't be read is
    // dropped without crashing (OutputDebugString guards itself), and so is one here,
    // as well as one longer than 32,767 characters, so the host never holds more.
    public partial class WindowsMethods {
        private const int MaxDebugStringLength = 32767;

        /// <summary>
        /// Sends a message to the debugger.
        /// </summary>
        /// <param name="lpOutputString">The message, a UTF-16 string.</param>
        public void OutputDebugStringW(ulong lpOutputString) {
            if (memory.TryReadWideString(lpOutputString, MaxDebugStringLength, out string? message) == GuestStringStatus.Ok)
                debugService.Output(message!);
        }

        /// <summary>
        /// Sends a message to the debugger.
        /// </summary>
        /// <param name="lpOutputString">The message, in the ANSI code page.</param>
        public void OutputDebugStringA(ulong lpOutputString) {
            if (memory.TryReadAnsiString(lpOutputString, MaxDebugStringLength, out string? message) == GuestStringStatus.Ok)
                debugService.Output(message!);
        }
    }
}
