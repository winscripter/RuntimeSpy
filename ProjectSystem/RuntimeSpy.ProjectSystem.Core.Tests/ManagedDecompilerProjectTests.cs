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
using RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis;
using RuntimeSpy.VirtualMachine;
using Xunit;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class ManagedDecompilerProjectTests {
        const string SOLUTION = "/C/repos/Demo/Demo.sln";
        const string PROJECT = "/C/repos/Demo/Demo/Demo.rsdecomp";

        readonly VMDisk disk = new();
        readonly RecordingUi ui = new();
        readonly TestDecompiler decompiler = new();
        readonly SolutionWorkspace workspace;
        readonly HierarchySolutionView view;
        readonly NewProjectTemplateCatalog templates = new();

        public ManagedDecompilerProjectTests() {
            workspace = new SolutionWorkspace(disk, ui);
            view = new HierarchySolutionView(workspace.Solution);
            ManagedDecompiler.Register(workspace, templates, ui, decompiler.Service);
            // Only .NET assemblies can be added.
            byte[] assembly = File.ReadAllBytes(typeof(ManagedDecompilerProjectTests).Assembly.Location);
            disk.FileSystem.CreateDirectory("/C/Apps");
            disk.FileSystem.WriteAllBytes("/C/Apps/One.dll", assembly);
            disk.FileSystem.WriteAllBytes("/C/Apps/Two.dll", assembly);
        }

        ManagedDecompilerProject Project => (ManagedDecompilerProject)workspace.Solution.ProjectNodes.Single().ExternalObject!;
        SolutionHierarchyItem AssembliesItem => (SolutionHierarchyItem)view.VisibleItems.Single().Children.Single().Children.Single(x => x.Name == "Assemblies");
        string[] AssemblyNames => AssembliesItem.Children.Select(x => x.Name).ToArray();

        Task CreateAsync() => templates.Search("Managed Decompilation").Single().CreateAsync(workspace, "/C/repos", "Demo");

        [Fact]
        public async Task Template_CreatesASavedSolutionWithTheProject() {
            await CreateAsync();

            Assert.True(disk.FileSystem.FileExists(PROJECT));
            Assert.False(workspace.HasUnsavedChanges);
            Assert.Equal("Assemblies", AssembliesItem.Name);
            Assert.Empty(AssemblyNames);
        }

        [Fact]
        public async Task ReferenceAssemblies_AreInNewProjects_AndFillInReferences() {
            string zip = Path.Combine(SourceFolder(), "../../Extensions/Decompilers/RuntimeSpy.DecompilerProjects.Managed/wwwroot/ReferenceAssemblies.net10.0.zip");
            ReferenceAssemblies.Install(File.ReadAllBytes(zip), disk.FileSystem);
            Assert.True(disk.FileSystem.FileExists("/C/Program Files/RuntimeSpy/ReferenceAssemblies/net10.0/System.Runtime.xml"));

            await CreateAsync();
            Assert.Equal(new[] { "System.Runtime.dll" }, AssemblyNames);
            Assert.False(workspace.HasUnsavedChanges);

            (IReadOnlyList<DecompilerFile> files, IReadOnlyList<MissingAssembly> missing) = AsmFiles.Collect(disk.FileSystem, "/C/Apps/One.dll", new[] { ReferenceAssemblies.SystemRuntime });
            Assert.DoesNotContain(missing, x => x.Name == "System.Runtime");
            Assert.Contains(files, x => x.Path == ReferenceAssemblies.SystemRuntime.FullName);
            Assert.Contains(files, x => x.Path.EndsWith("System.Runtime.xml", StringComparison.Ordinal));
            Assert.Empty(AsmFiles.Collect(disk.FileSystem, ReferenceAssemblies.SystemRuntime, Array.Empty<UPath>()).Missing);

            // Adding an assembly adds what it needs, and nothing else.
            Project.AddAssembly("/C/Apps/One.dll");
            string[] names = AssemblyNames;
            Assert.Contains("System.Collections.dll", names);
            Assert.Contains("System.Linq.dll", names);
            Assert.DoesNotContain("System.Net.Mail.dll", names);
            Assert.Equal(names.Distinct(), names);
            (_, missing) = AsmFiles.Collect(disk.FileSystem, "/C/Apps/One.dll", new UPath[] { "/C/Apps/One.dll" });     // found without being in the project, too
            Assert.NotEmpty(missing);       // Zio, xunit...
            Assert.DoesNotContain(missing, x => x.Name.StartsWith("System.", StringComparison.Ordinal) && disk.FileSystem.FileExists(ReferenceAssemblies.Folder / (x.Name + ".dll")));
            Assert.DoesNotContain(missing, x => x.Name is "System.Runtime" or "System.Collections" or "System.Linq");
            Project.AddAssembly("/C/Apps/Two.dll");     // needs the same ones
            Assert.Equal(names.Length + 1, AssemblyNames.Length);

            // One next to the assembly wins.
            disk.FileSystem.CopyFile(ReferenceAssemblies.Folder / "System.Linq.dll", "/C/Apps/System.Linq.dll", false);
            (files, _) = AsmFiles.Collect(disk.FileSystem, "/C/Apps/One.dll", new[] { ReferenceAssemblies.SystemRuntime });
            Assert.Contains(files, x => x.Path == "/C/Apps/System.Linq.dll");

            static string SourceFolder([System.Runtime.CompilerServices.CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
        }

        CustomHierarchyNode AssembliesNode => (CustomHierarchyNode)AssembliesItem.Node;

        [Fact]
        public async Task DroppingFilesOfTheDisk_AddsTheAssembliesWhereTheyAre() {
            await CreateAsync();
            disk.FileSystem.WriteAllText("/C/Apps/One.xml", "<doc/>");
            disk.FileSystem.WriteAllText("/C/Apps/Notes.txt", "MZ, but not really");
            Assert.True(AssembliesNode.AcceptsFiles);

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => AssembliesNode.DropAsync(new UPath[] { "/C/Apps/One.xml", "/C/Apps/One.dll", "/C/Apps/Notes.txt", "/C/Apps", "/C/Apps/Two.dll" }));

            Assert.Contains("Notes.txt", error.Message);
            Assert.DoesNotContain("One.xml", error.Message);
            Assert.Equal(new[] { "/C/Apps/One.dll", "/C/Apps/Two.dll" }, ((ManagedDecompilerProjectModel)Project.Model).Assemblies);
            Assert.False(disk.FileSystem.DirectoryExists("/C/repos/Demo/Demo/Assemblies"));
            await AssembliesNode.DropAsync(new UPath[] { "/C/Apps/One.dll" });      // there already
            Assert.Equal(2, AssemblyNames.Length);
        }

        [Fact]
        public async Task DroppingFilesOfTheComputer_CopiesThemIntoTheProject() {
            const string FOLDER = "/C/repos/Demo/Demo/Assemblies";
            await CreateAsync();
            byte[] one = disk.FileSystem.ReadAllBytes("/C/Apps/One.dll");
            byte[] other = File.ReadAllBytes(typeof(UPath).Assembly.Location);
            await Assert.ThrowsAsync<InvalidOperationException>(() => AssembliesNode.DropAsync(new[] { new DroppedFile("a.txt", new byte[] { 1 }), new DroppedFile("a.pdb", new byte[] { 1 }), new DroppedFile("../b.dll", one) }));
            Assert.False(disk.FileSystem.DirectoryExists(FOLDER));

            await workspace.AddFilesAsync(new long[] { one.Length }, () => AssembliesNode.DropAsync(new[] { new DroppedFile("One.xml", new byte[] { 1 }), new DroppedFile("One.dll", one) }));
            await AssembliesNode.DropAsync(new[] { new DroppedFile("ONE.dll", one) });      // the same file
            await AssembliesNode.DropAsync(new[] { new DroppedFile("One.dll", other), new DroppedFile("One.xml", new byte[] { 2 }) });
            await AssembliesNode.DropAsync(new[] { new DroppedFile("one.pdb", new byte[] { 3 }) });     // for one that is there

            Assert.Equal(new[] { $"{FOLDER}/One (2).dll", $"{FOLDER}/One.dll" }, ((ManagedDecompilerProjectModel)Project.Model).Assemblies.Order(StringComparer.Ordinal));
            Assert.Equal(new[] { "One (2).dll", "One (2).xml", "One.dll", "One.pdb", "One.xml" }, disk.FileSystem.EnumerateFiles(FOLDER).Select(x => x.GetName()).Order(StringComparer.Ordinal));
            Assert.Equal(new byte[] { 1 }, disk.FileSystem.ReadAllBytes($"{FOLDER}/One.xml"));
            Assert.True(workspace.HasUnsavedChanges);
            await Assert.ThrowsAsync<IOException>(() => workspace.AddFilesAsync(new[] { disk.QuotaBytes }, () => throw new NotSupportedException()));
        }

        [Fact]
        public async Task Assemblies_SurviveSavingAndReopening_AndCanBeRemoved() {
            await CreateAsync();
            Project.AddAssembly("/C/Apps/One.dll");
            Project.AddAssembly("/C/Apps/Two.dll");
            Project.AddAssembly("/c/apps/one.DLL");      // there already
            Assert.Equal(new[] { "One.dll", "Two.dll" }, AssemblyNames);
            Assert.True(workspace.HasUnsavedChanges);

            await workspace.SaveAsync();
            Assert.False(workspace.HasUnsavedChanges);
            await workspace.OpenAsync(SOLUTION);
            Assert.Equal(new[] { "One.dll", "Two.dll" }, AssemblyNames);

            CustomHierarchyNode one = (CustomHierarchyNode)((SolutionHierarchyItem)AssembliesItem.Children[0]).Node;
            await one.GetCommands().Single(x => x.Text == "Remove").Execute();
            Assert.Equal(new[] { "Two.dll" }, AssemblyNames);
            await workspace.SaveAsync();
            Assert.DoesNotContain("One.dll", disk.FileSystem.ReadAllText(PROJECT));
        }

        [Fact]
        public async Task OpeningAnAssembly_DecompilesItsAttributes() {
            await CreateAsync();
            Project.AddAssembly("/C/Apps/One.dll");

            await ((CustomHierarchyNode)((SolutionHierarchyItem)AssembliesItem.Children[0]).Node).OpenAsync();

            DecompilationDocument document = Assert.Single(decompiler.Documents);
            Assert.Equal("One.dll [C#]", document.Title);
            Assert.Contains("[assembly: AssemblyCompany(", document.Text);
        }

        [Fact]
        public async Task AClick_ExpandsNamespaces_AndDecompilesTheRest_InTheSharedTabUnlessAsked() {
            await CreateAsync();
            Project.AddAssembly("/C/Apps/One.dll");
            SolutionHierarchyItem Assembly() => (SolutionHierarchyItem)AssembliesItem.Children[0];
            SolutionHierarchyItem Child(SolutionHierarchyItem item, string name) {
                item.Expand();
                return item.Children.Cast<SolutionHierarchyItem>().Single(x => x.Name == name);
            }

            Assembly().Expand();
            SolutionHierarchyItem Namespace() => Child((SolutionHierarchyItem)Assembly().Children[0], "RuntimeSpy.ProjectSystem.Core.Tests.DecompilationSamples");
            Assert.True(Assembly().OpensOnClick && Assembly().CanOpen);
            Assert.True(Namespace().OpensOnClick);
            Assert.False(Namespace().CanOpen);      // so it expands
            Assert.False(AssembliesItem.OpensOnClick);

            Namespace().Expand();
            SolutionHierarchyItem type = Child(Namespace(), "Sample");
            Assert.True(type.OpensOnClick && type.CanOpen);
            CustomHierarchyNode node = (CustomHierarchyNode)type.Node;
            await node.OpenAsync();
            Assert.Empty(decompiler.NewTabs);
            await node.GetCommands().Single(x => x.Text == "Decompile to IL in New Tab").Execute();
            Assert.Equal("Sample [IL]", Assert.Single(decompiler.NewTabs).Title);
            Assert.Equal(new[] { "Sample [C#]", "Sample [IL]" }, decompiler.Documents.Select(x => x.Title));
        }

        [Fact]
        public async Task FollowingALink_OpensItsItemInTheSameTab() {
            await CreateAsync();
            Project.AddAssembly("/C/Apps/One.dll");
            await ((CustomHierarchyNode)((SolutionHierarchyItem)AssembliesItem.Children[0]).Node).OpenAsync();
            DecompilationDocument document = decompiler.Documents[0];
            DecompilationTab tab = new(document);

            async Task<string> FollowAsync(System.Reflection.MemberInfo member, System.Reflection.MemberInfo open) {
                await document.Follow!(new CodeReference(0, 1, "", false, "/C/Apps/One.dll", member.MetadataToken, open.MetadataToken), tab, false);
                DecompilationDocument opened = decompiler.Documents[^1];
                Assert.Equal((DecompilationState.Completed, member.MetadataToken, tab), (opened.State, opened.RevealToken, decompiler.LastTab));
                return opened.Title;
            }
            Type sample = typeof(DecompilationSamples.Sample);
            Assert.Equal("Sample [C#]", await FollowAsync(sample.GetConstructors()[0], sample));
            Assert.Equal("Sample.Sum [C#]", await FollowAsync(sample.GetMethod("Sum")!, sample.GetMethod("Sum")!));
            Assert.Equal("Sample.Count [C#]", await FollowAsync(sample.GetProperty("Count")!, sample.GetProperty("Count")!));
            Assert.Equal("Sample.Changed [C#]", await FollowAsync(sample.GetEvent("Changed")!, sample.GetEvent("Changed")!));
        }

        async Task<AnalyzedItemNode> AnalyzeAsync(string typeName, string? memberName = null) {
            await CreateAsync();
            Project.AddAssembly("/C/Apps/One.dll");
            string[] path = new[] { "One.dll", "RuntimeSpy.ProjectSystem.Core.Tests.dll", "RuntimeSpy.ProjectSystem.Core.Tests.DecompilationSamples", typeName, memberName }.OfType<string>().ToArray();
            SolutionHierarchyItem item = AssembliesItem;
            for (int depth = 1; depth <= path.Length; depth++) {
                // Expanding replaces the items, so start at the top each time.
                item = AssembliesItem;
                foreach (string name in path.Take(depth)) {
                    item = item.Children.Cast<SolutionHierarchyItem>().First(x => x.Name.StartsWith(name));
                }
                item.Expand();
            }
            await ((CustomHierarchyNode)item.Node).GetCommands().Single(x => x.Text == "Analyze").Execute();
            Assert.Equal(1, decompiler.AnalyzerShown);
            return (AnalyzedItemNode)Assert.Single(decompiler.Service.Analyzer.Roots);
        }

        [Fact]
        public async Task Analyzing_SearchesWhenExpanded_AndResultsOpenWhereTheUseIs() {
            AnalyzedItemNode sum = await AnalyzeAsync("Sample", "Sum");
            Assert.Equal("Sum(int[]) : int", sum.Item!.Name);
            Assert.Equal(new[] { "Used By", "Uses" }, sum.Children.Cast<AnalysisNode>().Select(x => x.Label));
            Assert.Equal(AnalysisKind.None, decompiler.LastAnalysis!.Kind);     // nothing was searched yet

            AnalysisNode usedBy = (AnalysisNode)sum.Children[0];
            await usedBy.ToggleAsync();
            Assert.Equal(new[] { "/C/Apps/One.dll" }, decompiler.LastAnalysis.Scope);
            AnalyzedItemNode use = Assert.IsType<AnalyzedItemNode>(Assert.Single(usedBy.Children));
            Assert.Equal(("Links", "Use() : int", 1), (use.Item!.TypeName, use.Item.Name, usedBy.Count));
            Assert.Equal(new AnalyzerNode[] { sum, usedBy, use, sum.Children[1] }, decompiler.Service.Analyzer.GetVisibleNodes());

            await use.OpenAsync(newTab: false);
            DecompilationDocument document = decompiler.Documents.Single();
            Assert.Equal("Links.Use [C#]", document.Title);
            Assert.Contains("sample.Sum(", document.Text!.Split('\n')[document.FindRevealedLine(document)!.Value]);

            // Results can be analyzed further, and what was found stays when it is collapsed.
            await use.ToggleAsync();
            await use.Children.Cast<AnalysisNode>().Single(x => x.Kind == AnalysisKind.Uses).ToggleAsync();
            Assert.Contains(use.Children[1].Children.Cast<AnalyzedItemNode>(), x => x.Item!.Name == "Count : int");
            AnalysisRequest last = decompiler.LastAnalysis;
            await usedBy.ToggleAsync();
            await usedBy.ToggleAsync();
            Assert.Same(last, decompiler.LastAnalysis);
            Assert.Same(use, usedBy.Children[0]);
        }

        [Fact]
        public async Task Analyzing_TheSameThingAgain_SelectsIt_AlsoFromTheCode() {
            AnalyzedItemNode type = await AnalyzeAsync("Sample");
            AnalyzerTree tree = decompiler.Service.Analyzer;
            await ((AnalysisNode)type.Children[0]).ToggleAsync();
            tree.Selected = type.Children[0];

            await ((CustomHierarchyNode)((SolutionHierarchyItem)AssembliesItem.Children[0]).Node).OpenAsync();
            Func<CodeReference, Task> analyze = decompiler.Documents[0].Analyze!;
            await analyze(new CodeReference(0, 1, "", false, "/C/Apps/One.dll", type.Token, type.Token));
            Assert.Same(type, Assert.Single(tree.Roots));
            Assert.Same(type, tree.Selected);

            int reset = typeof(DecompilationSamples.Sample).GetMethod("Reset")!.MetadataToken;
            await analyze(new CodeReference(0, 1, "", false, "/C/Apps/One.dll", reset, reset));
            Assert.Equal("Reset() : void", ((AnalyzedItemNode)tree.Roots[1]).Item!.Name);

            tree.Remove(tree.Roots[1]);
            Assert.Same(type, tree.Selected);
            tree.Clear();
            Assert.Empty(tree.GetVisibleNodes());
        }

        [Fact]
        public async Task ASearch_CanBeCancelled_AndStartedAgain() {
            AnalyzedItemNode type = await AnalyzeAsync("Sample");
            AnalysisNode usedBy = (AnalysisNode)type.Children[0];
            decompiler.Delay = new TaskCompletionSource().Task;
            Task search = usedBy.ToggleAsync();
            Assert.Equal(MessageKind.Progress, ((MessageNode)Assert.Single(usedBy.Children)).Kind);

            usedBy.Children[0].Parent!.Cancel();
            await search;
            Assert.Equal((false, null, 0), (usedBy.IsExpanded, usedBy.Count, usedBy.Children.Count));

            decompiler.Delay = null;
            await usedBy.ToggleAsync();
            Assert.True(usedBy.Count > 0);
        }

        [Fact]
        public async Task Constants_SayWhyTheirUsesAreUnknown_AndErrorsAreShown() {
            AnalyzedItemNode constant = await AnalyzeAsync("Sample", "LIMIT");
            Assert.StartsWith("Compilers copy the value", ((MessageNode)Assert.Single(constant.Children)).Text);

            disk.FileSystem.DeleteFile("/C/Apps/One.dll");
            await decompiler.Service.AnalyzeAsync(constant.Source, constant.Path, 0x02000002, "Gone");
            AnalyzedItemNode gone = (AnalyzedItemNode)decompiler.Service.Analyzer.Roots[1];
            Assert.Equal((null, MessageKind.Error), (gone.Item, ((MessageNode)Assert.Single(gone.Children)).Kind));
        }

        [Fact]
        public async Task MissingAssemblies_AreWarnedAbout_WhenTheyAffectTheCode_AndCanBeViewed() {
            await CreateAsync();
            Project.AddAssembly("/C/Apps/One.dll");
            CustomHierarchyNode assembly = (CustomHierarchyNode)((SolutionHierarchyItem)AssembliesItem.Children[0]).Node;

            await assembly.GetCommands().Single(x => x.Text == "Decompile to IL").Execute();
            Assert.Empty(decompiler.Warnings);      // IL needs no other assembly
            await assembly.OpenAsync();
            Assert.StartsWith("This assembly depends on other assemblies that you haven't referenced.", Assert.Single(decompiler.Warnings));

            await assembly.GetCommands().Single(x => x.Text == "View missing assemblies").Execute();
            Assert.Contains(decompiler.ShownMissingAssemblies!, x => x.Name == "System.Runtime");
        }

        [Fact]
        public async Task AfterAddingAnAssembly_TheSameCodeIsDecompiledAgain() {
            await CreateAsync();
            Project.AddAssembly("/C/Apps/One.dll");
            CustomHierarchyNode assembly = (CustomHierarchyNode)((SolutionHierarchyItem)AssembliesItem.Children[0]).Node;
            await assembly.OpenAsync();
            await assembly.OpenAsync();
            Assert.Single(decompiler.Documents);

            Project.AddAssembly("/C/Apps/Two.dll");
            await assembly.OpenAsync();
            Assert.Equal(2, decompiler.Documents.Count);
        }

        [Fact]
        public async Task Settings_SurviveSavingAndReopening() {
            await CreateAsync();
            DecompilerSettings2 settings = ((ManagedDecompilerProjectModel)Project.Model).DecompilerSettings;
            Assert.True(settings.AsyncAwait);
            settings.AsyncAwait = false;
            settings.AlwaysUseGlobal = true;
            settings.Ordering.Update("Method > nonsense > Class > Method");
            Project.IsDirty = true;     // as the settings window does

            await workspace.SaveAsync();
            await workspace.OpenAsync(SOLUTION);

            DecompilerSettings2 reopened = ((ManagedDecompilerProjectModel)Project.Model).DecompilerSettings;
            Assert.NotSame(settings, reopened);
            Assert.Equal(settings.SaveToXml2().ToString(), reopened.SaveToXml2().ToString());
            Assert.False(reopened.AsyncAwait);
            Assert.True(reopened.AlwaysUseGlobal);
            Assert.True(reopened.LambdaOptionalAndParamsParameters);
            Assert.Equal("Method > Class", reopened.Ordering.ToString());
        }

        [Fact]
        public async Task WithoutAnOptionsFile_TheProjectOpensWithTheDefaults() {
            await CreateAsync();
            disk.FileSystem.DeleteFile("/C/repos/Demo/Demo/Demo.dcopts");
            await workspace.OpenAsync(SOLUTION);
            Assert.Equal("Assemblies", AssembliesItem.Name);
        }

        [Fact]
        public async Task ABrokenProjectFile_LeavesTheSolutionOpen_WithTheProjectUnavailable() {
            await CreateAsync();
            disk.FileSystem.WriteAllText(PROJECT, "<oops");

            await workspace.OpenAsync(SOLUTION);

            Assert.Equal("Demo (unavailable)", view.VisibleItems.Single().Children.Single().Name);
        }
    }
}
