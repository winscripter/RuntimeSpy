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
using Xunit;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class SolutionPersistenceTests {
        [Fact]
        public void SaveAs_Slnx_ThenReopen_KeepsProjectsFoldersAndItems() {
            SolutionFixture fixture = SolutionFixture.Opened();

            fixture.Solution.SaveAs("/src/Demo.slnx");
            fixture.Solution.Close();
            fixture.Solution.Open("/src/Demo.slnx");

            Assert.Equal(2, fixture.Solution.ProjectNodes.Count());
            Assert.True(fixture.Solution.TryGetChildFolderNode("Libs", out VSHierarchyNode? libs));
            Assert.Same(libs, fixture.Solution.FindProjectNodeByFile("/src/Lib/Lib.csproj")!.Parent);
            Assert.Contains(libs!.Children, x => x.Name == "readme.md");
            Assert.All(fixture.Solution.ProjectNodes, x => Assert.Null(x.ProjectUnloadStatus));
        }

        [Fact]
        public void SaveAs_Slnx_GivesPathDerivedIdsThatStayTheSameOnReopen() {
            SolutionFixture fixture = SolutionFixture.Opened();
            SolutionItemNode lib = fixture.NodeOf(SolutionFixture.LibId);

            fixture.Solution.SaveAs("/src/Demo.slnx");
            Guid idAfterSave = lib.ProjectID;
            lib.NestedHierarchy!.GetGuidProperty(0xFFFFFFFE, (int)__VSHPROPID.VSHPROPID_ProjectIDGuid, out Guid idInHierarchy);
            fixture.Solution.Close();
            fixture.Solution.Open("/src/Demo.slnx");

            Assert.NotEqual(SolutionFixture.LibId, idAfterSave);
            Assert.Equal(idAfterSave, idInHierarchy);
            Assert.Equal(idAfterSave, fixture.Solution.FindProjectNodeByFile("/src/Lib/Lib.csproj")!.ProjectID);
        }

        [Fact]
        public void Save_Sln_KeepsExplicitProjectIds() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.Solution.AddSolutionFolder("Touch");

            fixture.Solution.SaveSolutionFile();
            fixture.Solution.Close();
            fixture.Solution.Open("/src/Demo.sln");

            Assert.NotNull(fixture.Solution.FindProjectNode(SolutionFixture.LibId));
            Assert.NotNull(fixture.Solution.FindProjectNode(SolutionFixture.AppId));
        }

        [Fact]
        public void SaveAs_IntoAnotherFolder_RewritesRelativePaths() {
            SolutionFixture fixture = SolutionFixture.Opened();

            fixture.Solution.SaveAs("/elsewhere/Moved.sln");
            fixture.Solution.Close();
            fixture.Solution.Open("/elsewhere/Moved.sln");

            Assert.NotNull(fixture.Solution.FindProjectNodeByFile("/src/App/App.csproj"));
            Assert.NotNull(fixture.Solution.FindProjectNodeByFile("/src/Lib/Lib.csproj"));
            Assert.Contains("..\\src\\App\\App.csproj", fixture.FileSystem.ReadAllText("/elsewhere/Moved.sln"));
            fixture.Solution.TryGetChildFolderNode("Libs", out VSHierarchyNode? libs);
            Assert.Contains(libs!.Children.OfType<SolutionItemNode>(), x => x.FilePath == "/src/readme.md");
        }

        [Fact]
        public void Changes_AreWrittenOnlyWhenSaved() {
            SolutionFixture fixture = SolutionFixture.Opened();
            string before = fixture.FileSystem.ReadAllText("/src/Demo.sln");
            fixture.Solution.RemoveNode(fixture.NodeOf(SolutionFixture.AppId));

            Assert.Equal(before, fixture.FileSystem.ReadAllText("/src/Demo.sln"));

            fixture.Solution.SaveSolutionFile();
            fixture.Solution.Close();
            fixture.Solution.Open("/src/Demo.sln");

            Assert.Null(fixture.Solution.FindProjectNode(SolutionFixture.AppId));
            Assert.NotNull(fixture.Solution.FindProjectNode(SolutionFixture.LibId));
        }

        [Fact]
        public void CreateSolution_WritesAnEmptySolution() {
            SolutionFixture fixture = new();

            Assert.Equal(0, fixture.Solution.CreateSolution("/fresh", "Fresh", 0));

            Assert.True(fixture.Solution.IsOpen);
            Assert.True(fixture.FileSystem.FileExists("/fresh/Fresh.sln"));
            Assert.Equal("/fresh/Fresh.sln", fixture.Solution.FullName);
            Assert.Equal(1, fixture.Events.SolutionsOpened);
        }

        [Fact]
        public void CreateSolution_Temporary_IsNotWrittenUntilSaved() {
            SolutionFixture fixture = new();

            fixture.Solution.CreateSolution("/fresh", "Fresh", (uint)__VSCREATESOLUTIONFLAGS.CSF_TEMPORARY);

            Assert.False(fixture.FileSystem.FileExists("/fresh/Fresh.sln"));
            Assert.True(fixture.Solution.IsTemporary);
            fixture.Solution.GetProperty((int)__VSPROPID.VSPROPID_IsSolutionSaveAsRequired, out object saveAsRequired);
            Assert.Equal(true, saveAsRequired);

            fixture.Solution.SaveSolutionFile();

            Assert.True(fixture.FileSystem.FileExists("/fresh/Fresh.sln"));
            Assert.False(fixture.Solution.IsTemporary);
        }

        [Fact]
        public void CreateSolution_DoesNotOverwriteWithoutTheFlag() {
            SolutionFixture fixture = new();

            Assert.Equal(unchecked((int)0x80070050), fixture.Solution.CreateSolution("/src", "Demo", 0));
            Assert.Equal(0, fixture.Solution.CreateSolution("/src", "Demo", (uint)__VSCREATESOLUTIONFLAGS.CSF_OVERWRITE));
        }

        [Fact]
        public void Open_ProjectFile_CreatesATemporarySolutionAroundIt() {
            SolutionFixture fixture = new();

            fixture.Solution.Open("/src/App/App.csproj");

            Assert.True(fixture.Solution.IsTemporary);
            Assert.Equal("/src/App/App.sln", fixture.Solution.FullName);
            Assert.NotNull(fixture.Solution.FindProjectNodeByFile("/src/App/App.csproj"));
        }

        [Fact]
        public void Open_WhileAnotherSolutionHasUnsavedChanges_Throws() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.Solution.AddSolutionFolder("Unsaved");

            Assert.Throws<InvalidOperationException>(() => fixture.Solution.Open("/src/Demo.sln"));
            Assert.True(fixture.Solution.IsOpen);
        }

        [Fact]
        public void Close_SaveFirstWithNothingToSave_ClosesStraightAway() {
            SolutionFixture fixture = SolutionFixture.Opened();

            fixture.Solution.Close(SaveFirst: true);

            Assert.False(fixture.Solution.IsOpen);
            Assert.Null(fixture.Ui.LastUnsaved);
            Assert.Equal(1, fixture.Solution.UserOptionsWritten);
        }

        [Fact]
        public void Close_SaveFirstWithChanges_AsksAndSavesTheSolution() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.Solution.AddSolutionFolder("Added");

            fixture.Solution.Close(SaveFirst: true);

            Assert.Contains(fixture.Solution.VSHierarchy.Root, fixture.Ui.LastUnsaved!);
            Assert.False(fixture.Solution.IsOpen);
            Assert.Contains("Added", fixture.FileSystem.ReadAllText("/src/Demo.sln"));
        }

        [Fact]
        public void Close_ClosesEveryProjectAndEmptiesTheSolution() {
            SolutionFixture fixture = SolutionFixture.Opened();
            VSHierarchy app = (VSHierarchy)fixture.NodeOf(SolutionFixture.AppId).NestedHierarchy!;

            fixture.Solution.Close();

            Assert.True(app.IsClosed);
            Assert.Empty(fixture.Solution.ProjectNodes);
            Assert.Equal(1, fixture.Events.SolutionsClosed);
        }

        [Fact]
        public void Globals_PersistedVariable_SurvivesSaveAndReopen() {
            SolutionFixture fixture = SolutionFixture.Opened();
            EnvDTE.Globals globals = fixture.Solution.Globals;

            globals["Answer"] = "42";
            globals["Scratch"] = "temp";
            globals.set_VariablePersists("Answer", true);
            fixture.Solution.SaveSolutionFile();
            fixture.Solution.Close();
            fixture.Solution.Open("/src/Demo.sln");

            Assert.Equal("42", fixture.Solution.Globals["Answer"]);
            Assert.True(fixture.Solution.Globals.get_VariablePersists("Answer"));
            Assert.False(fixture.Solution.Globals.get_VariableExists("Scratch"));
        }

        [Fact]
        public void Globals_PersistedVariable_SurvivesConversionToSlnx() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.Solution.Globals["Answer"] = "42";
            fixture.Solution.Globals.set_VariablePersists("Answer", true);

            fixture.Solution.SaveAs("/src/Demo.slnx");
            fixture.Solution.Close();
            fixture.Solution.Open("/src/Demo.slnx");

            Assert.Equal("42", fixture.Solution.Globals["Answer"]);
        }

        [Fact]
        public void SaveSolutionElement_SkipSolution_LeavesTheFileAlone() {
            SolutionFixture fixture = SolutionFixture.Opened();
            fixture.Solution.AddSolutionFolder("Pending");

            Assert.Equal(0, fixture.Solution.SaveSolutionElement((uint)__VSSLNSAVEOPTIONS.SLNSAVEOPT_SkipSolution, null!, 0));
            Assert.DoesNotContain("Pending", fixture.FileSystem.ReadAllText("/src/Demo.sln"));

            Assert.Equal(0, fixture.Solution.SaveSolutionElement((uint)__VSSLNSAVEOPTIONS.SLNSAVEOPT_SaveIfDirty, null!, 0));
            Assert.Contains("Pending", fixture.FileSystem.ReadAllText("/src/Demo.sln"));
        }
    }
}
