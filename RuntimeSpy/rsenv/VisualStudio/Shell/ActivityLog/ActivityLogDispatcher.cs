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

using Microsoft.VisualStudio.Shell.Interop;
using System.Text;

namespace RuntimeSpy.VisualStudio.Shell.ActivityLog {
    /// <summary>
    /// Formats every activity log message as a string, then delegates the logging process to an interface.
    /// </summary>
    class ActivityLogDispatcher : ActivityLogBase {
        readonly IActivityLogTextReceiver receiver;

        public ActivityLogDispatcher(IActivityLogTextReceiver receiver) => this.receiver = receiver;

        protected override int Log(ActivityLogMessage msg) {
            StringBuilder formattedConsoleString = new();
            switch (msg.EntryType) {
                case __ACTIVITYLOG_ENTRYTYPE.ALE_ERROR:
                    formattedConsoleString.Append("[ERROR ");
                    break;
                case __ACTIVITYLOG_ENTRYTYPE.ALE_WARNING:
                    formattedConsoleString.Append("[WARNING ");
                    break;
                case __ACTIVITYLOG_ENTRYTYPE.ALE_INFORMATION:
                    formattedConsoleString.Append("[INFO ");
                    break;
                default:
                    formattedConsoleString.Append('[');
                    break;
            }
            if (msg.ContainsHRESULT) {
                formattedConsoleString.Append("HRESULT=");
                formattedConsoleString.Append(msg.HRESULT);
                formattedConsoleString.Append(' ');
            }
            if (msg.ContainsGUID) {
                formattedConsoleString.Append("GUID=");
                formattedConsoleString.Append(msg.GUID);
                formattedConsoleString.Append(' ');
            }
            if (msg.ContainsPath) {
                formattedConsoleString.Append("Path=");
                formattedConsoleString.Append(msg.Path);
                formattedConsoleString.Append(' ');
            }
            formattedConsoleString.Append("From=");
            formattedConsoleString.Append(msg.Source);
            formattedConsoleString.Append(']');
            formattedConsoleString.Append(' ');
            formattedConsoleString.Append(msg.Description);
            receiver.WriteLine(formattedConsoleString.ToString());
            return 0;
        }
    }
}
