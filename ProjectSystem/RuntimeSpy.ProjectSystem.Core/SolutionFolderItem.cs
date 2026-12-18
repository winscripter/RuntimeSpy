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
using System;
using System.Collections.Generic;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   An item of a solution folder's <see cref="EnvDTE.ProjectItems"/>. It is either a solution item (a
    ///   file listed in the folder) or the stand-in of a nested project or folder, reached through
    ///   <see cref="SubProject"/>.
    /// </para>
    /// </summary>
    public sealed class SolutionFolderItem : ProjectItem {
        readonly Solution solution;
        readonly SolutionItemNode node;
        DTEPropertyCollection? properties;

        internal SolutionFolderItem(Solution solution, SolutionItemNode node) : base(node) {
            this.solution = solution;
            this.node = node;
        }

        /// <summary>
        /// The node this item stands for.
        /// </summary>
        public SolutionItemNode Node => node;

        string FullPath => node.FilePath ?? string.Empty;

        /// <summary>
        /// Renames the file, or the nested project.
        /// </summary>
        protected override void RenameCore(string newName) {
            if (node.IsFile) {
                solution.RenameSolutionItem(node, newName);
            } else if (SubProject is { } project) {
                project.Name = newName;
            }
        }

        /// <summary>
        /// The file of a solution item; none for a nested project or folder.
        /// </summary>
        protected override IReadOnlyList<string> Files => node.IsFile ? new[] { FullPath } : Array.Empty<string>();

        protected override void SaveAsCore(string newFileName) => solution.SaveSolutionItemAs(node, newFileName);

        /// <summary>
        /// Saves the open document of the file, or the nested project.
        /// </summary>
        /// <param name="FileName">A new file name, or empty to save in place.</param>
        public override void Save(string FileName = "") {
            if (node.IsFile) {
                base.Save(FileName);
            } else {
                SubProject?.Save(FileName);
            }
        }

        /// <summary>
        /// Copies the file to a new path and points the solution item at the copy; for a nested project,
        /// saves the project under the new name.
        /// </summary>
        /// <param name="NewFileName">The new full path.</param>
        /// <returns>True when saved.</returns>
        public override bool SaveAs(string NewFileName) {
            if (node.IsFile) {
                return base.SaveAs(NewFileName);
            }
            SubProject?.SaveAs(NewFileName);
            return true;
        }

        public override ProjectItems Collection => ContainingProject.ProjectItems;

        public override EnvDTE.Properties Properties => properties ??= new DTEPropertyCollection(solution.DTE, this)
            .Add("FileName", () => node.Name)
            .Add("FullPath", () => FullPath);

        public override DTE DTE => solution.DTE;
        public override string Kind => EnvDTE.Constants.vsProjectItemKindSolutionItems;

        /// <summary>
        /// Solution items have no children; nested projects are reached through <see cref="SubProject"/>.
        /// </summary>
        public override ProjectItems ProjectItems => null!;

        public override object Object => SubProject ?? (object)this;

        /// <summary>
        /// The nested project or folder, or null for a solution item.
        /// </summary>
        public override EnvDTE.Project SubProject => node.IsFile ? null! : (node.ExternalObject as EnvDTE.Project)!;

        public override EnvDTE.Project ContainingProject => (EnvDTE.Project)node.Parent!.ExternalObject!;

        /// <summary>
        /// Removes the item from the solution, keeping the file.
        /// </summary>
        public override void Remove() => solution.RemoveNode(node, (uint)__VSDELETEITEMOPERATION.DELITEMOP_RemoveFromProject);

        /// <summary>
        /// Removes the item from the solution; for a solution item, the file is deleted too.
        /// </summary>
        public override void Delete() {
            uint operation = node.IsFile
                ? (uint)__VSDELETEITEMOPERATION.DELITEMOP_DeleteFromStorage
                : (uint)__VSDELETEITEMOPERATION.DELITEMOP_RemoveFromProject;
            solution.RemoveNode(node, operation);
        }
    }
}
