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

using Microsoft;
using Microsoft.VisualStudio.Shell.Interop;
using System;

namespace RuntimeSpy.VisualStudio.Shell.ActivityLog {
    /// <summary>
    /// Delegates activity logging to the core function with the unified <see cref="ActivityLogMessage"/> class.
    /// </summary>
    abstract class ActivityLogBase : IVsActivityLog {
        protected abstract int Log(ActivityLogMessage msg);

        private static void VerifyParameters(uint actType, string pszSource, string pszDescription) {
            Requires.NotNull(pszSource, nameof(pszSource));
            Requires.NotNull(pszDescription, nameof(pszDescription));
            if (actType != 1 && actType != 2 && actType != 3) {
                // Only 1, 2, and 3 are valid activity log message types
                throw new ArgumentException("The activity log message type is incorrect", nameof(actType));
            }
        }

        private static void VerifyParametersWithPath(uint actType, string pszSource, string pszDescription, string pszPath) {
            VerifyParameters(actType, pszSource, pszDescription);
            Requires.NotNull(pszPath, nameof(pszPath));
        }

        public int LogEntry(uint actType, string pszSource, string pszDescription) {
            VerifyParameters(actType, pszSource, pszDescription);
            ActivityLogMessage message = new(
                (__ACTIVITYLOG_ENTRYTYPE)actType,
                pszSource,
                pszDescription,
                guid: null,
                hr: null,
                path: null);
            return Log(message);
        }

        public int LogEntryGuid(uint actType, string pszSource, string pszDescription, Guid guid) {
            VerifyParameters(actType, pszSource, pszDescription);
            ActivityLogMessage message = new(
                (__ACTIVITYLOG_ENTRYTYPE)actType,
                pszSource,
                pszDescription,
                guid: guid,
                hr: null,
                path: null);
            return Log(message);
        }

        public int LogEntryHr(uint actType, string pszSource, string pszDescription, int hr) {
            VerifyParameters(actType, pszSource, pszDescription);
            ActivityLogMessage message = new(
                (__ACTIVITYLOG_ENTRYTYPE)actType,
                pszSource,
                pszDescription,
                guid: null,
                hr: hr,
                path: null);
            return Log(message);
        }

        public int LogEntryGuidHr(uint actType, string pszSource, string pszDescription, Guid guid, int hr) {
            VerifyParameters(actType, pszSource, pszDescription);
            ActivityLogMessage message = new(
                (__ACTIVITYLOG_ENTRYTYPE)actType,
                pszSource,
                pszDescription,
                guid: guid,
                hr: hr,
                path: null);
            return Log(message);
        }

        public int LogEntryPath(uint actType, string pszSource, string pszDescription, string pszPath) {
            VerifyParametersWithPath(actType, pszSource, pszDescription, pszPath);
            ActivityLogMessage message = new(
                (__ACTIVITYLOG_ENTRYTYPE)actType,
                pszSource,
                pszDescription,
                guid: null,
                hr: null,
                path: pszPath);
            return Log(message);
        }

        public int LogEntryGuidPath(uint actType, string pszSource, string pszDescription, Guid guid, string pszPath) {
            VerifyParametersWithPath(actType, pszSource, pszDescription, pszPath);
            ActivityLogMessage message = new(
                (__ACTIVITYLOG_ENTRYTYPE)actType,
                pszSource,
                pszDescription,
                guid: guid,
                hr: null,
                path: pszPath);
            return Log(message);
        }

        public int LogEntryHrPath(uint actType, string pszSource, string pszDescription, int hr, string pszPath) {
            VerifyParametersWithPath(actType, pszSource, pszDescription, pszPath);
            ActivityLogMessage message = new(
                (__ACTIVITYLOG_ENTRYTYPE)actType,
                pszSource,
                pszDescription,
                guid: null,
                hr: hr,
                path: pszPath);
            return Log(message);
        }

        public int LogEntryGuidHrPath(uint actType, string pszSource, string pszDescription, Guid guid, int hr, string pszPath) {
            VerifyParametersWithPath(actType, pszSource, pszDescription, pszPath);
            ActivityLogMessage message = new(
                (__ACTIVITYLOG_ENTRYTYPE)actType,
                pszSource,
                pszDescription,
                guid: guid,
                hr: hr,
                path: pszPath);
            return Log(message);
        }
    }
}
