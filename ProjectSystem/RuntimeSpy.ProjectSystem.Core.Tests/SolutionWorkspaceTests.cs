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

using RuntimeSpy.VirtualMachine;
using Xunit;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class SolutionWorkspaceTests {
        static readonly UPath Repos = "/C/source/repos";

        readonly VMDisk disk = new();
        readonly SolutionWorkspace workspace;
        readonly SolutionExplorer explorer;

        public SolutionWorkspaceTests() {
            workspace = new SolutionWorkspace(disk, new RecordingUi());
            explorer = new SolutionExplorer(new HierarchySolutionViewFactory(workspace.Solution));
        }

        HierarchySolutionView View => (HierarchySolutionView)explorer.SolutionView;

        /// <summary>
        /// The visible items as indented text, one per line.
        /// </summary>
        string[] Tree() {
            List<string> lines = new();
            foreach (HierarchyItem item in View.VisibleItems) {
                Add(item, 0);
            }
            return lines.ToArray();

            void Add(HierarchyItem item, int depth) {
                lines.Add(new string(' ', depth) + item.Name);
                foreach (HierarchyItem child in item.Children) {
                    Add(child, depth + 1);
                }
            }
        }

        #region Creating, saving and opening

        [Fact]
        public void CreateBlankSolution_WritesTheFileAndShowsItInSolutionExplorer() {
            Assert.Empty(View.VisibleItems);
            Assert.Equal(SolutionExplorerViewMode.Empty, explorer.ViewMode);

            workspace.CreateBlankSolution(Repos, "My.App");

            Assert.True(disk.FileSystem.FileExists("/C/source/repos/My.App/My.App.sln"));
            Assert.Contains("Microsoft Visual Studio Solution File", disk.FileSystem.ReadAllText("/C/source/repos/My.App/My.App.sln"));
            Assert.True(workspace.IsOpen);
            Assert.False(workspace.Solution.IsDirty);
            Assert.True(disk.UsedBytes > 0);
            Assert.Equal(SolutionExplorerViewMode.SolutionView, explorer.ViewMode);
            Assert.Equal(new[] { "Solution 'My.App' (0 of 0 projects)" }, Tree());
        }

        [Fact]
        public void CreateBlankSolution_DoesNotReplaceAnExistingSolution_WhateverTheCasing() {
            workspace.CreateBlankSolution(Repos, "App");
            workspace.CloseWithoutSaving();

            Assert.Throws<IOException>(() => workspace.CreateBlankSolution(Repos, "APP"));
            Assert.False(disk.FileSystem.DirectoryExists("/C/source/repos/APP"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("a/b")]
        [InlineData("..")]
        [InlineData("con")]
        public void CreateBlankSolution_RejectsInvalidNames(string name) {
            Assert.Throws<ArgumentException>(() => workspace.CreateBlankSolution(Repos, name));
            Assert.False(workspace.IsOpen);
        }

        [Fact]
        public void CreateBlankSolution_WithUnsavedChanges_KeepsTheOpenSolution() {
            workspace.CreateBlankSolution(Repos, "One");
            workspace.AddSolutionFolder(null);

            Assert.Throws<InvalidOperationException>(() => workspace.CreateBlankSolution(Repos, "Two"));
            Assert.Equal("One", workspace.Solution.SolutionName);
            Assert.False(disk.FileSystem.DirectoryExists("/C/source/repos/Two"));
        }

        [Fact]
        public void CreateBlankSolution_OnAFullDisk_Fails() {
            SolutionWorkspace small = new(new VMDisk(VMDisk.ClusterSize), new RecordingUi());

            Assert.Throws<IOException>(() => small.CreateBlankSolution(Repos, "App"));
            Assert.False(small.IsOpen);
        }

        [Fact]
        public async Task SavedFoldersAndItems_AreThereWhenTheSolutionIsOpenedAgain() {
            workspace.CreateBlankSolution(Repos, "App");
            SolutionItemNode docs = workspace.AddSolutionFolder(null, "docs");
            SolutionItemNode inner = workspace.AddSolutionFolder(docs, "inner");
            workspace.AddNewItem(inner, "readme.md");
            await workspace.SaveAsync();
            string[] saved = Tree();

            workspace.CloseWithoutSaving();
            Assert.Empty(View.VisibleItems);
            await workspace.OpenAsync("/C/source/repos/App/App.sln");

            Assert.Equal(new[] { "Solution 'App' (0 of 0 projects)", " docs", "  inner", "   readme.md" }, saved);
            Assert.Equal(saved, Tree());
        }

        /// <summary>
        /// The browser has one thread, and waiting for a task that has not completed throws there. The
        /// synchronous EnvDTE and IVsSolution methods wait for these tasks.
        /// </summary>
        [Theory]
        [InlineData(".sln")]
        [InlineData(".slnx")]
        public void SavingAndOpening_CompleteWithoutYielding(string extension) {
            workspace.CreateBlankSolution(Repos, "App");
            workspace.AddNewItem(workspace.AddSolutionFolder(null, "docs"), "readme.md");
            string file = "/C/source/repos/App/Copy" + extension;
            workspace.Solution.SaveAs(file);

            Assert.True(workspace.SaveAsync().IsCompletedSuccessfully);
            Assert.True(workspace.OpenAsync(file).IsCompletedSuccessfully);
        }

        #endregion

        #region Folders and items

        [Fact]
        public void AddSolutionFolder_PicksAFreeNameAndNestsInTheSelectedFolder() {
            workspace.CreateBlankSolution(Repos, "App");

            SolutionItemNode first = workspace.AddSolutionFolder(null);
            workspace.AddSolutionFolder(workspace.Solution.VSHierarchy.Root);
            SolutionItemNode item = workspace.AddNewItem(first, "a.txt");
            workspace.AddSolutionFolder(item);

            Assert.Equal(new[] { "Solution 'App' (0 of 0 projects)", " NewFolder1", "  NewFolder1", "  a.txt", " NewFolder2" }, Tree());
            Assert.True(workspace.Solution.IsDirty);
        }

        [Fact]
        public void AddNewItem_AtTheTop_GoesToTheSolutionItemsFolder() {
            workspace.CreateBlankSolution(Repos, "App");

            workspace.AddNewItem(null, "b.txt");
            workspace.AddNewItem(null, "a.txt");

            Assert.True(disk.FileSystem.FileExists("/C/source/repos/App/a.txt"));
            Assert.Equal(new[] { "Solution 'App' (0 of 0 projects)", " Solution Items", "  a.txt", "  b.txt" }, Tree());
        }

        [Fact]
        public void AddNewItem_DoesNotOverwriteAFile() {
            workspace.CreateBlankSolution(Repos, "App");
            disk.FileSystem.WriteAllText("/C/source/repos/App/notes.txt", "keep");

            Assert.Throws<IOException>(() => workspace.AddNewItem(null, "NOTES.txt"));
            Assert.Equal("keep", disk.FileSystem.ReadAllText("/C/source/repos/App/notes.txt"));
        }

        [Fact]
        public void AddExistingItem_Twice_Fails() {
            workspace.CreateBlankSolution(Repos, "App");
            disk.FileSystem.WriteAllText("/C/shared.txt", "x");

            SolutionItemNode node = workspace.AddExistingItem(null, "/C/shared.txt");

            Assert.Equal("/C/shared.txt", node.FilePath);
            Assert.Throws<InvalidOperationException>(() => workspace.AddExistingItem(null, "/C/shared.txt"));
        }

        [Fact]
        public async Task Rename_MovesTheFile_InEveryFolderThatListsIt() {
            workspace.CreateBlankSolution(Repos, "App");
            SolutionItemNode a = workspace.AddSolutionFolder(null, "a");
            SolutionItemNode b = workspace.AddSolutionFolder(null, "b");
            SolutionItemNode item = workspace.AddNewItem(a, "old.txt");
            workspace.AddExistingItem(b, "/C/source/repos/App/old.txt");

            workspace.Rename(item, "new.txt");
            workspace.Rename(a, "z");
            await workspace.SaveAsync();
            await workspace.OpenAsync("/C/source/repos/App/App.sln");

            Assert.True(disk.FileSystem.FileExists("/C/source/repos/App/new.txt"));
            Assert.False(disk.FileSystem.FileExists("/C/source/repos/App/old.txt"));
            Assert.Equal(new[] { "Solution 'App' (0 of 0 projects)", " b", "  new.txt", " z", "  new.txt" }, Tree());
        }

        [Fact]
        public void Rename_TellsOpenEditorsAboutTheFile_ButDoesNotTouchItsWriteTime() {
            workspace.CreateBlankSolution(Repos, "App");
            SolutionItemNode folder = workspace.AddSolutionFolder(null, "a");
            SolutionItemNode item = workspace.AddNewItem(folder, "old.txt");
            DateTime written = new(2026, 1, 2, 3, 4, 5);
            disk.FileSystem.SetLastWriteTime(item.FilePath!, written);
            List<(UPath, UPath)> renames = new();
            workspace.FileRenamed += (oldPath, newPath) => renames.Add((oldPath, newPath));

            workspace.Rename(item, "new.txt");
            workspace.Rename(folder, "z");      // not a file: nothing moves

            Assert.Equal(new[] { ((UPath)"/C/source/repos/App/old.txt", (UPath)"/C/source/repos/App/new.txt") }, renames);
            // Editors compare this to find out whether something else changed the file.
            Assert.Equal(written, disk.FileSystem.GetLastWriteTime("/C/source/repos/App/new.txt"));
        }

        [Fact]
        public void Rename_ToATakenName_ChangesNothing() {
            workspace.CreateBlankSolution(Repos, "App");
            SolutionItemNode a = workspace.AddSolutionFolder(null, "a");
            workspace.AddSolutionFolder(null, "b");
            SolutionItemNode item = workspace.AddNewItem(a, "one.txt");
            workspace.AddNewItem(a, "two.txt");

            Assert.Throws<InvalidOperationException>(() => workspace.Rename(a, "B"));
            Assert.Throws<IOException>(() => workspace.Rename(item, "TWO.txt"));
            workspace.Rename(a, "A");       // only the casing changes

            Assert.Equal(new[] { "Solution 'App' (0 of 0 projects)", " A", "  one.txt", "  two.txt", " b" }, Tree());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Remove_DeletesTheFileOnlyWhenAsked(bool deleteFile) {
            workspace.CreateBlankSolution(Repos, "App");
            SolutionItemNode item = workspace.AddNewItem(null, "a.txt");
            // Draw on every change, as the UI does, to catch the item being drawn while it is removed.
            string[] drawn = Tree();
            View.PropertyChanged += (_, _) => drawn = Tree();

            workspace.Remove(item, deleteFile);

            Assert.Equal(!deleteFile, disk.FileSystem.FileExists("/C/source/repos/App/a.txt"));
            Assert.Equal(new[] { "Solution 'App' (0 of 0 projects)", " Solution Items" }, drawn);
        }

        #endregion

        #region The view

        [Fact]
        public void Search_KeepsTheParentsOfMatches() {
            workspace.CreateBlankSolution(Repos, "App");
            workspace.AddNewItem(workspace.AddSolutionFolder(null, "docs"), "readme.md");
            workspace.AddSolutionFolder(null, "other");

            View.Search("READ");
            Assert.Equal(new[] { "Solution 'App' (0 of 0 projects)", " docs", "  readme.md" }, Tree());

            View.Search("nothing like this");
            Assert.Single(View.VisibleItems);

            View.Search("");
            Assert.Equal(4, Tree().Length);
        }

        [Fact]
        public void ScopeToThis_ShowsOneFolder_UntilItIsRemoved() {
            workspace.CreateBlankSolution(Repos, "App");
            SolutionItemNode docs = workspace.AddSolutionFolder(null, "docs");
            workspace.AddNewItem(docs, "readme.md");

            View.ScopeToThis(View.VisibleItems[0].Children[0]);
            Assert.True(View.IsScoped);
            Assert.Equal(new[] { "docs", " readme.md" }, Tree());

            workspace.Remove(docs);
            Assert.Equal(new[] { "Solution 'App' (0 of 0 projects)" }, Tree());
            Assert.False(View.IsScoped);
        }

        [Fact]
        public void CollapseAll_LeavesTheSolutionExpanded() {
            workspace.CreateBlankSolution(Repos, "App");
            SolutionItemNode docs = workspace.AddSolutionFolder(null, "docs");
            workspace.AddNewItem(docs, "readme.md");
            Assert.True(docs.IsExpanded);

            View.CollapseAll();

            Assert.True(View.VisibleItems[0].IsExpanded);
            Assert.False(View.VisibleItems[0].Children[0].IsExpanded);
        }

        #endregion

        #region Templates and paths

        [Fact]
        public async Task Templates_CanBeSearched_AndCreateASolution() {
            NewProjectTemplateCatalog catalog = new();

            Assert.Empty(catalog.Search("blank android"));
            NewProjectTemplate template = Assert.Single(catalog.Search("SOLUTION blank"));
            Assert.Equal("Solution1", NewProjectTemplateCatalog.SuggestName(template, disk.FileSystem, Repos));
            await template.CreateAsync(workspace, Repos, "Solution1");

            Assert.True(workspace.IsOpen);
            Assert.Equal("Solution2", NewProjectTemplateCatalog.SuggestName(template, disk.FileSystem, Repos));
        }

        [Fact]
        public void StoragePaths_TakeTheCasingOnTheDisk() {
            disk.FileSystem.CreateDirectory("/C/Source/Repos");

            UPath path = StoragePaths.Parse(disk.FileSystem, "c:\\source/repos\\New");

            Assert.Equal("/C/Source/Repos/New", path.FullName);
            Assert.Equal("C:\\Source\\Repos\\New", StoragePaths.ToDisplay(path));
            Assert.Equal("C:\\", StoragePaths.ToDisplay(StoragePaths.Parse(disk.FileSystem, "C:")));
        }

        [Theory]
        [InlineData("source")]
        [InlineData("D:\\x")]
        [InlineData("C:x")]
        [InlineData("C:\\a\\..\\..\\b")]
        public void StoragePaths_RejectWhatIsNotAPathOnTheDrive(string text) {
            Assert.Throws<ArgumentException>(() => StoragePaths.Parse(disk.FileSystem, text));
        }

        #endregion
    }
}
