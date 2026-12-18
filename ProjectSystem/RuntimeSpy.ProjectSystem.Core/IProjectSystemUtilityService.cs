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
    }
}
