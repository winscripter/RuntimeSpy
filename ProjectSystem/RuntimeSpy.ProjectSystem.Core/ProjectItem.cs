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
using Microsoft;
using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   Base class for the automation objects of items (EnvDTE.ProjectItem): the files and folders of a
    ///   project, and the items of a solution folder. An item stands for a node of a <see cref="VSHierarchy"/>.
    /// </para>
    /// <para>
    ///   <see cref="IsDirty"/>, <see cref="Saved"/> and <see cref="Name"/> raise PropertyChanging and
    ///   PropertyChanged, so the UI can bind to them. Opening, saving and finding the document of the item go
    ///   through the DTE (ItemOperations and Documents).
    /// </para>
    /// <para>
    ///   A subclass says which files the item has (<see cref="Files"/>), how it is renamed, saved under another
    ///   name, removed and deleted, and gives its collections and properties.
    /// </para>
    /// </summary>
    public abstract class ProjectItem : NotifyPropertyChanges, IProjectItemEx {
        readonly VSHierarchyNode node;
        bool isDirty;

        /// <summary>
        /// Creates the automation object of a node.
        /// </summary>
        /// <param name="node">The node the item stands for.</param>
        protected ProjectItem(VSHierarchyNode node) => this.node = Requires.NotNull(node, nameof(node));

        /// <summary>
        /// The node this item stands for.
        /// </summary>
        protected VSHierarchyNode HierarchyNode => node;

        public uint ItemID => node.ItemID;

        public IVsHierarchy Hierarchy => node.Hierarchy!;

        #region Name

        /// <summary>
        /// The name of the item. Setting it renames the item (see <see cref="RenameCore"/>).
        /// </summary>
        [Bindable(true)]
        public string Name {
            get => node.Name;
            set {
                if (node.Name == value) {
                    return;
                }
                RaisePropertyChanging(nameof(Name));
                RenameCore(value);
                RaisePropertyChanged(nameof(Name));
            }
        }

        /// <summary>
        /// Renames the item, on disk and in the hierarchy.
        /// </summary>
        /// <param name="newName">The new name.</param>
        protected abstract void RenameCore(string newName);

        #endregion

        #region Files

        /// <summary>
        /// The full paths of the item's files; empty for an item without files (a nested project).
        /// </summary>
        protected abstract IReadOnlyList<string> Files { get; }

        string? PrimaryFile => Files.Count > 0 ? Files[0] : null;

        public short FileCount => (short)Files.Count;

        /// <summary>
        /// The full path of a file of the item. EnvDTE counts from 1; index 0 is accepted too, as the first
        /// file, since callers use both.
        /// </summary>
        /// <param name="index">The file index.</param>
        /// <returns>The full path.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The item has no such file.</exception>
        public string get_FileNames(short index) {
            int position = index == 0 ? 0 : index - 1;
            IReadOnlyList<string> files = Files;
            if (position < 0 || position >= files.Count) {
                throw new ArgumentOutOfRangeException(nameof(index));
            }
            return files[position];
        }

        #endregion

        #region Dirty state

        /// <summary>
        /// Whether the item has unsaved changes: set by whoever changed it, or an open document of the item
        /// with unsaved changes.
        /// </summary>
        [Bindable(true)]
        public bool IsDirty {
            get => isDirty || IsDocumentDirty;
            set => SetDirty(value);
        }

        /// <summary>
        /// The opposite of <see cref="IsDirty"/>.
        /// </summary>
        [Bindable(true)]
        public bool Saved {
            get => !IsDirty;
            set => SetDirty(!value);
        }

        void SetDirty(bool value) {
            if (isDirty == value) {
                return;
            }
            RaisePropertyChanging(nameof(IsDirty));
            RaisePropertyChanging(nameof(Saved));
            isDirty = value;
            RaisePropertyChanged(nameof(IsDirty));
            RaisePropertyChanged(nameof(Saved));
        }

        /// <summary>
        /// Whether the open document of the item has unsaved changes.
        /// </summary>
        protected virtual bool IsDocumentDirty => Document is { Saved: false };

        #endregion

        #region Documents

        /// <summary>
        /// The open document of the item's file, or null.
        /// </summary>
        public Document Document {
            get {
                if (PrimaryFile is not { } file || DTE?.Documents is not { } documents) {
                    return null!;
                }
                foreach (Document document in documents) {
                    if (SolutionPaths.AreSame(document.FullName, file)) {
                        return document;
                    }
                }
                return null!;
            }
        }

        public bool get_IsOpen(string ViewKind = "{FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF}") {
            return PrimaryFile is { } file && DTE?.ItemOperations is { } operations && operations.IsFileOpen(file, ViewKind);
        }

        /// <summary>
        /// Opens the item's file through DTE.ItemOperations.
        /// </summary>
        /// <param name="ViewKind">The view to open.</param>
        /// <returns>The window, or null for an item without a file.</returns>
        /// <exception cref="InvalidOperationException">The DTE has no ItemOperations.</exception>
        public virtual Window Open(string ViewKind = "{00000000-0000-0000-0000-000000000000}") {
            if (PrimaryFile is not { } file) {
                return null!;
            }
            ItemOperations operations = DTE?.ItemOperations ?? throw new InvalidOperationException("The DTE has no ItemOperations to open files with");
            return operations.OpenFile(file, ViewKind);
        }

        /// <summary>
        /// Saves the open document of the item, if any, and marks the item saved.
        /// </summary>
        /// <param name="FileName">A new file name (see <see cref="SaveAs"/>), or empty to save in place.</param>
        public virtual void Save(string FileName = "") {
            if (!string.IsNullOrEmpty(FileName)) {
                SaveAs(FileName);
                return;
            }
            Document?.Save();
            SetDirty(false);
        }

        /// <summary>
        /// Saves the item under a new file name (see <see cref="SaveAsCore"/>) and marks it saved.
        /// </summary>
        /// <param name="NewFileName">The new full path.</param>
        /// <returns>True.</returns>
        public virtual bool SaveAs(string NewFileName) {
            Document?.Save();
            SaveAsCore(NewFileName);
            SetDirty(false);
            return true;
        }

        /// <summary>
        /// Copies the item's file to a new path and points the item at it.
        /// </summary>
        /// <param name="newFileName">The new full path.</param>
        protected abstract void SaveAsCore(string newFileName);

        #endregion

        #region Shared defaults

        public virtual object Object => this;
        public object get_Extender(string ExtenderName) => null!;
        public object ExtenderNames => Array.Empty<object>();
        public string ExtenderCATID => string.Empty;

        /// <summary>
        /// Items have no configurations of their own; null.
        /// </summary>
        public virtual ConfigurationManager ConfigurationManager => null!;

        /// <summary>
        /// The code model of the item's file; null unless a subclass gives one.
        /// </summary>
        public virtual FileCodeModel FileCodeModel => null!;

        /// <summary>
        /// The project the item stands for, if it is a nested project; null otherwise.
        /// </summary>
        public virtual EnvDTE.Project SubProject => null!;

        public void ExpandView() => node.IsExpanded = true;

        #endregion

        #region For subclasses

        public abstract DTE DTE { get; }
        public abstract string Kind { get; }
        public abstract ProjectItems Collection { get; }
        public abstract ProjectItems ProjectItems { get; }
        public abstract EnvDTE.Properties Properties { get; }
        public abstract EnvDTE.Project ContainingProject { get; }

        /// <summary>
        /// Removes the item from its project or folder; the file stays on disk.
        /// </summary>
        public abstract void Remove();

        /// <summary>
        /// Removes the item and deletes its file.
        /// </summary>
        public abstract void Delete();

        #endregion

        public override string ToString() => node.Name;
    }
}
