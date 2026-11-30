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

using RuntimeSpy.Automation;
using RuntimeSpy.Contracts.Application.Extensibility;
using System.ComponentModel;

namespace RuntimeSpy.VisualStudio.Shell.ActivityLog {
    /// <summary>
    /// Where to provide activity log messages.
    /// </summary>
    public enum ActivityLogDestination {
        /// <summary>
        /// Standard output.
        /// </summary>
        ConsoleOut,

        /// <summary>
        /// Standard error.
        /// </summary>
        ConsoleErr,

        /// <summary>
        /// User text file in VM.
        /// </summary>
        VM,

        /// <summary>
        /// Global text file in VM.
        /// </summary>
        VMGlobal,

        /// <summary>
        /// Disable activity log.
        /// </summary>
        None,

        /// <summary>
        /// Custom activity log file path.
        /// </summary>
        VMCustom
    }

    /// <summary>
    /// Settings for activity log.
    /// </summary>
    [SettingsVSIncompatible]
    [CustomLanguage(typeof(SettingsLanguageProvider))]
    public class ActivityLogSettings {
        [Category("Environment_General_ActivityLog")]
        [DisplayName("ActivityLog_Type")]
        [Description("ActivityLog_Type_Description")]
        [DefaultValue(ActivityLogDestination.VM)]
        public ActivityLogDestination Type { get; set; } = ActivityLogDestination.VM;

        [Category("Environment_General_ActivityLog")]
        [DisplayName("ActivityLog_Path")]
        [Description("ActivityLog_Path_Description")]
        [DefaultValue("C:\\ProgramData\\RuntimeSpy\\ActivityLog\\ActivityLog.txt")]
        public string CustomPath { get; set; } = "C:\\ProgramData\\RuntimeSpy\\ActivityLog\\ActivityLog.txt";
    }
}
