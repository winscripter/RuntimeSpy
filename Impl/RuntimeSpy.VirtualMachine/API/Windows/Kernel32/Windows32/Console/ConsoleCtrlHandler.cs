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
        /// <summary>
        /// Most console control handlers a program can register, so that registering in a
        /// loop can't use up the host's memory.
        /// </summary>
        private const int MaxConsoleCtrlHandlers = 1024;

        private readonly List<ulong> consoleCtrlHandlers = new();

        /// <summary>
        /// Registers or removes a console control handler. The VM's console sends no
        /// control events yet, so handlers are kept but never called.
        /// </summary>
        /// <param name="HandlerRoutine">The handler, BOOL WINAPI Handler(DWORD), or NULL for the Ctrl+C setting, which has no effect without Ctrl+C events.</param>
        /// <param name="Add">Whether to add the handler (or ignore Ctrl+C), rather than remove it (or stop ignoring it).</param>
        /// <returns>Whether it succeeded: ERROR_INVALID_PARAMETER for removing a handler that isn't registered, ERROR_NOT_ENOUGH_MEMORY for too many.</returns>
        public bool SetConsoleCtrlHandler(ulong HandlerRoutine, bool Add) {
            if (HandlerRoutine == 0)
                return true;

            if (Add) {
                if (consoleCtrlHandlers.Count >= MaxConsoleCtrlHandlers) {
                    SetLastError(ERROR_NOT_ENOUGH_MEMORY);
                    return false;
                }

                consoleCtrlHandlers.Add(HandlerRoutine);
                return true;
            }

            // Like Windows, removes the most recently added registration.
            int index = consoleCtrlHandlers.LastIndexOf(HandlerRoutine);

            if (index < 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            consoleCtrlHandlers.RemoveAt(index);
            return true;
        }
    }
}
