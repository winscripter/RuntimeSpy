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
        public bool CloseHandle(ulong hObject) {
            // Pseudo-handles need no closing; closing them does nothing.
            if (IsCurrentProcessPseudoHandle(hObject) || IsCurrentThreadPseudoHandle(hObject))
                return true;

            // Search and event source handles aren't kernel handles: only FindClose and
            // DeregisterEventSource close them.
            if (handles.TryGet(hObject, out FindObject? _) || handles.TryGet(hObject, out EventSourceObject? _) || !handles.TryClose(hObject)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            return true;
        }
    }
}
