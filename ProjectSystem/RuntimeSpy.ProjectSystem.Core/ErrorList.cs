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

using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;

namespace RuntimeSpy.ProjectSystem.Core {
    public class Error : IVsErrorItem, IVsErrorItem2, ErrorItem {
        readonly IVsHierarchy? hierarchy;
        readonly uint category;
        readonly string? helpLink;
        readonly ErrorItems collection;
        readonly string? file;
        readonly string description;
        readonly int line;
        readonly int column;
        readonly string? project;
        readonly vsBuildErrorLevel errorLevel;

        public Error(IVsHierarchy? hierarchy, uint category, string? helpLink, ErrorItems collection, string? file, string description, int line, int column, string? project, vsBuildErrorLevel errorLevel) {
            this.hierarchy = hierarchy;
            this.category = category;
            this.helpLink = helpLink;
            this.collection = collection;
            this.file = file;
            this.description = description;
            this.line = line;
            this.column = column;
            this.project = project;
            this.errorLevel = errorLevel;
        }

        public int GetHierarchy(out IVsHierarchy ppProject) {
            if (hierarchy is null) {
                ppProject = null!;
                return HResult.S_FALSE;
            }
            ppProject = hierarchy;
            return HResult.S_OK;
        }

        public int GetCategory(out uint pCategory) {
            pCategory = category;
            return HResult.S_OK;
        }

        public int GetCustomIconIndex(out int index) {
            index = 0;
            return HResult.E_NOTIMPL;
        }

        public void Navigate() => throw new NotImplementedException();
        public DTE DTE => collection.DTE;
        public ErrorItems Collection => collection;
        public vsBuildErrorLevel ErrorLevel => errorLevel;
        public string Description => description;
        public string FileName => file ?? string.Empty;
        public int Line => line;
        public int Column => column;
        public string Project => project ?? string.Empty;
    }

    class ErrorList : IVsErrorList {
        public int BringToFront() => throw new NotImplementedException();
        public int ForceShowErrors() => throw new NotImplementedException();
    }
}
