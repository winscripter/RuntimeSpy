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
using Xunit;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class AddItemDialogTests {
        [Fact]
        public void AddProjectItemDlg_ShowsTheWindow_AndRunsTheTemplateWizardForANewItem() {
            SolutionFixture fixture = SolutionFixture.Opened();
            FakeProject app = (FakeProject)fixture.NodeOf(SolutionFixture.AppId).NestedHierarchy!;
            IVsAddProjectItemDlg dialog = new AddProjectItemDlg(fixture.Ui, fixture.Solution);
            Guid type = Guid.Parse(SolutionFixture.CSharp);
            string location = "/src/App";
            string filter = "*.cs";
            uint flags = (uint)__VSADDITEMFLAGS.VSADDITEM_AddNewItems;

            int hr = dialog.AddProjectItemDlg(0xFFFFFFFE, ref type, app, flags, "Visual C#", "Class", ref location, ref filter, out int dontShowAgain);

            Assert.Equal(0, hr);
            Assert.Equal(0, dontShowAgain);
            AddProjectItemDialogOptions options = fixture.Ui.LastAddItemOptions!;
            Assert.Same(app, options.Project);
            Assert.Equal("Class", options.Select);
            Assert.Equal(flags, options.Flags);
            Assert.NotNull(options.ItemFilter);
            Assert.Empty(app.AddedItems);

            fixture.Ui.LastOnAdd!(AddProjectItemDialogResult.NewItem("/templates/Class.vstemplate", "Widget.cs"));

            (VSADDITEMOPERATION operation, string? name, string[] files) = Assert.Single(app.AddedItems);
            Assert.Equal(VSADDITEMOPERATION.VSADDITEMOP_RUNWIZARD, operation);
            Assert.Equal("Widget.cs", name);
            Assert.Equal(new[] { "/templates/Class.vstemplate" }, files);
        }

        [Fact]
        public void ExistingItems_AreLinkedOrCopiedAsChosen() {
            SolutionFixture fixture = SolutionFixture.Opened();
            FakeProject app = (FakeProject)fixture.NodeOf(SolutionFixture.AppId).NestedHierarchy!;
            AddProjectItemDlg dialog = new(fixture.Ui, fixture.Solution);
            Guid id = SolutionFixture.AppId;
            string location = string.Empty;
            string filter = string.Empty;

            dialog.AddProjectItemDlgRemotable(0xFFFFFFFE, ref id, (uint)__VSADDITEMFLAGS.VSADDITEM_AddExistingItems, "Add", null!, null!, null!, null!, ref location, ref filter, out _);
            fixture.Ui.LastOnAdd!(AddProjectItemDialogResult.ExistingItems(new[] { "/src/readme.md" }, linkToFiles: true));

            Assert.Equal(VSADDITEMOPERATION.VSADDITEMOP_LINKTOFILE, Assert.Single(app.AddedItems).Operation);
            Assert.Equal(Guid.Parse(SolutionFixture.CSharp), fixture.Ui.LastAddItemOptions!.ProjectType);
        }

        [Fact]
        public void AddExistingProjectItems_AddsWithoutAWindow() {
            SolutionFixture fixture = SolutionFixture.Opened();
            FakeProject app = (FakeProject)fixture.NodeOf(SolutionFixture.AppId).NestedHierarchy!;
            AddProjectItemDlg dialog = new(fixture.Ui);
            Guid type = Guid.Empty;
            Guid editor = Guid.Empty;
            Guid view = Guid.Empty;

            int hr = dialog.AddExistingProjectItems(0xFFFFFFFE, ref type, app, 0, ref editor, null!, ref view, 2, new[] { "/a.cs", "/b.cs", "/ignored.cs" });

            Assert.Equal(0, hr);
            Assert.Equal(new[] { "/a.cs", "/b.cs" }, Assert.Single(app.AddedItems).Files);
            Assert.Null(fixture.Ui.LastAddItemOptions);
        }

        [Fact]
        public void WebReferences_AreNotAvailableOffline() {
            AddProjectItemDlg dialog = new(new RecordingUi());

            Assert.Equal(unchecked((int)0x80004001), dialog.AddWebReferenceDlg(out string url, out int cancelled));
            Assert.Equal(1, cancelled);
            Assert.Equal(string.Empty, url);
        }

        [Fact]
        public void RemotableWithAnUnknownProject_Throws() {
            SolutionFixture fixture = SolutionFixture.Opened();
            AddProjectItemDlg dialog = new(fixture.Ui, fixture.Solution);
            Guid id = Guid.NewGuid();
            string location = string.Empty;
            string filter = string.Empty;

            Assert.Throws<ArgumentException>(() => dialog.AddProjectItemDlgRemotable(0, ref id, 0, null!, null!, null!, null!, null!, ref location, ref filter, out _));
        }
    }

    public class NullCodeModelTests {
        [Fact]
        public void IsEmpty_AndRefusesToAddCode() {
            NullCodeModel model = new(null!, null!, CodeModelLanguageConstants.vsCMLanguageCSharp);

            Assert.Equal(0, model.CodeElements.Count);
            Assert.Null(model.CodeTypeFromFullName("System.String"));
            Assert.Throws<NotSupportedException>(() => model.AddClass("Foo", null!, null!, null!, null!));
            Assert.True(model.IsCaseSensitive);
        }

        [Fact]
        public void IsValidID_FollowsTheIdentifierRules() {
            NullCodeModel model = new(null!, null!);

            Assert.True(model.IsValidID("_foo1"));
            Assert.False(model.IsValidID("1foo"));
            Assert.False(model.IsValidID("foo-bar"));
            Assert.False(model.IsValidID(string.Empty));
        }

        [Fact]
        public void VisualBasic_IsCaseInsensitive() {
            Assert.False(new NullCodeModel(null!, null!, CodeModelLanguageConstants.vsCMLanguageVB).IsCaseSensitive);
        }
    }
}
