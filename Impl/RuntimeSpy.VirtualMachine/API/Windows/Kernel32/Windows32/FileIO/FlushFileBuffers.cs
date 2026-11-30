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
        public bool FlushFileBuffers(ulong hFile) {
            // Console output isn't buffered, so there is nothing to flush.
            if (handles.TryGet(hFile, out ConsoleObject? _))
                return true;

            if (!handles.TryGet(hFile, out FileObject? file, out HandleAccess access)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if ((access & HandleAccess.Write) == 0) {
                SetLastError(ERROR_ACCESS_DENIED);
                return false;
            }

            try {
                file.Stream.Flush();
            } catch (IOException) {
                SetLastError(ERROR_WRITE_FAULT);
                return false;
            }

            return true;
        }
    }
}
