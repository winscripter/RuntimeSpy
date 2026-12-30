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

using RuntimeSpy.ImageCatalog;
using RuntimeSpy.ProjectSystem.Core;
using Zio;

namespace RuntimeSpy.DecompilerProjects.Managed {
    class ManagedDecompilerTemplate : NewProjectTemplate {
        public override string Name => "Managed Decompilation";
        public override string Description => "Decompile .NET assemblies and gradually inspect logic, insert comments, and assign names.";
        public override string Icon => KnownImages.Assembly.GetWebDataUri();
        public override string DefaultName => "ManagedDecomp";

        public override async Task CreateAsync(SolutionWorkspace workspace, UPath location, string name) {
            workspace.CreateBlankSolution(location, name);

            // As in Visual Studio: the solution folder holds a folder for the project.
            IFileSystem fileSystem = workspace.FileSystem;
            UPath folder = workspace.Solution.SolutionDirectoryPath / name;
            UPath file = folder / (name + "." + ManagedDecompilerProject.FileExtension);
            fileSystem.CreateDirectory(folder);
            ManagedDecompilerProjectModel model = new();
            if (fileSystem.FileExists(ReferenceAssemblies.SystemRuntime)) {
                model.Assemblies.Add(ReferenceAssemblies.SystemRuntime.FullName);
            }
            ManagedDecompilerProjectFile.Write(fileSystem, file, model);

            workspace.Solution.AddFromFile(file.FullName);
            await workspace.SaveAsync();
        }
    }
}
