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
using System;

namespace RuntimeSpy.VisualStudio.Shell.ActivityLog {
    sealed class ActivityLogMessage {
        readonly __ACTIVITYLOG_ENTRYTYPE entryType;
        readonly string source;
        readonly string description;
        readonly Guid? guid;
        readonly int? hr;
        readonly string? path;

        public ActivityLogMessage(__ACTIVITYLOG_ENTRYTYPE entryType, string source, string description, Guid? guid, int? hr, string? path) {
            this.entryType = entryType;
            this.source = source;
            this.description = description;
            this.guid = guid;
            this.hr = hr;
            this.path = path;
        }

        public string Source => source;
        public string Description => description;
        public __ACTIVITYLOG_ENTRYTYPE EntryType => entryType;

        public bool ContainsGUID => guid.HasValue;
        public Guid? GUID => guid;
        public bool ContainsHRESULT => hr.HasValue;
        public int? HRESULT => hr;
        public bool ContainsPath => path is not null;
        public string? Path => path;
    }
}
