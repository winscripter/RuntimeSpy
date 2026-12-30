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
using System.Reflection.Metadata;
using Zio;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// The group the assemblies of the project are in.
    /// </summary>
    sealed class AssembliesNode : CustomHierarchyNode {
        readonly Action browse;
        readonly Action<IReadOnlyList<UPath>> add;
        readonly Action<IReadOnlyList<DroppedFile>> copy;

        /// <param name="browse">Lets the user pick an assembly.</param>
        /// <param name="add">Adds assemblies that are on the VM disk.</param>
        /// <param name="copy">Copies assemblies to the project, and adds them.</param>
        public AssembliesNode(Action browse, Action<IReadOnlyList<UPath>> add, Action<IReadOnlyList<DroppedFile>> copy) : base("Assemblies", KnownImages.Assembly.GetWebDataUri()) {
            this.browse = browse;
            this.add = add;
            this.copy = copy;
        }

        public override bool AcceptsFiles => true;

        public override Task DropAsync(IReadOnlyList<UPath> paths) {
            add(paths);
            return Task.CompletedTask;
        }

        public override Task DropAsync(IReadOnlyList<DroppedFile> files) {
            copy(files);
            return Task.CompletedTask;
        }

        public override IEnumerable<HierarchyNodeCommand> GetCommands() {
            yield return new HierarchyNodeCommand("Add Assembly...", () => {
                browse();
                return Task.CompletedTask;
            });
        }
    }

    /// <summary>
    /// An assembly file of the project. The file is read when the item is first expanded.
    /// </summary>
    sealed class AssemblyNode : LazyHierarchyNode {
        readonly UPath path;
        readonly IFileSystem fileSystem;
        readonly DecompileAction decompile;
        readonly AnalyzeAction analyze;
        readonly Func<Task> viewMissing;
        readonly Action<AssemblyNode> remove;

        public AssemblyNode(UPath path, IFileSystem fileSystem, DecompileAction decompile, AnalyzeAction analyze, Func<Task> viewMissing, Action<AssemblyNode> remove)
            : base(path.GetName(), AsmIcons.Assembly) {
            this.path = path;
            this.fileSystem = fileSystem;
            this.decompile = decompile;
            this.analyze = analyze;
            this.viewMissing = viewMissing;
            this.remove = remove;
            Classes.Add(AsmClasses.ASSEMBLY);
        }

        protected override IEnumerable<VSHierarchyNode> CreateChildren() {
            // Expanded, so that one click on the file shows its namespaces.
            yield return new AsmTree(new AsmSource(AsmTree.ReadMetadata(fileSystem, path), decompile, analyze)) { IsExpanded = true };
        }

        // A click shows the attributes of the assembly, as in ILSpy.
        public override bool CanOpen => true;
        public override bool OpensOnClick => true;
        public override Task OpenAsync() => decompile(EntityHandle.AssemblyDefinition, Name, DecompilationLanguage.CSharp, newTab: false);

        public override IEnumerable<HierarchyNodeCommand> GetCommands() {    // right-click
            foreach (HierarchyNodeCommand command in AsmSource.GetCommands(decompile, EntityHandle.AssemblyDefinition, Name)) {
                yield return command;
            }
            yield return new HierarchyNodeCommand("View missing assemblies", viewMissing);
            yield return new HierarchyNodeCommand("Remove", () => {
                remove(this);
                return Task.CompletedTask;
            });
        }
    }
}
