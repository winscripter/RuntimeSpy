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
using System.Runtime.InteropServices;
using Xunit;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class SolutionEditTests {
        #region Loading

        [Fact]
        public void UnloadThenReload_SwapsInAStubAndBack() {
            SolutionFixture fixture = SolutionFixture.Opened();
            SolutionItemNode lib = fixture.NodeOf(SolutionFixture.LibId);
            IVsHierarchy real = lib.NestedHierarchy!;
            Guid id = SolutionFixture.LibId;

            Assert.Equal(0, fixture.Solution.UnloadProject(ref id, (uint)_VSProjectUnloadStatus.UNLOADSTATUS_UnloadedByUser));
            Assert.Equal(_VSProjectUnloadStatus.UNLOADSTATUS_UnloadedByUser, lib.ProjectUnloadStatus);
            Assert.NotSame(real, lib.NestedHierarchy);
            Assert.True(((VSHierarchy)real).IsClosed);
            Assert.Equal(1, fixture.Events.ProjectsUnloaded);

            Assert.Equal(0, fixture.Solution.ReloadProject(ref id));
            Assert.Null(lib.ProjectUnloadStatus);
            Assert.IsType<FakeProject>(lib.NestedHierarchy);
            Assert.Equal(1, fixture.Events.ProjectsLoaded);
        }

        [Fact]
        public void EnsureProjectIsLoaded_LoadsAProjectWaitingToLoad() {
            SolutionFixture fixture = SolutionFixture.Opened();
            Guid id = SolutionFixture.LibId;
            fixture.Solution.UnloadProject(ref id, (uint)_VSProjectUnloadStatus.UNLOADSTATUS_LoadPendingIfNeeded);

            Assert.Equal(0, fixture.Solution.EnsureProjectIsLoaded(ref id, 0));
            Assert.Null(fixture.NodeOf(SolutionFixture.LibId).ProjectUnloadStatus);
        }

        [Fact]
        public void EnsureProjectIsLoaded_LeavesAProjectTheUserUnloaded() {
            SolutionFixture fixture = SolutionFixture.Opened();
            Guid id = SolutionFixture.LibId;
            fixture.Solution.UnloadProject(ref id, (uint)_VSProjectUnloadStatus.UNLOADSTATUS_UnloadedByUser);

            Assert.Equal(1, fixture.Solution.EnsureProjectIsLoaded(ref id, 0));
            Assert.NotNull(fixture.NodeOf(SolutionFixture.LibId).ProjectUnloadStatus);
        }

        #endregion

        #region Adding

        [Fact]
        public void AddFromFile_InASolutionFolder_NestsTheProjectAndMarksDirty() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.FileSystem.CreateDirectory("/other/Extra");
            fixture.FileSystem.WriteAllText("/other/Extra/Extra.csproj", "<Project />");

            EnvDTE.Project tools = fixture.Solution.AddSolutionFolder("Tools");
            ((EnvDTE80.SolutionFolder)tools.Object).AddFromFile("/other/Extra/Extra.csproj");

            SolutionItemNode extra = fixture.Solution.FindProjectNodeByFile("/other/Extra/Extra.csproj")!;
            Assert.NotNull(extra);
            Assert.Same(((SolutionFolderProject)tools).Node, extra.Parent);
            Assert.Equal("Extra", extra.Name);
            Assert.True(fixture.Solution.IsDirty);
            Assert.Equal(3, fixture.Events.ProjectsOpened);
        }

        [Fact]
        public void AddFromFile_SameProjectTwice_Fails() {
            SolutionFixture fixture = SolutionFixture.Opened();

            Assert.Throws<InvalidOperationException>(() => fixture.Solution.AddFromFile("/src/App/App.csproj"));
            Assert.Equal(2, fixture.Solution.ProjectNodes.Count());
        }

        [Fact]
        public void AddFromTemplate_ClonesTheTemplateThroughTheFactory() {
            SolutionFixture fixture = SolutionFixture.Opened();

            fixture.Solution.AddFromTemplate("/templates/Console.csproj", "/src/NewApp", "NewApp");

            Assert.True(fixture.FileSystem.FileExists("/src/NewApp/NewApp.csproj"));
            Assert.NotNull(fixture.Solution.FindProjectNodeByFile("/src/NewApp/NewApp.csproj"));
        }

        [Fact]
        public void AddFromTemplate_DoesNotOverwriteAnExistingProject() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.Solution.AddFromTemplate("/templates/Console.csproj", "/src/NewApp", "NewApp");

            COMException error = Assert.ThrowsAny<COMException>(() => fixture.Solution.AddFromTemplate("/templates/Console.csproj", "/src/NewApp", "NewApp"));

            Assert.Equal(unchecked((int)0x80070050), error.HResult);
        }

        [Fact]
        public void VsTemplate_IsFoundByNameAndMapsToItsLanguagesFactory() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.FileSystem.CreateDirectory("/templates/Console");
            fixture.FileSystem.WriteAllText("/templates/Console/MyTemplate.vstemplate",
                "<VSTemplate Version=\"3.0.0\" Type=\"Project\" xmlns=\"http://schemas.microsoft.com/developer/vstemplate/2005\">" +
                "<TemplateData><Name>Console App</Name><Description>A console app</Description>" +
                "<ProjectType>CSharp</ProjectType><DefaultName>ConsoleApp</DefaultName></TemplateData>" +
                "</VSTemplate>");

            string path = fixture.Solution.GetProjectTemplate("Console App", "CSharp");
            fixture.Solution.AddFromTemplate(path, "/src/FromVsTemplate", "FromVsTemplate");

            Assert.Equal("/templates/Console/MyTemplate.vstemplate", path);
            Assert.NotNull(fixture.Solution.FindProjectNodeByFile("/src/FromVsTemplate/FromVsTemplate.csproj"));
            Assert.Throws<FileNotFoundException>(() => fixture.Solution.GetProjectTemplate("Nope", "CSharp"));
        }

        [Fact]
        public void GetProjectItemTemplates_ListsTheTemplatesOfALanguage() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.FileSystem.WriteAllText("/templates/Class.vstemplate",
                "<VSTemplate Version=\"3.0.0\" Type=\"Item\" xmlns=\"http://schemas.microsoft.com/developer/vstemplate/2005\">" +
                "<TemplateData><Name>Class</Name><DefaultName>Class.cs</DefaultName><ProjectType>CSharp</ProjectType></TemplateData>" +
                "</VSTemplate>");

            EnvDTE90.Templates templates = fixture.Solution.GetProjectItemTemplates("CSharp", string.Empty);

            Assert.Equal(1, templates.Count);
            Assert.Equal("Class", templates[1].Name);
            Assert.Equal("Class.cs", templates[1].BaseName);
            Assert.Equal(0, fixture.Solution.GetProjectItemTemplates("VisualBasic", string.Empty).Count);
        }

        [Fact]
        public void CreateProject_ReturnsAHandleToTheRequestedInterface() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.FileSystem.CreateDirectory("/src/Third");
            fixture.FileSystem.WriteAllText("/src/Third/Third.csproj", "<Project />");
            Guid type = Guid.Empty;
            Guid iid = typeof(IVsHierarchy).GUID;

            int hr = fixture.Solution.CreateProject(ref type, "/src/Third/Third.csproj", "", "", (uint)__VSCREATEPROJFLAGS.CPF_OPENFILE, ref iid, out nint handle);

            Assert.Equal(0, hr);
            FakeProject project = Assert.IsType<FakeProject>(ObjectHandleTable.GetObject(handle));
            Assert.Equal("/src/Third/Third.csproj", project.File);
        }

        [Fact]
        public void GenerateUniqueProjectName_SkipsEveryTakenName() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.FileSystem.CreateDirectory("/src/App2");
            fixture.FileSystem.WriteAllText("/src/App2/App2.csproj", "<Project />");
            fixture.Solution.AddFromFile("/src/App2/App2.csproj");
            AddAutomationNames(fixture);

            fixture.Solution.GenerateUniqueProjectName("App", out string name);

            Assert.Equal("App3", name);
        }

        // ContainsProjectWithName looks at EnvDTE projects; the fake projects have none, so give them one.
        static void AddAutomationNames(SolutionFixture fixture) {
            foreach (SolutionItemNode node in fixture.Solution.ProjectNodes) {
                node.ExternalObject = new NamedProject(node.Name);
            }
        }

        #endregion

        #region Removing and moving

        [Fact]
        public void RemoveNode_ClosesTheProjectAndMarksDirty() {
            SolutionFixture fixture = SolutionFixture.Opened();
            SolutionItemNode app = fixture.NodeOf(SolutionFixture.AppId);
            VSHierarchy hierarchy = (VSHierarchy)app.NestedHierarchy!;

            fixture.Solution.RemoveNode(app);

            Assert.True(hierarchy.IsClosed);
            Assert.Null(fixture.Solution.FindProjectNode(SolutionFixture.AppId));
            Assert.True(fixture.Solution.IsDirty);
            Assert.Equal(1, fixture.Events.ProjectsClosed);
        }

        [Fact]
        public void RemoveNode_Folder_RemovesTheProjectsInside() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.Solution.TryGetChildFolderNode("Libs", out VSHierarchyNode? libs);

            fixture.Solution.RemoveNode((SolutionItemNode)libs!);

            Assert.Null(fixture.Solution.FindProjectNode(SolutionFixture.LibId));
            Assert.Single(fixture.Solution.ProjectNodes);
            Assert.True(fixture.FileSystem.FileExists("/src/readme.md"));
        }

        [Fact]
        public void RemoveNode_CancelledByAListener_KeepsEverything() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.Events.CancelProjectClose = true;
            fixture.Solution.TryGetChildFolderNode("Libs", out VSHierarchyNode? libs);

            Assert.Throws<InvalidOperationException>(() => fixture.Solution.RemoveNode((SolutionItemNode)libs!));

            Assert.NotNull(fixture.Solution.FindProjectNode(SolutionFixture.LibId));
            Assert.False(fixture.Solution.IsDirty);
        }

        [Fact]
        public void DeleteSolutionItem_DeletesTheFile() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.Solution.TryGetChildFolderNode("Libs", out VSHierarchyNode? libs);
            EnvDTE.ProjectItem readme = ((EnvDTE.Project)libs!.ExternalObject!).ProjectItems.Item("readme.md");

            readme.Delete();

            Assert.False(fixture.FileSystem.FileExists("/src/readme.md"));
            Assert.DoesNotContain(libs.Children.OfType<SolutionItemNode>(), x => x.IsFile);
        }

        [Fact]
        public void DeleteItem_ThroughTheHierarchy_UpdatesTheSolution() {
            SolutionFixture fixture = SolutionFixture.Opened();
            SolutionItemNode app = fixture.NodeOf(SolutionFixture.AppId);

            int hr = fixture.Solution.VSHierarchy.DeleteItem((uint)__VSDELETEITEMOPERATION.DELITEMOP_RemoveFromProject, app.ItemID);

            Assert.Equal(0, hr);
            Assert.Null(fixture.Solution.FindProjectNode(SolutionFixture.AppId));
            Assert.True(fixture.Solution.IsDirty);
        }

        [Fact]
        public void SetProjectParent_MovesAProjectIntoAFolder() {
            SolutionFixture fixture = SolutionFixture.Opened();
            SolutionItemNode app = fixture.NodeOf(SolutionFixture.AppId);
            SolutionFolderProject tools = (SolutionFolderProject)fixture.Solution.AddSolutionFolder("Tools");

            Assert.Equal(0, fixture.Solution.SetProjectParent(app.NestedHierarchy!, tools.Node.NestedHierarchy!));

            Assert.Same(tools.Node, app.Parent);
            Assert.True(fixture.Solution.IsDirty);
        }

        #endregion

        #region Projrefs, unique names, virtual projects, events

        [Fact]
        public void Projref_RoundTripsForProjectsAndItems() {
            SolutionFixture fixture = SolutionFixture.Opened();
            IVsHierarchy lib = fixture.NodeOf(SolutionFixture.LibId).NestedHierarchy!;
            VSHierarchyNode file = ((VSHierarchy)lib).AddItem(((VSHierarchy)lib).Root, "Class1.cs");

            Assert.Equal(0, fixture.Solution.GetProjrefOfProject(lib, out string projectRef));
            Assert.Equal("{22222222-2222-2222-2222-222222222222}|Lib\\Lib.csproj", projectRef);
            Assert.Equal(0, fixture.Solution.GetProjectOfProjref(projectRef, out IVsHierarchy resolved, out _, new VSUPDATEPROJREFREASON[1]));
            Assert.Same(lib, resolved);

            Assert.Equal(0, fixture.Solution.GetProjrefOfItem(lib, file.ItemID, out string itemRef));
            Assert.Equal(0, fixture.Solution.GetItemOfProjref(itemRef, out IVsHierarchy itemHierarchy, out uint itemID, out _, new VSUPDATEPROJREFREASON[1]));
            Assert.Same(lib, itemHierarchy);
            Assert.Equal(file.ItemID, itemID);
        }

        [Fact]
        public void GetUniqueNameOfProject_IsTheRelativeProjectFile() {
            SolutionFixture fixture = SolutionFixture.Opened();
            IVsHierarchy lib = fixture.NodeOf(SolutionFixture.LibId).NestedHierarchy!;

            Assert.Equal(0, fixture.Solution.GetUniqueNameOfProject(lib, out string uniqueName));
            Assert.Equal("Lib\\Lib.csproj", uniqueName);
            Assert.Equal(0, fixture.Solution.GetProjectOfUniqueName(uniqueName, out IVsHierarchy? found));
            Assert.Same(lib, found);
        }

        [Fact]
        public void VirtualProject_IsEnumeratedOnlyWithTheVirtualFlags_AndIsNotSaved() {
            SolutionFixture fixture = SolutionFixture.Opened();
            VSHierarchy virtualProject = new("Generated");
            Guid any = Guid.Empty;

            Assert.Equal(0, fixture.Solution.AddVirtualProject(virtualProject, (uint)__VSADDVPFLAGS.ADDVP_AddToProjectWindow));
            fixture.Solution.GetProjectEnum((uint)__VSENUMPROJFLAGS.EPF_LOADEDINSOLUTION, ref any, out IEnumHierarchies loaded);
            fixture.Solution.GetProjectEnum((uint)__VSENUMPROJFLAGS.EPF_VIRTUALVISIBLEPROJECT, ref any, out IEnumHierarchies visible);

            Assert.Equal(2, SolutionFixture.Count(loaded));
            Assert.Equal(1, SolutionFixture.Count(visible));
            Assert.False(fixture.Solution.IsDirty);
            Assert.Equal(0, fixture.Solution.GetVirtualProjectFlags(virtualProject, out uint flags));
            Assert.Equal((uint)__VSADDVPFLAGS.ADDVP_AddToProjectWindow, flags);

            Assert.Equal(0, fixture.Solution.RemoveVirtualProject(virtualProject, 0));
            Assert.True(virtualProject.IsClosed);
            Assert.Null(fixture.Solution.FindProjectNode(virtualProject));
        }

        [Fact]
        public void UnadviseSolutionEvents_StopsNotifications() {
            SolutionFixture fixture = new();
            IVsSolution solution = fixture.Solution;

            Assert.Equal(0, solution.UnadviseSolutionEvents(fixture.EventsCookie));
            fixture.Solution.Open("/src/Demo.sln");

            Assert.Equal(0, fixture.Events.SolutionsOpened);
            Assert.NotEqual(0, solution.UnadviseSolutionEvents(fixture.EventsCookie));
        }

        #endregion

        /// <summary>
        /// The bare minimum of an EnvDTE project: a name.
        /// </summary>
        sealed class NamedProject : EnvDTE.Project {
            public NamedProject(string name) => Name = name;

            public string Name { get; set; }
            public string FileName => string.Empty;
            public bool IsDirty { get; set; }
            public EnvDTE.Projects Collection => null!;
            public EnvDTE.DTE DTE => null!;
            public string Kind => SolutionFixture.CSharp;
            public EnvDTE.ProjectItems ProjectItems => null!;
            public EnvDTE.Properties Properties => null!;
            public string UniqueName => Name;
            public object Object => this;
            public object get_Extender(string ExtenderName) => null!;
            public object ExtenderNames => Array.Empty<object>();
            public string ExtenderCATID => string.Empty;
            public string FullName => string.Empty;
            public bool Saved { get; set; }
            public EnvDTE.ConfigurationManager ConfigurationManager => null!;
            public EnvDTE.Globals Globals => null!;
            public EnvDTE.ProjectItem ParentProjectItem => null!;
            public EnvDTE.CodeModel CodeModel => null!;
            public void SaveAs(string NewFileName) { }
            public void Save(string FileName = "") { }
            public void Delete() { }
        }
    }
}
