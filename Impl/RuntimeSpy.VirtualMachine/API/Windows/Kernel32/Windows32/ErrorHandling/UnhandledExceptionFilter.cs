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
        /// The default handling of an exception nothing else handled, which programs call
        /// from their outermost exception filter.
        /// </summary>
        /// <param name="ExceptionInfo">The EXCEPTION_POINTERS.</param>
        /// <returns>
        /// EXCEPTION_CONTINUE_SEARCH if a debugger is attached; otherwise the result of the
        /// filter set by SetUnhandledExceptionFilter, called with <paramref name="ExceptionInfo"/>
        /// (EXCEPTION_CONTINUE_SEARCH becomes EXCEPTION_EXECUTE_HANDLER); without a filter,
        /// EXCEPTION_EXECUTE_HANDLER. Windows would report the error first; the VM doesn't.
        /// </returns>
        public int UnhandledExceptionFilter(ulong ExceptionInfo) {
            return exceptions.FilterUnhandledException(ExceptionInfo);
        }
    }
}
