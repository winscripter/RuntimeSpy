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
using System;
using System.Collections.Generic;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   UI the project system needs from the host. There are no modal dialogs in RuntimeSpy: each method
    ///   shows a window and returns straight away, and the choice of the user arrives later through a callback.
    /// </para>
    /// </summary>
    public interface IProjectSystemUtilityService {
        void ShowSaveAllChanges(IEnumerable<VSHierarchyNode> unsavedFilesAndProjects, Action onSave, Action onDontSave, Action onCancel);

        /// <summary>
        /// Shows the New Project dialog.
        /// </summary>
        /// <param name="title">The dialog title, or null for the default.</param>
        /// <param name="templateDirectory">The template folder to show first, or null.</param>
        /// <param name="expand">The template tree node to expand, or null.</param>
        /// <param name="select">The template tree node to select, or null.</param>
        /// <param name="flags">__VSCREATENEWPROJVIADLGEXFLAGS, or 0.</param>
        /// <param name="onCreate">Called with the template file, the destination folder and the project name.</param>
        void ShowNewProjectDialog(string? title, string? templateDirectory, string? expand, string? select, uint flags, Action<string, string, string> onCreate);

        /// <summary>
        /// Shows the Open Solution dialog.
        /// </summary>
        /// <param name="startDirectory">The folder to start in, or null.</param>
        /// <param name="defaultToAllProjectsFilter">Whether the file filter starts on "All Project Files".</param>
        /// <param name="onOpen">Called with the chosen solution or project file.</param>
        void ShowOpenSolutionDialog(string? startDirectory, bool defaultToAllProjectsFilter, Action<string> onOpen);

        /// <summary>
        /// Shows the dialog used to add an existing project.
        /// </summary>
        /// <param name="title">The dialog title, or null for the default.</param>
        /// <param name="startDirectory">The folder to start in, or null.</param>
        /// <param name="preferredProjectType">The project type to filter on first, or <see cref="Guid.Empty"/>.</param>
        /// <param name="onSelected">Called with the chosen project file.</param>
        void ShowBrowseForProject(string? title, string? startDirectory, Guid preferredProjectType, Action<string> onSelected);

        /// <summary>
        /// Shows the Add New Item / Add Existing Item window.
        /// </summary>
        /// <param name="options">What to show, and which project the items go to.</param>
        /// <param name="onAdd">Called with what the user chose; the dialog then adds it to the project.</param>
        void ShowAddProjectItemDialog(AddProjectItemDialogOptions options, Action<AddProjectItemDialogResult> onAdd);

        /// <summary>
        /// Opens a document in an editor (or brings its window forward if it is open already).
        /// </summary>
        /// <param name="path">The full path of the file.</param>
        /// <param name="editorType">The editor to use, or <see cref="Guid.Empty"/> for the default one.</param>
        /// <param name="physicalView">The physical view, or null.</param>
        /// <param name="logicalView">The logical view (LOGVIEWID_*), or <see cref="Guid.Empty"/> for the primary one.</param>
        /// <returns>The window frame of the document, or null if it could not be opened.</returns>
        IVsWindowFrame? OpenDocument(string path, Guid editorType, string? physicalView, Guid logicalView);
    }

    /// <summary>
    /// What the Add Item window shows, and where the chosen items go.
    /// </summary>
    public sealed class AddProjectItemDialogOptions {
        public AddProjectItemDialogOptions(IVsProject project, uint itemID) {
            Project = project;
            ItemID = itemID;
        }

        /// <summary>
        /// The project the items are added to.
        /// </summary>
        public IVsProject Project { get; }

        /// <summary>
        /// The folder item of the project the items are added to.
        /// </summary>
        public uint ItemID { get; }

        /// <summary>
        /// The project type, for choosing which templates to show.
        /// </summary>
        public Guid ProjectType { get; init; }

        /// <summary>
        /// __VSADDITEMFLAGS: whether to add new or existing items, multi-select, the name field...
        /// </summary>
        public uint Flags { get; init; }

        public string? Title { get; init; }
        public string? TreeViewTitle { get; init; }
        public string? HelpTopic { get; init; }

        /// <summary>
        /// The template tree node to expand, or null.
        /// </summary>
        public string? Expand { get; init; }

        /// <summary>
        /// The template (or tree node) to select, or null.
        /// </summary>
        public string? Select { get; init; }

        /// <summary>
        /// The folder to start in, for existing items.
        /// </summary>
        public string? Location { get; init; }

        /// <summary>
        /// The file filter, for existing items.
        /// </summary>
        public string? FileFilter { get; init; }

        /// <summary>
        /// The language of the templates to show (web items), or null.
        /// </summary>
        public string? Language { get; init; }

        /// <summary>
        /// Lets the project hide templates and categories. The window asks it about each one.
        /// </summary>
        public IVsFilterAddProjectItemDlg? ItemFilter { get; init; }
    }

    /// <summary>
    /// What the user chose in the Add Item window.
    /// </summary>
    public sealed class AddProjectItemDialogResult {
        AddProjectItemDialogResult(string? templateFile, string? itemName, IReadOnlyList<string> files, bool linkToFiles) {
            TemplateFile = templateFile;
            ItemName = itemName;
            Files = files;
            LinkToFiles = linkToFiles;
        }

        /// <summary>
        /// A new item made from a template.
        /// </summary>
        /// <param name="templateFile">The template (.vstemplate, .zip or a plain file to copy).</param>
        /// <param name="itemName">The name of the new item.</param>
        /// <returns>The result.</returns>
        public static AddProjectItemDialogResult NewItem(string templateFile, string itemName) => new(templateFile, itemName, Array.Empty<string>(), false);

        /// <summary>
        /// Existing files, copied into the project or linked.
        /// </summary>
        /// <param name="files">The files.</param>
        /// <param name="linkToFiles">True to link to them instead of copying them.</param>
        /// <returns>The result.</returns>
        public static AddProjectItemDialogResult ExistingItems(IReadOnlyList<string> files, bool linkToFiles = false) => new(null, null, files, linkToFiles);

        public string? TemplateFile { get; }
        public string? ItemName { get; }
        public IReadOnlyList<string> Files { get; }
        public bool LinkToFiles { get; }
        public bool IsNewItem => TemplateFile is not null;
    }
}
