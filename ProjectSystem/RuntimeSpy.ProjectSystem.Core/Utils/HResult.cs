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

namespace RuntimeSpy.ProjectSystem.Core.Utils {
    static class HResult {
        public const int S_OK = 0;
        public const int S_FALSE = 1;
        public const int E_NOTIMPL = unchecked((int)0x80004001);
        public const int E_POINTER = unchecked((int)0x80004003);
        public const int E_NOINTERFACE = unchecked((int)0x80004002);
        public const int E_FAIL = unchecked((int)0x80004005);
        public const int E_INVALIDARG = unchecked((int)0x80070057);
        public const int DISP_E_MEMBERNOTFOUND = unchecked((int)0x80020003);
        public const int E_ABORT = unchecked((int)0x80004004);
        public const int OLE_E_PROMPTSAVECANCELLED = unchecked((int)0x8004000C);
        public const int REGDB_E_CLASSNOTREG = unchecked((int)0x80040154);
        public const int HRESULT_FILE_NOT_FOUND = unchecked((int)0x80070002);      // HRESULT_FROM_WIN32(ERROR_FILE_NOT_FOUND)
        public const int HRESULT_FILE_EXISTS = unchecked((int)0x80070050);         // HRESULT_FROM_WIN32(ERROR_FILE_EXISTS)
    }
}
