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
using System.IO;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   An item of a solution folder's <see cref="ProjectItems"/>. It is either a solution item (a file
    ///   listed in the folder) or the stand-in of a nested project or folder, reached through
    ///   <see cref="SubProject"/>.
    /// </para>
    /// <para>
    ///   Opening a file and finding its document go through the DTE (ItemOperations and Documents), so
    ///   they work once the host's DTE implements them.
    /// </para>
    /// </summary>
    public sealed class SolutionFolderItem : ProjectItem {
        readonly Solution solution;
        readonly SolutionItemNode node;
        DTEPropertyCollection? properties;
        bool dirty;

        internal SolutionFolderItem(Solution solution, SolutionItemNode node) {
            this.solution = solution;
            this.node = node;
        }

        /// <summary>
        /// The node this item stands for.
        /// </summary>
        public SolutionItemNode Node => node;

        string FullPath => node.FilePath ?? string.Empty;

        /// <summary>
        /// The name of the file or of the nested project. Setting it renames the file, or the project.
        /// </summary>
        public string Name {
            get => node.Name;
            set {
                if (node.IsFile) {
                    solution.RenameSolutionItem(node, value);
                } else if (SubProject is { } project) {
                    project.Name = value;
                }
            }
        }

        public short FileCount => node.IsFile ? (short)1 : (short)0;

        /// <summary>
        /// The full path of the file. Index 0 and 1 are accepted, since callers use both.
        /// </summary>
        /// <param name="index">The file index.</param>
        /// <returns>The full path.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not 0 or 1, or the item has no file.</exception>
        public string get_FileNames(short index) {
            if ((index != 0 && index != 1) || !node.IsFile) {
                throw new ArgumentOutOfRangeException(nameof(index));
            }
            return FullPath;
        }

        public bool IsDirty {
            get => dirty;
            set => dirty = value;
        }

        public bool Saved {
            get => !dirty;
            set => dirty = !value;
        }

        public ProjectItems Collection => ContainingProject.ProjectItems;

        public EnvDTE.Properties Properties => properties ??= new DTEPropertyCollection(solution.DTE, this)
            .Add("FileName", () => node.Name)
            .Add("FullPath", () => FullPath);

        public DTE DTE => solution.DTE;
        public string Kind => EnvDTE.Constants.vsProjectItemKindSolutionItems;

        /// <summary>
        /// Solution items have no children; nested projects are reached through <see cref="SubProject"/>.
        /// </summary>
        public ProjectItems ProjectItems => null!;

        public bool get_IsOpen(string ViewKind = "{FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF}") {
            return node.IsFile && solution.DTE.ItemOperations is { } operations && operations.IsFileOpen(FullPath, ViewKind);
        }

        public object Object => SubProject ?? (object)this;
        public object get_Extender(string ExtenderName) => null!;
        public object ExtenderNames => Array.Empty<object>();
        public string ExtenderCATID => string.Empty;
        public ConfigurationManager ConfigurationManager => null!;
        public FileCodeModel FileCodeModel => null!;

        /// <summary>
        /// The open document of the file, or null if it is not open.
        /// </summary>
        public Document Document {
            get {
                if (!node.IsFile || solution.DTE.Documents is not { } documents) {
                    return null!;
                }
                foreach (Document document in documents) {
                    if (string.Equals(document.FullName, FullPath, StringComparison.OrdinalIgnoreCase)) {
                        return document;
                    }
                }
                return null!;
            }
        }

        /// <summary>
        /// The nested project or folder, or null for a solution item.
        /// </summary>
        public EnvDTE.Project SubProject => node.IsFile ? null! : (node.ExternalObject as EnvDTE.Project)!;

        public EnvDTE.Project ContainingProject => (EnvDTE.Project)node.Parent!.ExternalObject!;

        /// <summary>
        /// Saves the open document of the file, or the nested project.
        /// </summary>
        /// <param name="FileName">A new file name, or empty to save in place.</param>
        public void Save(string FileName = "") {
            if (!node.IsFile) {
                SubProject?.Save(FileName);
                return;
            }
            if (!string.IsNullOrEmpty(FileName)) {
                SaveAs(FileName);
                return;
            }
            Document?.Save();
            dirty = false;
        }

        /// <summary>
        /// Copies the file to a new path and points the solution item at the copy.
        /// </summary>
        /// <param name="NewFileName">The new full path.</param>
        /// <returns>True when saved.</returns>
        public bool SaveAs(string NewFileName) {
            if (!node.IsFile) {
                SubProject?.SaveAs(NewFileName);
                return true;
            }
            solution.SaveSolutionItemAs(node, NewFileName);
            dirty = false;
            return true;
        }

        /// <summary>
        /// Opens the file through DTE.ItemOperations.
        /// </summary>
        /// <param name="ViewKind">The view to open, as an EnvDTE.Constants.vsViewKind* GUID.</param>
        /// <returns>The window, or null for a nested project.</returns>
        /// <exception cref="InvalidOperationException">The DTE has no ItemOperations.</exception>
        public Window Open(string ViewKind = "{00000000-0000-0000-0000-000000000000}") {
            if (!node.IsFile) {
                return null!;
            }
            EnvDTE.ItemOperations operations = solution.DTE.ItemOperations
                ?? throw new InvalidOperationException("The DTE has no ItemOperations to open files with");
            return operations.OpenFile(FullPath, ViewKind);
        }

        /// <summary>
        /// Removes the item from the solution, keeping the file.
        /// </summary>
        public void Remove() => solution.RemoveNode(node, (uint)__VSDELETEITEMOPERATION.DELITEMOP_RemoveFromProject);

        /// <summary>
        /// Removes the item from the solution; for a solution item, the file is deleted too.
        /// </summary>
        public void Delete() {
            uint operation = node.IsFile
                ? (uint)__VSDELETEITEMOPERATION.DELITEMOP_DeleteFromStorage
                : (uint)__VSDELETEITEMOPERATION.DELITEMOP_RemoveFromProject;
            solution.RemoveNode(node, operation);
        }

        public void ExpandView() => node.IsExpanded = true;

        public override string ToString() => node.IsFile ? Path.GetFileName(FullPath) : node.Name;
    }
}
