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
using Microsoft.VisualStudio.Shell.Interop;
using VSLangProj;
using Xunit;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class SdkProjectTests {
        [Fact]
        public void DefaultItems_IncludeTheProjectFolder_LikeVisualStudio() {
            ProjectFixture fixture = new();
            TestCSharpProject project = fixture.Project;

            Assert.Equal(ProjectItemTypes.Compile, fixture.Node("/p/App/Program.cs").Item!.ItemType);
            Assert.Equal(ProjectItemTypes.Compile, fixture.Node("/p/App/Models/User.cs").Item!.ItemType);
            Assert.Equal(ProjectItemTypes.EmbeddedResource, fixture.Node("/p/App/Strings.resx").Item!.ItemType);
            Assert.Equal(ProjectItemTypes.None, fixture.Node("/p/App/readme.txt").Item!.ItemType);
            Assert.True(fixture.Node("/p/App/Program.cs").Item!.IsImplicit);
            Assert.True(fixture.Node("/p/App/Models").IsFolder);

            Assert.Null(project.FindNode("/p/App/bin/Debug/App.dll"));
            Assert.Null(project.FindNode("/p/App/obj/Generated.cs"));
            Assert.Null(project.FindNode("/p/App/.vs/state.json"));
            Assert.Null(project.FindNode("/p/App/App.csproj.user"));
            Assert.Null(project.FindNode("/p/App/App.csproj"));
        }

        [Fact]
        public void Hierarchy_ListsFoldersFirst_ThenFilesByName() {
            ProjectFixture fixture = new();

            string[] top = fixture.Project.Hierarchy.Root.Children.Select(x => x.Name).ToArray();

            Assert.Equal(new[] { "Models", "Program.cs", "readme.txt", "Strings.resx" }, top);
        }

        [Fact]
        public void RemoveUpdateAndLinks_AreHonoured() {
            ProjectFixture fixture = new(
                "<Project Sdk=\"Microsoft.NET.Sdk\">\r\n" +
                "  <ItemGroup>\r\n" +
                "    <Compile Remove=\"Models\\**\" />\r\n" +
                "    <None Update=\"readme.txt\" CopyToOutputDirectory=\"Always\" />\r\n" +
                "    <Compile Include=\"..\\Shared\\Common.cs\" Link=\"Shared\\Common.cs\" />\r\n" +
                "  </ItemGroup>\r\n" +
                "</Project>\r\n");

            Assert.Null(fixture.Project.FindNode("/p/App/Models/User.cs"));
            Assert.Equal("Always", fixture.Node("/p/App/readme.txt").Item!.GetMetadata("CopyToOutputDirectory"));
            ProjectItemNode link = fixture.Node("/p/Shared/Common.cs");
            Assert.True(link.IsLink);
            Assert.Equal("Shared\\Common.cs", link.DisplayPath);
        }

        [Fact]
        public void DependentUpon_NestsTheFileUnderItsParent() {
            ProjectFixture fixture = new(
                "<Project Sdk=\"Microsoft.NET.Sdk\">\r\n" +
                "  <ItemGroup>\r\n" +
                "    <Compile Update=\"Form.Designer.cs\" DependentUpon=\"Form.cs\" />\r\n" +
                "  </ItemGroup>\r\n" +
                "</Project>\r\n");
            fixture.FileSystem.WriteAllText("/p/App/Form.cs", "");
            fixture.FileSystem.WriteAllText("/p/App/Form.Designer.cs", "");
            TestCSharpProject project = fixture.Reload();

            ProjectItemNode designer = project.FindNode("/p/App/Form.Designer.cs")!;

            Assert.Equal("Form.cs", designer.Parent!.Name);
            Assert.Equal("Form.Designer.cs", designer.DisplayPath);
        }

        [Fact]
        public void EnableDefaultItemsFalse_ShowsOnlyListedItems() {
            ProjectFixture fixture = new(
                "<Project Sdk=\"Microsoft.NET.Sdk\">\r\n" +
                "  <PropertyGroup><EnableDefaultItems>false</EnableDefaultItems></PropertyGroup>\r\n" +
                "  <ItemGroup><Compile Include=\"Program.cs\" /></ItemGroup>\r\n" +
                "</Project>\r\n");

            Assert.Single(fixture.Project.ItemNodes);
            Assert.False(fixture.Node("/p/App/Program.cs").Item!.IsImplicit);
        }

        [Fact]
        public void AddingAFileTheDefaultsCover_WritesNothing() {
            ProjectFixture fixture = new();
            fixture.FileSystem.WriteAllText("/p/App/Extra.cs", "");
            VSADDRESULT[] result = new VSADDRESULT[1];

            fixture.Project.AddItem(0xFFFFFFFE, VSADDITEMOPERATION.VSADDITEMOP_OPENFILE, null!, 1, new[] { "/p/App/Extra.cs" }, 0, result);
            fixture.Project.Save();

            Assert.Equal(VSADDRESULT.ADDRESULT_Success, result[0]);
            Assert.True(fixture.Node("/p/App/Extra.cs").Item!.IsImplicit);
            Assert.DoesNotContain("Extra.cs", fixture.ProjectXml);
        }

        [Fact]
        public void RemovingADefaultItem_WritesARemove_AndAddingItBackDropsIt() {
            ProjectFixture fixture = new();
            ProjectItemNode program = fixture.Node("/p/App/Program.cs");

            fixture.Project.RemoveItem(0, program.ItemID, out int removed);
            fixture.Project.Save();

            Assert.Equal(1, removed);
            Assert.True(fixture.FileSystem.FileExists("/p/App/Program.cs"));
            Assert.Contains("<Compile Remove=\"Program.cs\" />", fixture.ProjectXml);
            Assert.Null(fixture.Reload().FindNode("/p/App/Program.cs"));

            fixture.Project.ProjectItems.AddFromFile("/p/App/Program.cs");
            fixture.Project.Save();
            Assert.DoesNotContain("Program.cs", fixture.ProjectXml);
            Assert.NotNull(fixture.Reload().FindNode("/p/App/Program.cs"));
        }

        [Fact]
        public void ChangingTheItemTypeOfADefaultItem_RemovesItFromTheDefaults() {
            ProjectFixture fixture = new();
            ProjectFileItem program = fixture.Node("/p/App/Program.cs").Automation;

            program.Properties.Item("ItemType").Value = ProjectItemTypes.None;
            fixture.Project.Save();

            Assert.Contains("<Compile Remove=\"Program.cs\" />", fixture.ProjectXml);
            Assert.Contains("<None Include=\"Program.cs\" />", fixture.ProjectXml);
            Assert.Equal(ProjectItemTypes.None, fixture.Reload().FindNode("/p/App/Program.cs")!.Item!.ItemType);
        }

        [Fact]
        public void RenamingFilesAndFolders_MovesThemOnDisk() {
            ProjectFixture fixture = new();

            fixture.Node("/p/App/Program.cs").Automation.Name = "Main.cs";
            fixture.Node("/p/App/Models").Automation.Name = "Domain";

            Assert.True(fixture.FileSystem.FileExists("/p/App/Main.cs"));
            Assert.True(fixture.FileSystem.FileExists("/p/App/Domain/User.cs"));
            Assert.NotNull(fixture.Project.FindNode("/p/App/Domain/User.cs"));
            fixture.Project.Save();
            Assert.DoesNotContain("Main.cs", fixture.ProjectXml);
        }

        [Fact]
        public void DeletingThroughTheHierarchy_DeletesTheFile() {
            ProjectFixture fixture = new();
            ProjectItemNode readme = fixture.Node("/p/App/readme.txt");

            int hr = fixture.Project.Hierarchy.DeleteItem((uint)__VSDELETEITEMOPERATION.DELITEMOP_DeleteFromStorage, readme.ItemID);

            Assert.Equal(0, hr);
            Assert.False(fixture.FileSystem.FileExists("/p/App/readme.txt"));
            Assert.Null(fixture.Project.FindNode("/p/App/readme.txt"));
            Assert.True(fixture.Project.IsDirty);
        }

        [Fact]
        public void LinkingAFile_WritesALinkItem() {
            ProjectFixture fixture = new();
            VSADDRESULT[] result = new VSADDRESULT[1];
            uint models = fixture.Node("/p/App/Models").ItemID;

            fixture.Project.AddItem(models, VSADDITEMOPERATION.VSADDITEMOP_LINKTOFILE, null!, 1, new[] { "/p/Shared/Common.cs" }, 0, result);
            fixture.Project.Save();

            Assert.Contains("<Compile Include=\"..\\Shared\\Common.cs\" Link=\"Models\\Common.cs\" />", fixture.ProjectXml);
            Assert.Equal("Models\\Common.cs", fixture.Reload().FindNode("/p/Shared/Common.cs")!.DisplayPath);
        }
    }

    public class LegacyProjectTests {
        const string LegacyProject =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
            "<Project ToolsVersion=\"15.0\" xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\">\r\n" +
            "  <PropertyGroup>\r\n" +
            "    <OutputType>Exe</OutputType>\r\n" +
            "    <RootNamespace>App</RootNamespace>\r\n" +
            "  </PropertyGroup>\r\n" +
            "  <PropertyGroup Condition=\" '$(Configuration)|$(Platform)' == 'Debug|AnyCPU' \">\r\n" +
            "    <OutputPath>bin\\Debug\\</OutputPath>\r\n" +
            "  </PropertyGroup>\r\n" +
            "  <PropertyGroup Condition=\" '$(Configuration)|$(Platform)' == 'Release|AnyCPU' \">\r\n" +
            "    <OutputPath>bin\\Release\\</OutputPath>\r\n" +
            "  </PropertyGroup>\r\n" +
            "  <ItemGroup>\r\n" +
            "    <Reference Include=\"System\" />\r\n" +
            "  </ItemGroup>\r\n" +
            "  <ItemGroup>\r\n" +
            "    <Compile Include=\"Program.cs\" />\r\n" +
            "    <Compile Include=\"Models\\User.cs\" />\r\n" +
            "  </ItemGroup>\r\n" +
            "  <!-- keep me -->\r\n" +
            "  <Import Project=\"$(MSBuildToolsPath)\\Microsoft.CSharp.targets\" />\r\n" +
            "</Project>\r\n";

        [Fact]
        public void LegacyProject_ShowsOnlyListedItems_AndReadsConfigurations() {
            ProjectFixture fixture = new(LegacyProject);

            Assert.False(fixture.Project.IsSdkStyle);
            Assert.Equal(new[] { "Models", "Models\\User.cs", "Program.cs" }, fixture.Project.ItemNodes.Select(x => x.DisplayPath).OrderBy(x => x, StringComparer.Ordinal));
            Assert.Equal(new[] { "Debug", "Release" }, fixture.Project.Model.Configurations);
            Assert.Equal(new[] { "AnyCPU" }, fixture.Project.Model.Platforms);
            Assert.Equal("Exe", fixture.Project.Model.GetProperty("OutputType"));
        }

        [Fact]
        public void AddingAndRemovingItems_KeepsEverythingElse() {
            ProjectFixture fixture = new(LegacyProject);
            fixture.Project.ProjectItems.AddFromFile("/p/App/readme.txt");
            fixture.Node("/p/App/Models/User.cs").Automation.Remove();

            fixture.Project.Save();
            string xml = fixture.ProjectXml;

            Assert.Contains("<None Include=\"readme.txt\" />", xml);
            Assert.DoesNotContain("User.cs", xml);
            Assert.Contains("<!-- keep me -->", xml);
            Assert.Contains("Microsoft.CSharp.targets", xml);
            Assert.Contains("xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\"", xml);
            Assert.True(xml.IndexOf("readme.txt", StringComparison.Ordinal) < xml.IndexOf("Microsoft.CSharp.targets", StringComparison.Ordinal));
            Assert.NotNull(fixture.Reload().FindNode("/p/App/readme.txt"));
        }

        [Fact]
        public void AddingAConfiguration_WritesItsPropertyGroup() {
            ProjectFixture fixture = new(LegacyProject);

            fixture.Project.ConfigurationManager.AddConfigurationRow("Staging", "Release", true);
            fixture.Project.Save();

            Assert.Contains("'Staging|AnyCPU'", fixture.ProjectXml);
            Assert.Equal(new[] { "Debug", "Release", "Staging" }, fixture.Reload().Model.Configurations);
        }
    }

    public class ProjectItemOperationTests {
        [Fact]
        public void GenerateUniqueItemName_CountsUpLikeVisualStudio() {
            ProjectFixture fixture = new();

            fixture.Project.GenerateUniqueItemName(0xFFFFFFFE, ".cs", "Class", out string first);
            fixture.FileSystem.WriteAllText("/p/App/Class1.cs", "");
            fixture.Project.GenerateUniqueItemName(0xFFFFFFFE, ".cs", "Class", out string second);

            Assert.Equal("Class1.cs", first);
            Assert.Equal("Class2.cs", second);
        }

        [Fact]
        public void IsDocumentInProject_ReportsMembersAndCandidates() {
            ProjectFixture fixture = new(
                "<Project Sdk=\"Microsoft.NET.Sdk\">\r\n" +
                "  <PropertyGroup><EnableDefaultItems>false</EnableDefaultItems></PropertyGroup>\r\n" +
                "  <ItemGroup><Compile Include=\"Program.cs\" /></ItemGroup>\r\n" +
                "</Project>\r\n");
            VSDOCUMENTPRIORITY[] priority = new VSDOCUMENTPRIORITY[1];

            fixture.Project.IsDocumentInProject("/p/App/Program.cs", out int found, priority, out uint itemid);
            Assert.Equal(1, found);
            Assert.Equal(VSDOCUMENTPRIORITY.DP_Standard, priority[0]);
            Assert.Equal(fixture.Node("/p/App/Program.cs").ItemID, itemid);

            fixture.Project.IsDocumentInProject("/p/App/readme.txt", out found, priority, out _);
            Assert.Equal(0, found);
            Assert.Equal(VSDOCUMENTPRIORITY.DP_CanAddAsNonMember, priority[0]);

            fixture.Project.IsDocumentInProject("/elsewhere/x.cs", out _, priority, out _);
            Assert.Equal(VSDOCUMENTPRIORITY.DP_Unsupported, priority[0]);
        }

        [Fact]
        public void RunWizard_ExpandsTheItemTemplate() {
            ProjectFixture fixture = new();
            fixture.FileSystem.CreateDirectory("/templates/Class");
            fixture.FileSystem.WriteAllText("/templates/Class/Class.cs", "namespace $rootnamespace$ { class $safeitemname$ { } }");
            fixture.FileSystem.WriteAllText("/templates/Class/Class.vstemplate",
                "<VSTemplate Version=\"3.0.0\" Type=\"Item\" xmlns=\"http://schemas.microsoft.com/developer/vstemplate/2005\">" +
                "<TemplateData><Name>Class</Name><DefaultName>Class.cs</DefaultName><ProjectType>CSharp</ProjectType></TemplateData>" +
                "<TemplateContent><ProjectItem ReplaceParameters=\"true\" OpenInEditor=\"true\">Class.cs</ProjectItem></TemplateContent>" +
                "</VSTemplate>");
            VSADDRESULT[] result = new VSADDRESULT[1];
            uint models = fixture.Node("/p/App/Models").ItemID;

            int hr = fixture.Project.AddItem(models, VSADDITEMOPERATION.VSADDITEMOP_RUNWIZARD, "Widget.cs", 1, new[] { "/templates/Class/Class.vstemplate" }, 0, result);

            Assert.Equal(0, hr);
            Assert.Equal("namespace App.Models { class Widget { } }", fixture.FileSystem.ReadAllText("/p/App/Models/Widget.cs"));
            Assert.Equal(ProjectItemTypes.Compile, fixture.Node("/p/App/Models/Widget.cs").Item!.ItemType);
            Assert.Contains("/p/App/Models/Widget.cs", fixture.Ui.OpenedDocuments);
        }

        [Fact]
        public void CloneFile_RefusesToOverwrite() {
            ProjectFixture fixture = new();
            VSADDRESULT[] result = new VSADDRESULT[1];

            int hr = fixture.Project.AddItem(0xFFFFFFFE, VSADDITEMOPERATION.VSADDITEMOP_CLONEFILE, "Program.cs", 1, new[] { "/p/Shared/Common.cs" }, 0, result);

            Assert.True(hr < 0);
            Assert.Equal(VSADDRESULT.ADDRESULT_Failure, result[0]);
            Assert.Equal("class Program {}", fixture.FileSystem.ReadAllText("/p/App/Program.cs"));
        }

        [Fact]
        public void ProjectItems_NavigateAddFoldersAndCopyFiles() {
            ProjectFixture fixture = new();
            ProjectItems root = fixture.Project.ProjectItems;

            EnvDTE.ProjectItem user = root.Item("Models").ProjectItems.Item("User.cs");
            EnvDTE.ProjectItem services = root.AddFolder("Services");
            EnvDTE.ProjectItem copy = services.ProjectItems.AddFromFileCopy("/p/Shared/Common.cs");

            Assert.Equal("/p/App/Models/User.cs", user.get_FileNames(1));
            Assert.Equal(EnvDTE.Constants.vsProjectItemKindPhysicalFolder, services.Kind);
            Assert.True(fixture.FileSystem.FileExists("/p/App/Services/Common.cs"));
            Assert.Equal("/p/App/Services/Common.cs", copy.get_FileNames(1));
            Assert.Same(fixture.Project, copy.ContainingProject);
        }

        [Fact]
        public void IsDirtyAndSaved_RaiseChangingAndChangedForBoth() {
            ProjectFixture fixture = new();
            ProjectFileItem program = fixture.Node("/p/App/Program.cs").Automation;
            List<string> events = new();
            program.PropertyChanging += (_, e) => events.Add("changing:" + e.PropertyName);
            program.PropertyChanged += (_, e) => events.Add("changed:" + e.PropertyName);

            program.IsDirty = true;
            program.IsDirty = true;

            Assert.Equal(new[] { "changing:IsDirty", "changing:Saved", "changed:IsDirty", "changed:Saved" }, events);
            Assert.False(program.Saved);

            events.Clear();
            program.Save();

            Assert.True(program.Saved);
            Assert.Equal(new[] { "changing:IsDirty", "changing:Saved", "changed:IsDirty", "changed:Saved" }, events);
        }

        [Fact]
        public void Renaming_RaisesNameChanges_AlsoThroughTheHierarchy() {
            ProjectFixture fixture = new();
            ProjectItemNode node = fixture.Node("/p/App/Program.cs");
            List<string> events = new();
            node.Automation.PropertyChanged += (_, e) => events.Add(e.PropertyName!);

            node.Automation.Name = "Main.cs";
            fixture.Project.Hierarchy.SetProperty(node.ItemID, (int)__VSHPROPID.VSHPROPID_EditLabel, "Entry.cs");

            Assert.Equal(new[] { "Name", "Name" }, events);
            Assert.True(fixture.FileSystem.FileExists("/p/App/Entry.cs"));
            Assert.Equal("Entry.cs", node.Automation.Name);
        }

        [Fact]
        public void FileNames_IsOneBased_AndAcceptsZero() {
            ProjectFixture fixture = new();
            ProjectFileItem folder = fixture.Node("/p/App/Models").Automation;

            Assert.Equal(1, folder.FileCount);
            Assert.Equal("/p/App/Models/", folder.get_FileNames(1));
            Assert.Equal("/p/App/Models/", folder.get_FileNames(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => folder.get_FileNames(2));
            Assert.Null(folder.Open());
        }

        [Fact]
        public void OpenItem_GoesThroughTheUtilityService() {
            ProjectFixture fixture = new();
            Guid view = Guid.Empty;

            fixture.Project.OpenItem(fixture.Node("/p/App/Program.cs").ItemID, ref view, 0, out _);

            Assert.Equal(new[] { "/p/App/Program.cs" }, fixture.Ui.OpenedDocuments);
        }
    }

    public class ProjectReferenceTests {
        [Fact]
        public void References_AddFindRemove_AndSave() {
            ProjectFixture fixture = new();
            References references = fixture.Project.References;
            List<string> added = new();
            fixture.Project.Events.ReferencesEvents.ReferenceAdded += x => added.Add(x.Name);

            Reference xml = references.Add("System.Xml");
            fixture.Project.Save();

            Assert.Equal("System.Xml", xml.Name);
            Assert.Same(xml.Identity, references.Find("System.Xml").Identity);
            Assert.Equal(new[] { "System.Xml" }, added);
            Assert.Contains("<Reference Include=\"System.Xml\" />", fixture.ProjectXml);

            references.Item("System.Xml").Remove();
            fixture.Project.Save();
            Assert.DoesNotContain("System.Xml", fixture.ProjectXml);
        }

        [Fact]
        public void AssemblyFileReferences_ReadTheIdentityFromTheFile() {
            ProjectFixture fixture = new();
            fixture.FileSystem.CreateDirectory("/p/lib");
            fixture.FileSystem.WriteAllBytes("/p/lib/Core.dll", File.ReadAllBytes(typeof(Project).Assembly.Location));

            VSLangProj80.Reference3 reference = (VSLangProj80.Reference3)fixture.Project.References.Add("/p/lib/Core.dll");

            Assert.StartsWith("RuntimeSpy.ProjectSystem.Core, Version=", reference.Identity);
            Assert.Equal("RuntimeSpy.ProjectSystem.Core", reference.Name);
            Assert.Equal("/p/lib/Core.dll", reference.Path);
            Assert.True(reference.Resolved);
        }

        [Fact]
        public void Packages_AreRecordedWithTheirVersionAndMetadata() {
            ProjectFixture fixture = new();
            VSLangProj150.PackageReferences packages = fixture.Project.PackageReferences;

            packages.AddOrUpdate("Newtonsoft.Json", "13.0.3", new[] { "PrivateAssets" }, new[] { "all" });
            fixture.Project.Save();

            Assert.True(packages.TryGetReference("Newtonsoft.Json", Array.Empty<string>(), out string version, out Array names, out Array values));
            Assert.Equal("13.0.3", version);
            Assert.Equal(new[] { "PrivateAssets" }, names);
            Assert.Equal(new[] { "all" }, values);
            Assert.Equal(new[] { "Newtonsoft.Json" }, packages.InstalledPackages);
            Assert.Contains("<PackageReference Include=\"Newtonsoft.Json\" Version=\"13.0.3\" PrivateAssets=\"all\" />", fixture.ProjectXml);
        }

        [Fact]
        public void Analyzers_AreStoredRelativeToTheProject() {
            ProjectFixture fixture = new();

            fixture.Project.AnalyzerReferences.Add("/p/Shared/Analyzer.dll");
            fixture.Project.Save();

            Assert.Equal("/p/Shared/Analyzer.dll", fixture.Project.AnalyzerReferences.Item(1));
            Assert.Contains("<Analyzer Include=\"..\\Shared\\Analyzer.dll\" />", fixture.ProjectXml);
        }

        [Fact]
        public void Globals_PersistInTheProjectFile() {
            ProjectFixture fixture = new();

            fixture.Project.Globals["Answer"] = "42";
            fixture.Project.Globals.set_VariablePersists("Answer", true);
            fixture.Project.Save();

            Assert.Contains("<UserProperties Answer=\"42\" />", fixture.ProjectXml);
            Assert.Equal("42", fixture.Reload().Globals["Answer"]);
        }

        [Fact]
        public void GenerateKeyPairFiles_WritesSnkFiles() {
            ProjectFixture fixture = new();

            fixture.Project.GenerateKeyPairFiles("key.snk", "public.snk");

            Assert.Equal(596, fixture.FileSystem.ReadAllBytes("/p/App/key.snk").Length);
            Assert.Equal(160, fixture.FileSystem.ReadAllBytes("/p/App/public.snk").Length);
        }
    }

    public class ProjectInSolutionTests {
        const string CSharp = "{9A19103F-16F7-4668-BE54-9A1E7A4F7556}";

        static (Solution Solution, TestCSharpProject Project, ProjectFixture Fixture) Open() {
            ProjectFixture fixture = new();
            fixture.FileSystem.WriteAllText("/p/All.sln",
                "Microsoft Visual Studio Solution File, Format Version 12.00\r\n" +
                $"Project(\"{CSharp}\") = \"App\", \"App\\App.csproj\", \"{{11111111-1111-1111-1111-111111111111}}\"\r\nEndProject\r\n" +
                "Global\r\n\tGlobalSection(SolutionConfigurationPlatforms) = preSolution\r\n\t\tDebug|Any CPU = Debug|Any CPU\r\n\t\tRelease|Any CPU = Release|Any CPU\r\n\tEndGlobalSection\r\nEndGlobal\r\n");
            TestCSharpProjectFactory factory = new(fixture.FileSystem, fixture.Ui);
            ProjectFactoryCatalog catalog = new(new[] {
                new Lazy<IVsProjectFactory, ProjectFactoryMetadata>(() => factory, new ProjectFactoryMetadata(Guid.Parse(CSharp), "csproj", "CSharp"))
            });
            TestSolution solution = new(new FileEntry(fixture.FileSystem, "/p/All.sln"), DteProxy.Create(), fixture.Ui, catalog);
            solution.Open("/p/All.sln");
            return (solution, factory.Created.Single(), fixture);
        }

        [Fact]
        public void TheSolutionNestsTheProjectsOwnHierarchy() {
            (Solution solution, TestCSharpProject project, _) = Open();

            SolutionItemNode node = solution.ProjectNodes.Single();

            Assert.Same(project.Hierarchy, node.NestedHierarchy);
            Assert.Same(project, node.ExternalObject);
            Assert.Same(solution, project.OwnerSolution);
            Assert.Equal("App\\App.csproj", project.UniqueName);
        }

        [Fact]
        public void BuildingTheSolution_BuildsTheProjectThroughItsConfigurations() {
            (Solution solution, TestCSharpProject project, _) = Open();
            SolutionBuild build = (SolutionBuild)solution.SolutionBuild;
            project.PendingBuild = new TaskCompletionSource<bool>();

            Task<bool> result = build.BuildAsync();
            Assert.False(result.IsCompleted);
            project.PendingBuild.SetResult(true);

            Assert.True(result.Wait(TimeSpan.FromSeconds(5)) && result.Result);
            Assert.Equal(new[] { "Build:Debug|AnyCPU" }, project.Log);
        }

        [Fact]
        public void Run_LaunchesTheProjectWithoutDebugging() {
            (Solution solution, TestCSharpProject project, _) = Open();
            SolutionBuild build = (SolutionBuild)solution.SolutionBuild;
            build.StartupProject = solution.ProjectNodes.Single();
            build.IsDebug = false;

            build.Run();

            Assert.Equal(new[] { "Build:Release|AnyCPU", "Launch:Release|AnyCPU:" + (uint)__VSDBGLAUNCHFLAGS.DBGLAUNCH_NoDebug }, project.Log);
        }

        [Fact]
        public void ConfigurationManager_FollowsTheActiveSolutionConfiguration() {
            (Solution solution, TestCSharpProject project, _) = Open();

            Assert.Equal(2, project.ConfigurationManager.Count);
            Assert.Equal("Debug", project.ConfigurationManager.ActiveConfiguration.ConfigurationName);
            ((SolutionBuild)solution.SolutionBuild).IsDebug = false;
            Assert.Equal("Release", project.ConfigurationManager.ActiveConfiguration.ConfigurationName);
            Assert.True(project.ConfigurationManager.ActiveConfiguration.IsBuildable);
        }

        [Fact]
        public void RenamingTheProject_RenamesTheFileAndUpdatesTheSolution() {
            (Solution solution, TestCSharpProject project, ProjectFixture fixture) = Open();

            project.Name = "Renamed";

            Assert.True(fixture.FileSystem.FileExists("/p/App/Renamed.csproj"));
            Assert.Equal("/p/App/Renamed.csproj", solution.ProjectNodes.Single().FilePath);
            Assert.Equal("App\\Renamed.csproj", project.UniqueName);
            Assert.True(solution.IsDirty);
        }

        [Fact]
        public void DeletingTheProject_RemovesItFromTheSolution() {
            (Solution solution, TestCSharpProject project, ProjectFixture fixture) = Open();

            project.Delete();

            Assert.Empty(solution.ProjectNodes);
            Assert.Null(project.OwnerSolution);
            Assert.True(fixture.FileSystem.FileExists("/p/App/App.csproj"));
        }
    }
}
