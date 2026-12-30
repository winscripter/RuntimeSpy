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

using RuntimeSpy.DecompilerProjects.Managed;
using RuntimeSpy.DecompilerProjects.Managed.Decompilation;
using RuntimeSpy.ProjectSystem.Core.Tests.AsmTreeSamples;
using RuntimeSpy.VirtualMachine;
using Xunit;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class AssemblyTreeTests {
        const string DLL = "/C/Apps/Sample.dll";

        readonly VMDisk disk = new();
        readonly RecordingUi ui = new();
        readonly SolutionWorkspace workspace;
        readonly HierarchySolutionView view;

        public AssemblyTreeTests() {
            workspace = new SolutionWorkspace(disk, ui);
            view = new HierarchySolutionView(workspace.Solution);
            disk.FileSystem.CreateDirectory("/C/Apps");
        }

        SolutionHierarchyItem FileItem => Child((SolutionHierarchyItem)view.VisibleItems.Single().Children.Single(), "Assemblies", "Sample.dll");

        // Expands each item on the way, as clicking the arrows does. The view is asked again each time, as the UI does.
        SolutionHierarchyItem Expand(params string[] path) {
            FileItem.Expand();
            for (int i = 1; i <= path.Length; i++) {
                Child(Root, path[..i]).Expand();
            }
            return Child(Root, path);
        }

        SolutionHierarchyItem Root => (SolutionHierarchyItem)FileItem.Children.Single();

        static SolutionHierarchyItem Child(SolutionHierarchyItem item, params string[] path) {
            return path.Aggregate(item, (current, name) => (SolutionHierarchyItem)current.Children.Single(x => x.Name == name));
        }

        async Task AddSampleAsync(byte[] content) {
            NewProjectTemplateCatalog templates = new();
            ManagedDecompiler.Register(workspace, templates, ui, new TestDecompiler().Service);
            await templates.Search("Managed Decompilation").Single().CreateAsync(workspace, "/C/repos", "Demo");
            disk.FileSystem.WriteAllBytes(DLL, content);
            ((ManagedDecompilerProject)workspace.Solution.ProjectNodes.Single().ExternalObject!).AddAssembly(DLL);
        }

        static byte[] ThisAssembly => File.ReadAllBytes(typeof(Shapes<>).Assembly.Location);

        [Fact]
        public async Task EachLevel_IsCreatedWhenItIsExpanded() {
            await AddSampleAsync(ThisAssembly);
            Assert.True(FileItem.IsExpandable);
            Assert.Empty(FileItem.Children);

            FileItem.Expand();
            Assert.Equal("RuntimeSpy.ProjectSystem.Core.Tests.dll (.NET 10)", Root.Name);
            Assert.Contains("asmtree-module", Root.Classes);
            SolutionHierarchyItem samples = Child(Root, typeof(Shapes<>).Namespace!);
            Assert.Contains("asmtree-namespace", samples.Classes);
            Assert.Contains("asmtree-public", samples.Classes);
            Assert.Contains("asmtree-internal", Child(Root, "InternalOnlySamples").Classes);
            Assert.True(samples.IsExpandable);
            Assert.All(Root.Children, x => Assert.Empty(x.Children));

            samples = Expand(typeof(Shapes<>).Namespace!);
            Assert.Equal(new[] { "Color", "Handler", "IShape", "Point", "Shapes<T>" }, samples.Children.Select(x => x.Name));
            Assert.All(samples.Children, x => Assert.Empty(x.Children));

            // Collapsing keeps the children, and expanding again does not add them twice.
            samples.Collapse();
            Assert.Equal(5, Expand(typeof(Shapes<>).Namespace!).Children.Count);
        }

        [Fact]
        public async Task TypesAndMembers_HaveClassesForTheirKindAndAccessibility() {
            await AddSampleAsync(ThisAssembly);
            SolutionHierarchyItem samples = Expand(typeof(Shapes<>).Namespace!);
            AssertItems(samples,
                "Color: enum public",
                "Handler: delegate internal",
                "IShape: interface internal",
                "Point: struct public",
                "Shapes<T>: class public");

            AssertItems(Expand(typeof(Shapes<>).Namespace!, "Shapes<T>"),
                "Nested<U>: class private-protected",
                "count : int: field private",
                "MAX : long: constant internal",
                "Item[int] : T: property public",
                "Size : int?: property protected",
                "Changed : EventHandler<string>: event protected-internal",
                "Shapes(string): constructor public",
                "Convert<U>(List<T>, ref U[]) : U: method public",
                "Reset() : void: method private");

            AssertItems(Expand(typeof(Shapes<>).Namespace!, "Color"),
                "Red: enum-member public",
                "Green: enum-member public",
                "Blue: enum-member public");
        }

        [Fact]
        public async Task AFileThatIsNotAnAssembly_ShowsTheError_AndIsReadAgainNextTime() {
            await AddSampleAsync(ThisAssembly);
            disk.FileSystem.WriteAllBytes(DLL, new byte[] { 1, 2, 3 });     // broken after it was added
            FileItem.Expand();
            Assert.StartsWith("Could not load: ", FileItem.Children.Single().Name);

            FileItem.Collapse();
            Assert.Empty(FileItem.Children);
            disk.FileSystem.WriteAllBytes(DLL, ThisAssembly);
            FileItem.Expand();
            Assert.StartsWith("RuntimeSpy.ProjectSystem.Core.Tests", FileItem.Children.Single().Name);
        }

        [Fact]
        public async Task Search_DoesNotLoadAnything() {
            await AddSampleAsync(ThisAssembly);
            view.Search("Sample");
            Assert.True(FileItem.IsExpandable);
            Assert.Empty(FileItem.Children);
        }

        [Theory]
        [InlineData(".NETFramework,Version=v4.7.2", ".NET Framework 4.7.2", "net472")]
        [InlineData(".NETFramework,Version=v4.8", ".NET Framework 4.8", "net48")]
        [InlineData(".NETFramework,Version=v3.5,Profile=Client", ".NET Framework 3.5 Client Profile", "net35cp")]
        [InlineData(".NETStandard,Version=v2.1", ".NET Standard 2.1", "netstandard2.1")]
        [InlineData(".NETCoreApp,Version=v3.1", ".NET Core 3.1", "netcoreapp3.1")]
        [InlineData(".NETCoreApp,Version=v5.0", ".NET 5", "net5.0")]
        [InlineData("nonsense", "nonsense", "nonsense")]
        public void TargetFrameworks_AreFormatted(string id, string full, string shortened) {
            Assert.Equal(full, AsmTree.FormatTargetFramework(id, AssemblyNameFormat.Full));
            Assert.Equal(shortened, AsmTree.FormatTargetFramework(id, AssemblyNameFormat.Shortened));
        }

        static void AssertItems(SolutionHierarchyItem parent, params string[] expected) {
            Assert.Equal(expected, parent.Children.Select(x => $"{x.Name}: {string.Join(" ", x.Classes.Select(c => c.Replace("asmtree-", "")))}"));
        }
    }
}

namespace RuntimeSpy.ProjectSystem.Core.Tests.AsmTreeSamples {
#pragma warning disable CS0067, CS0169, IDE0051 // never used: these are here to be looked at
    public enum Color {
        Red,
        Green,
        Blue
    }

    public struct Point {
    }

    interface IShape {
    }

    delegate void Handler();

    public class Shapes<T> {
        internal const long MAX = 5;
        int count;

        public Shapes(string name) {
        }

        public T this[int index] => default!;
        protected int? Size { private get => null; set { } }
        protected internal event EventHandler<string> Changed { add { } remove { } }

        public U Convert<U>(List<T> from, ref U[] to) => default!;
        void Reset() {
        }

        private protected class Nested<U> {
        }
    }
#pragma warning restore CS0067, CS0169, IDE0051
}

namespace InternalOnlySamples {
    class Hidden {
        public class Nested {      // does not make the namespace public
        }
    }
}
