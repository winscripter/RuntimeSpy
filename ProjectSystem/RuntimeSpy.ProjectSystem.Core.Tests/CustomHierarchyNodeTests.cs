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
using RuntimeSpy.VirtualMachine;
using Xunit;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class CustomHierarchyNodeTests {
        readonly RecordingUi ui = new();
        readonly Solution solution;
        readonly HierarchySolutionView view;
        readonly AssemblyProject project;

        public CustomHierarchyNodeTests() {
            VMDisk disk = new();
            IFileSystem fileSystem = disk.FileSystem;
            fileSystem.CreateDirectory("/C/s/App/Zoo");
            fileSystem.WriteAllText("/C/s/App/App.csproj", ProjectFixture.SdkProject);
            fileSystem.WriteAllText("/C/s/App/a.txt", "");
            fileSystem.WriteAllText("/C/s/App/Zoo/b.txt", "");
            Factory factory = new(fileSystem, ui);
            SolutionWorkspace workspace = new(disk, ui, new ProjectFactoryCatalog(new[] {
                new Lazy<IVsProjectFactory, ProjectFactoryMetadata>(() => factory, new ProjectFactoryMetadata(Guid.Parse(ProjectGuids.CSharpSdkBased), "csproj"))
            }));
            solution = workspace.Solution;
            view = new HierarchySolutionView(solution);
            workspace.CreateBlankSolution("/C/s", "S");
            solution.AddFromFile("/C/s/App/App.csproj");
            project = factory.Created!;
        }

        SolutionHierarchyItem ProjectItem => (SolutionHierarchyItem)view.VisibleItems.Single().Children.Single();
        string[] Names => ProjectItem.Children.Select(x => x.Name).ToArray();

        [Fact]
        public void CustomNodes_ShowTheirCaptionIconAndChildren_BeforeFoldersAndFiles() {
            Assert.Equal(new[] { "z.dll (1.0)", "a.dll", "Zoo", "a.txt" }, Names);
            HierarchyItem assembly = ProjectItem.Children[0];
            Assert.Equal("icon:z", assembly.Icon);
            Assert.Equal("System", assembly.Children.Single().Name);
            Assert.False(assembly.IsRenameable);
        }

        [Fact]
        public void ChangingAProjectsNodes_RefreshesTheView() {
            Assert.Equal(4, Names.Length);      // draws the project once, as the window does
            CustomHierarchyNode node = new("late");

            project.Hierarchy.AddItem(project.HierarchyNode, node);
            Assert.Contains("late", Names);
            node.Caption = "later";
            node.Icon = "icon:late";
            Assert.Equal("icon:late", ProjectItem.Children.Single(x => x.Name == "later").Icon);

            // Draw on every change, as the UI does, to catch the item being drawn while it is removed.
            view.PropertyChanged += (sender, e) => _ = view.VisibleItems;
            project.Hierarchy.RemoveItem(node);
            Assert.DoesNotContain("later", Names);
            project.Hierarchy.AddItems(project.HierarchyNode, new[] { node });
            Assert.Contains("later", Names);
        }

        sealed class AssemblyProject : MSBuildProject {
            public AssemblyProject(UPath projectFile, IFileSystem fileSystem, IProjectSystemUtilityService ui) : base(projectFile, fileSystem, ui) {
            }

            public override string Kind => ProjectGuids.CSharpSdkBased;

            protected override void OnHierarchyBuilt() {
                Hierarchy.AddItem(HierarchyNode, new CustomHierarchyNode("a.dll") { SortPriority = 1 });
                CustomHierarchyNode first = Hierarchy.AddItem(HierarchyNode, new CustomHierarchyNode("z.dll", "icon:z") { Caption = "z.dll (1.0)" });
                Hierarchy.AddItem(first, new CustomHierarchyNode("System"));
            }
        }

        sealed class Factory : VSProjectFactory {
            readonly IProjectSystemUtilityService ui;

            public Factory(IFileSystem fileSystem, IProjectSystemUtilityService ui) : base(fileSystem, "csproj") => this.ui = ui;

            public AssemblyProject? Created { get; private set; }

            protected override object OpenProject(UPath projectFile, string projectName, uint createFlags) {
                Created = new AssemblyProject(projectFile, FileSystem, ui);
                Created.Load();
                return Created;
            }
        }
    }
}
