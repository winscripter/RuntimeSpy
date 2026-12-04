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

namespace DebugServer.COM {
    public enum LIBRARY_PROVIDER_INDEX_TYPE {
        UnknownIndex = 0,
        Identity = 1,
        Runtime = 2,
    }

    public enum CLR_DEBUGGING_PROCESS_FLAGS {
        /**********************************************************************************
         ** This runtime has a non-catchup managed debug event to send                   **
         ** Catchup events include process, app domain, assembly, module, and thread     **
         ** creation notifications that bring the debugger up to the current state after **
         ** attaching. Non-catchup events are everything else.                           **
         **********************************************************************************/
        CLR_DEBUGGING_MANAGED_EVENT_PENDING = 1,

        /**********************************************************************************
         ** The managed event that is pending is a Debugger.Launch request               **
         **********************************************************************************/
        CLR_DEBUGGING_MANAGED_EVENT_DEBUGGER_LAUNCH = 2,
    }
}
