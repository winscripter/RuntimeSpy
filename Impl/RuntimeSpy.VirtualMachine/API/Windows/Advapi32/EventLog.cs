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
//  Implementation of advapi32.dll's event logging
//

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The event log. The VM has none to keep events in, so reports are checked and then
    // dropped, as if the log took them. Only the local computer's log exists: a server
    // name fails with RPC_S_SERVER_UNAVAILABLE.
    //
    // Event source handles live in the handle table but aren't kernel handles: only
    // DeregisterEventSource closes them.
    public partial class WindowsMethods {
        private const uint RPC_S_SERVER_UNAVAILABLE = 1722;

        /// <summary>
        /// The longest event source name read.
        /// </summary>
        private const int MaxEventSourceNameChars = 256;

        // ReportEvent's types.
        private const uint EVENTLOG_SUCCESS = 0x0000;
        private const uint EVENTLOG_ERROR_TYPE = 0x0001;
        private const uint EVENTLOG_WARNING_TYPE = 0x0002;
        private const uint EVENTLOG_INFORMATION_TYPE = 0x0004;
        private const uint EVENTLOG_AUDIT_SUCCESS = 0x0008;
        private const uint EVENTLOG_AUDIT_FAILURE = 0x0010;

        /// <summary>
        /// Opens an event source for ReportEventW.
        /// </summary>
        /// <param name="lpUNCServerName">NULL or an empty string for the local computer; another computer can't be reached.</param>
        /// <param name="lpSourceName">The source's name.</param>
        /// <returns>
        /// The handle, or NULL with the last error set: ERROR_INVALID_PARAMETER without a
        /// name, ERROR_NOACCESS if a name isn't readable, RPC_S_SERVER_UNAVAILABLE for
        /// another computer, ERROR_TOO_MANY_OPEN_FILES if the handle table is full.
        /// </returns>
        public ulong RegisterEventSourceW(ulong lpUNCServerName, ulong lpSourceName) {
            if (lpUNCServerName != 0) {
                GuestStringStatus serverStatus = memory.TryReadWideString(lpUNCServerName, MaxPathChars, out string? server);

                if (serverStatus != GuestStringStatus.Ok) {
                    SetLastError(GetStringReadError(serverStatus));
                    return 0;
                }

                if (server!.Length != 0) {
                    SetLastError(RPC_S_SERVER_UNAVAILABLE);
                    return 0;
                }
            }

            if (lpSourceName == 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return 0;
            }

            GuestStringStatus status = memory.TryReadWideString(lpSourceName, MaxEventSourceNameChars, out string? sourceName);

            if (status != GuestStringStatus.Ok) {
                SetLastError(status == GuestStringStatus.TooLong ? ERROR_INVALID_PARAMETER : ERROR_NOACCESS);
                return 0;
            }

            if (!handles.TryAdd(new EventSourceObject(sourceName!), HandleAccess.Write, out ulong handle)) {
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return 0;
            }

            return handle;
        }

        /// <summary>
        /// Writes an event to the log. The VM has no log, so it's dropped.
        /// </summary>
        /// <param name="hEventLog">The event source.</param>
        /// <param name="wType">EVENTLOG_SUCCESS, EVENTLOG_ERROR_TYPE, EVENTLOG_WARNING_TYPE, EVENTLOG_INFORMATION_TYPE, EVENTLOG_AUDIT_SUCCESS or EVENTLOG_AUDIT_FAILURE.</param>
        /// <param name="wCategory">The source's category.</param>
        /// <param name="dwEventID">The event's message ID.</param>
        /// <param name="lpUserSid">The user's SID, or NULL.</param>
        /// <param name="wNumStrings">How many strings <paramref name="lpStrings"/> has.</param>
        /// <param name="dwDataSize">How many bytes of binary data there are.</param>
        /// <param name="lpStrings">The strings to put in the message, or NULL if there are none.</param>
        /// <param name="lpRawData">The binary data, or NULL if there's none.</param>
        /// <returns>Whether it worked; otherwise ERROR_INVALID_HANDLE, or ERROR_INVALID_PARAMETER for a bad type or a missing array.</returns>
        public bool ReportEventW(ulong hEventLog, uint wType, uint wCategory, uint dwEventID, ulong lpUserSid, uint wNumStrings, uint dwDataSize, ulong lpStrings, ulong lpRawData) {
            if (!handles.TryGet(hEventLog, out EventSourceObject? _)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            switch (wType & 0xFFFF) {
                case EVENTLOG_SUCCESS:
                case EVENTLOG_ERROR_TYPE:
                case EVENTLOG_WARNING_TYPE:
                case EVENTLOG_INFORMATION_TYPE:
                case EVENTLOG_AUDIT_SUCCESS:
                case EVENTLOG_AUDIT_FAILURE:
                    break;
                default:
                    SetLastError(ERROR_INVALID_PARAMETER);
                    return false;
            }

            if (((wNumStrings & 0xFFFF) != 0 && lpStrings == 0) || (dwDataSize != 0 && lpRawData == 0)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Closes an event source.
        /// </summary>
        /// <param name="hEventLog">The event source.</param>
        /// <returns>Whether it was one; otherwise ERROR_INVALID_HANDLE.</returns>
        public bool DeregisterEventSource(ulong hEventLog) {
            if (!handles.TryGet(hEventLog, out EventSourceObject? _) || !handles.TryClose(hEventLog)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// An event source that RegisterEventSourceW opened.
    /// </summary>
    internal sealed class EventSourceObject : KernelObject {
        public EventSourceObject(string sourceName) {
            SourceName = sourceName;
        }

        /// <summary>
        /// The source's name.
        /// </summary>
        public string SourceName { get; }
    }
}
