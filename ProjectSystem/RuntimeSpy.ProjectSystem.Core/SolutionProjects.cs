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
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   The <see cref="Projects"/> collection of a solution: its top-level projects and solution folders,
    ///   in the order of Solution Explorer. Projects inside solution folders are reached through the
    ///   ProjectItems of the folder, as in Visual Studio.
    /// </para>
    /// </summary>
    sealed class SolutionProjects : Projects {
        readonly Solution solution;
        DTEPropertyCollection? properties;

        public SolutionProjects(Solution solution) => this.solution = solution;

        IEnumerable<EnvDTE.Project> TopLevel => solution.VSHierarchy.Root.Children
            .Select(x => x.ExternalObject)
            .OfType<EnvDTE.Project>();

        /// <summary>
        /// Gets a project by its 1-based index, its unique name or its name.
        /// </summary>
        /// <param name="index">An int, or a string compared without case.</param>
        /// <returns>The project.</returns>
        /// <exception cref="ArgumentException">No project matches <paramref name="index"/>.</exception>
        public EnvDTE.Project Item(object index) {
            switch (index) {
                case int i: {
                    EnvDTE.Project[] projects = TopLevel.ToArray();
                    if (i >= 1 && i <= projects.Length) {
                        return projects[i - 1];
                    }
                    break;
                }
                case string name: {
                    EnvDTE.Project? found = TopLevel.FirstOrDefault(x => string.Equals(x.UniqueName, name, StringComparison.OrdinalIgnoreCase))
                        ?? TopLevel.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                    if (found is not null) {
                        return found;
                    }
                    break;
                }
            }
            throw new ArgumentException($"The solution has no project '{index}'", nameof(index));
        }

        public IEnumerator GetEnumerator() => TopLevel.ToList().GetEnumerator();

        public DTE Parent => solution.DTE;
        public int Count => TopLevel.Count();
        public DTE DTE => solution.DTE;
        public EnvDTE.Properties Properties => properties ??= new DTEPropertyCollection(solution.DTE, this);
        public string Kind => Constants.vsProjectsKindSolution;
    }
}
