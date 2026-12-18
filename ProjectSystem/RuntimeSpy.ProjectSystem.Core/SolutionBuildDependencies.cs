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
    ///   The build dependencies of the solution (Project Dependencies in Visual Studio): one
    ///   <see cref="BuildDependency"/> per project. They are the ProjectDependencies of the solution file,
    ///   so changes are saved with the solution.
    /// </para>
    /// </summary>
    sealed class SolutionBuildDependencies : BuildDependencies {
        readonly SolutionBuild build;
        readonly Solution solution;

        public SolutionBuildDependencies(SolutionBuild build, Solution solution) {
            this.build = build;
            this.solution = solution;
        }

        IEnumerable<SolutionItemNode> Projects => solution.ProjectNodes.Where(x => !x.IsVirtualProject && x.Model is not null);

        internal SolutionItemNode FindProject(string uniqueName) {
            return Projects.FirstOrDefault(x => string.Equals(solution.GetUniqueNameOf(x), uniqueName, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"The solution has no project '{uniqueName}'", nameof(uniqueName));
        }

        /// <summary>
        /// Gets the dependencies of a project.
        /// </summary>
        /// <param name="index">A 1-based index, a project unique name, or an EnvDTE.Project.</param>
        /// <returns>The dependencies of the project.</returns>
        /// <exception cref="ArgumentException">No project matches <paramref name="index"/>.</exception>
        public EnvDTE.BuildDependency Item(object index) {
            SolutionItemNode node = index switch {
                int i when i >= 1 && i <= Projects.Count() => Projects.ElementAt(i - 1),
                string uniqueName => FindProject(uniqueName),
                EnvDTE.Project project => solution.FindProjectNode(project) ?? throw new ArgumentException("The project is not part of this solution", nameof(index)),
                _ => throw new ArgumentException($"There is no project '{index}'", nameof(index)),
            };
            return new ProjectBuildDependency(this, build, solution, node);
        }

        public IEnumerator GetEnumerator() => Projects.Select(x => (EnvDTE.BuildDependency)new ProjectBuildDependency(this, build, solution, x)).ToList().GetEnumerator();

        public DTE DTE => solution.DTE;
        public EnvDTE.SolutionBuild Parent => build;
        public int Count => Projects.Count();

        /// <summary>
        /// The projects one project depends on.
        /// </summary>
        sealed class ProjectBuildDependency : EnvDTE.BuildDependency {
            readonly SolutionBuildDependencies collection;
            readonly SolutionBuild build;
            readonly Solution solution;
            readonly SolutionItemNode node;

            public ProjectBuildDependency(SolutionBuildDependencies collection, SolutionBuild build, Solution solution, SolutionItemNode node) {
                this.collection = collection;
                this.build = build;
                this.solution = solution;
                this.node = node;
            }

            public DTE DTE => solution.DTE;
            public EnvDTE.BuildDependencies Collection => collection;

            /// <summary>
            /// The project, or null if its factory gave it no automation object.
            /// </summary>
            public EnvDTE.Project Project => (node.ExternalObject as EnvDTE.Project)!;

            /// <summary>
            /// The unique names of the projects this one depends on.
            /// </summary>
            public object RequiredProjects => build.GetDirectDependencies(node).Select(x => (object)solution.GetUniqueNameOf(x)).ToArray();

            public void AddProject(string ProjectUniqueName) => build.AddDependency(node, collection.FindProject(ProjectUniqueName));

            public void RemoveProject(string ProjectUniqueName) => build.RemoveDependency(node, collection.FindProject(ProjectUniqueName));

            public void RemoveAllProjects() {
                foreach (SolutionItemNode dependency in build.GetDirectDependencies(node).ToArray()) {
                    build.RemoveDependency(node, dependency);
                }
            }
        }
    }
}
