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
    public partial class WindowsMethods {
        // nStdHandle values (processenv.h): (DWORD)-10, -11 and -12.
        private const uint STD_INPUT_HANDLE = 0xFFFFFFF6;
        private const uint STD_OUTPUT_HANDLE = 0xFFFFFFF5;
        private const uint STD_ERROR_HANDLE = 0xFFFFFFF4;

        /// <remarks>
        /// Like Windows, this returns the handle value even if the program has since
        /// closed it; using a closed handle then fails with ERROR_INVALID_HANDLE.
        /// </remarks>
        public ulong GetStdHandle(uint nStdHandle) {
            switch (nStdHandle) {
                case STD_INPUT_HANDLE:
                    return stdInputHandle;
                case STD_OUTPUT_HANDLE:
                    return stdOutputHandle;
                case STD_ERROR_HANDLE:
                    return stdErrorHandle;
                default:
                    SetLastError(ERROR_INVALID_HANDLE);
                    return INVALID_HANDLE_VALUE;
            }
        }
    }
}
