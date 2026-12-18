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
using RuntimeSpy.ProjectSystem.Core.Utils;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using VSLangProj;

namespace RuntimeSpy.ProjectSystem.Core {
    public class ProjectImportsEvents : ImportsEvents {
        public event _dispImportsEvents_ImportAddedEventHandler? ImportAdded;
        public event _dispImportsEvents_ImportRemovedEventHandler? ImportRemoved;

        internal void FireAdded(string added) {
            ImportAdded?.Invoke(added);
        }

        internal void FireRemoved(string removed) {
            ImportRemoved?.Invoke(removed);
        }
    }

    /// <summary>
    /// Implements all imports used by the project.  See <see cref="Imports"/>.
    /// </summary>
    public class ProjectImports : Imports {
        readonly UniqueList<string> allImports = new();
        readonly EnvDTE.Project vsProject;
        readonly ProjectImportsEvents pie = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="ProjectImports"/> class.
        /// </summary>
        /// <param name="vsProject"></param>
        public ProjectImports(EnvDTE.Project vsProject) {
            this.vsProject = vsProject;
        }

        /// <summary>
        /// The imports events.
        /// </summary>
        public ProjectImportsEvents ImportsEvents => pie;

        /// <summary>
        /// Gets an import with index.
        /// </summary>
        /// <param name="lIndex">Import index</param>
        /// <returns>The import by index</returns>
        public string Item(int lIndex) => allImports[lIndex];

        /// <summary>
        /// Adds a new import.  If it already exists, the import won't add (nothing will happen).
        /// </summary>
        /// <param name="bstrImport">The import to add</param>
        public void Add(string bstrImport) {
            if (allImports.Add(bstrImport)) {
                pie.FireAdded(bstrImport);
            }
        }

        /// <summary>
        /// Removes the import by boxed index.
        /// </summary>
        /// <param name="index">Index of import to remove</param>
        public void Remove(object index) {
            string? toRemove = allImports.ElementAtOrDefault((int)index);
            if (toRemove is not null && allImports.RemoveAt((int)index)) {
                pie.FireRemoved(toRemove);
            }
        }

        /// <summary>
        /// Returns enumerator over all imports added so far.
        /// </summary>
        /// <returns>The enumerator.</returns>
        public IEnumerator GetEnumerator() => allImports.GetEnumerator();

        /// <summary>
        /// The DTE.  Returns DTE of the project that was passed in the constructor.
        /// </summary>
        public DTE DTE => vsProject.DTE;

        /// <summary>
        /// Returns project that was passed in the constructor. (Boxed)
        /// </summary>
        public object Parent => vsProject;

        /// <summary>
        /// Returns project that was passed in the constructor.
        /// </summary>
        public EnvDTE.Project ContainingProject => vsProject;

        /// <summary>
        /// Count of all imports added so far.
        /// </summary>
        public int Count => allImports.Count;
    }
}
