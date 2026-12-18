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
using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.ProjectSystem.Core {
    class VSProjectFactory : IVsProjectFactory, IVsProjectFactory2, IVsProjectFactory3 {
        public int CanCreateProject(string pszFilename, uint grfCreateFlags, out int pfCanCreate) => throw new NotImplementedException();
        public int CreateProject(string pszFilename, string pszLocation, string pszName, uint grfCreateFlags, ref Guid iidProject, out nint ppvProject, out int pfCanceled) => throw new NotImplementedException();
        public int SetSite(Microsoft.VisualStudio.OLE.Interop.IServiceProvider psp) => throw new NotImplementedException();
        public int Close() => throw new NotImplementedException();
        public int GetAsynchOpenProjectType(out uint pType) => throw new NotImplementedException();
        public bool TryGetPreferredSolutionBaseName(string projectMoniker, [NotNullWhen(true)] out string? preferredSolutionBaseName) => throw new NotImplementedException();
        public bool TryGetProjectName(string projectMoniker, [NotNullWhen(true)] out string? projectName) => throw new NotImplementedException();
    }
}
