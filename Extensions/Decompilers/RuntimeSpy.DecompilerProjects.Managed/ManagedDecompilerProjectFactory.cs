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


using RuntimeSpy.DecompilerProjects.Managed.Decompilation;
using RuntimeSpy.ProjectSystem.Core;
using Zio;

namespace RuntimeSpy.DecompilerProjects.Managed {
    /// <summary>
    /// Opens managed decompiler projects for the solution.
    /// </summary>
    sealed class ManagedDecompilerProjectFactory : VSProjectFactory {
        readonly IProjectSystemUtilityService utilityService;
        readonly DecompilerService decompiler;

        public ManagedDecompilerProjectFactory(IFileSystem fileSystem, IProjectSystemUtilityService utilityService, DecompilerService decompiler)
            : base(fileSystem, ManagedDecompilerProject.FileExtension) {
            this.utilityService = utilityService;
            this.decompiler = decompiler;
        }

        protected override object OpenProject(UPath projectFile, string projectName, uint createFlags) {
            ManagedDecompilerProject project = new(projectFile, FileSystem, utilityService, decompiler);
            project.Load();
            return project;
        }
    }

    /// <summary>
    /// Adds the managed decompiler to the IDE.
    /// </summary>
    public static class ManagedDecompiler {
        /// <summary>
        /// Registers the project type and its entry in the "Create a new project" list.
        /// </summary>
        /// <param name="workspace">The workspace whose solutions can hold the projects.</param>
        /// <param name="templates">The "Create a new project" list.</param>
        /// <param name="utilityService">The windows the projects need from the IDE.</param>
        /// <param name="decompiler">Decompiles types and members in document tabs.</param>
        public static void Register(SolutionWorkspace workspace, NewProjectTemplateCatalog templates, IProjectSystemUtilityService utilityService, DecompilerService decompiler) {
            workspace.Solution.ProjectFactories.Register(
                new ManagedDecompilerProjectFactory(workspace.FileSystem, utilityService, decompiler),
                new ProjectFactoryMetadata(Guid.Parse(Guids.PROJECT_GUID), ManagedDecompilerProject.FileExtension));
            templates.Register(new ManagedDecompilerTemplate());
        }
    }
}
