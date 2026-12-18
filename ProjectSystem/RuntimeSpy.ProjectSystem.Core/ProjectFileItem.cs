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
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   A file or folder in a project's hierarchy. A file node has the <see cref="ProjectModelItem"/> it
    ///   comes from; a folder node has one only when the project file lists the folder (empty folders).
    ///   A file with DependentUpon metadata is a child of the file it depends on.
    /// </para>
    /// </summary>
    public sealed class ProjectItemNode : VSHierarchyNode {
        readonly Project project;

        internal ProjectItemNode(Project project, string name, bool isFolder, ProjectModelItem? item) : base(name) {
            this.project = project;
            IsFolder = isFolder;
            Item = item;
            Automation = new ProjectFileItem(project, this);
            ExternalObject = Automation;
            if (item?.GetMetadata("Link") is not null) {
                SetProperty((int)__VSHPROPID2.VSHPROPID_IsLinkFile, true);
            }
        }

        public Project Project => project;
        public bool IsFolder { get; }

        /// <summary>
        /// The item of the project file, or null for a folder the project file does not list.
        /// </summary>
        public ProjectModelItem? Item { get; internal set; }

        /// <summary>
        /// The path of the node inside the project as shown (for a link, its Link metadata), relative to the
        /// project folder, with backslashes.
        /// </summary>
        public string DisplayPath {
            get {
                List<string> parts = new();
                for (VSHierarchyNode? node = this; node is ProjectItemNode itemNode; node = node.Parent) {
                    if (!itemNode.IsFolder && node != this) {
                        continue;       // DependentUpon parents are files, not folders
                    }
                    parts.Insert(0, itemNode.Name);
                }
                return string.Join("\\", parts);
            }
        }

        /// <summary>
        /// The file or folder on disk.
        /// </summary>
        public UPath FullPath => IsFolder || Item is null ? SolutionPaths.Resolve(project.ProjectDirectory, DisplayPath) : SolutionPaths.Resolve(project.ProjectDirectory, Item.Include);

        public bool IsLink => Item?.GetMetadata("Link") is not null;

        /// <summary>
        /// The automation object (EnvDTE.ProjectItem) of the node.
        /// </summary>
        public ProjectFileItem Automation { get; }

        /// <summary>
        /// The folder the node is in (the root for top-level items), skipping DependentUpon parents.
        /// </summary>
        public VSHierarchyNode Folder {
            get {
                VSHierarchyNode node = Parent!;
                while (node is ProjectItemNode { IsFolder: false }) {
                    node = node.Parent!;
                }
                return node;
            }
        }

        /// <summary>
        /// The canonical name of an item is its full path, as in Visual Studio's project systems.
        /// </summary>
        public override string GetCanonicalName() => FullPath.ToString();

        /// <summary>
        /// Renaming the item through the hierarchy renames the file or folder.
        /// </summary>
        public override bool TrySetProperty(int propID, object? value) {
            if (propID == (int)__VSHPROPID.VSHPROPID_EditLabel || propID == (int)__VSHPROPID.VSHPROPID_Name || propID == (int)__VSHPROPID.VSHPROPID_SaveName) {
                if (value is not string newName) {
                    return false;
                }
                project.RenameNode(this, newName);
                return true;
            }
            return base.TrySetProperty(propID, value);
        }

        public override bool CanDelete(uint deleteOperation) => Parent is not null;

        protected internal override bool OnDeleting(uint deleteOperation) {
            project.OnNodeDeleting(this, deleteOperation == (uint)__VSDELETEITEMOPERATION.DELITEMOP_DeleteFromStorage);
            return true;
        }
    }

    /// <summary>
    /// The automation object of a file or folder of a project.
    /// </summary>
    public sealed class ProjectFileItem : IProjectItemEx {
        readonly Project project;
        readonly ProjectItemNode node;
        ProjectFileItems? children;
        DTEPropertyCollection? properties;
        FileCodeModel? fileCodeModel;

        internal ProjectFileItem(Project project, ProjectItemNode node) {
            this.project = project;
            this.node = node;
        }

        public ProjectItemNode Node => node;
        public uint ItemID => node.ItemID;
        public IVsHierarchy Hierarchy => project.Hierarchy;

        /// <summary>
        /// The file or folder name. Setting it renames the file or folder on disk.
        /// </summary>
        public string Name {
            get => node.Name;
            set => project.RenameNode(node, value);
        }

        public short FileCount => 1;

        /// <summary>
        /// The full path. Index 0 and 1 are accepted, since callers use both.
        /// </summary>
        /// <param name="index">The file index.</param>
        /// <returns>The full path; a folder path ends with a slash.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not 0 or 1.</exception>
        public string get_FileNames(short index) {
            if (index != 0 && index != 1) {
                throw new ArgumentOutOfRangeException(nameof(index));
            }
            string path = node.FullPath.ToString();
            return node.IsFolder ? path + "/" : path;
        }

        /// <summary>
        /// Whether the open document of the file has unsaved changes.
        /// </summary>
        public bool IsDirty {
            get => Document is { Saved: false };
            set { }
        }

        public bool Saved {
            get => !IsDirty;
            set { }
        }

        public ProjectItems Collection => node.Parent is ProjectItemNode parent ? parent.Automation.ProjectItems : project.ProjectItems;

        /// <summary>
        /// FileName, FullPath, Extension, ItemType (the build action, settable), Link and IsLink.
        /// </summary>
        public EnvDTE.Properties Properties => properties ??= new DTEPropertyCollection(project.DTE, this)
            .Add("FileName", () => Name, value => Name = Convert.ToString(value) ?? string.Empty)
            .Add("FullPath", () => get_FileNames(1))
            .Add("Extension", () => node.IsFolder ? string.Empty : node.FullPath.GetExtensionWithDot() ?? string.Empty)
            .Add("ItemType", () => node.Item?.ItemType ?? string.Empty, value => project.SetItemType(node, Convert.ToString(value) ?? string.Empty))
            .Add("Link", () => node.Item?.GetMetadata("Link") ?? string.Empty)
            .Add("IsLink", () => node.IsLink);

        public DTE DTE => project.DTE;
        public string Kind => node.IsFolder ? EnvDTE.Constants.vsProjectItemKindPhysicalFolder : EnvDTE.Constants.vsProjectItemKindPhysicalFile;

        /// <summary>
        /// The children: the contents of a folder, or the files that depend on this file.
        /// </summary>
        public ProjectItems ProjectItems => children ??= new ProjectFileItems(project, node);

        public bool get_IsOpen(string ViewKind = "{FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF}") {
            return !node.IsFolder && project.DTE?.ItemOperations is { } operations && operations.IsFileOpen(node.FullPath.ToString(), ViewKind);
        }

        public object Object => this;
        public object get_Extender(string ExtenderName) => null!;
        public object ExtenderNames => Array.Empty<object>();
        public string ExtenderCATID => string.Empty;
        public ConfigurationManager ConfigurationManager => null!;

        /// <summary>
        /// The code model of the file, from the project's <see cref="Project.CreateFileCodeModel"/>; null by default.
        /// </summary>
        public FileCodeModel FileCodeModel => node.IsFolder ? null! : (fileCodeModel ??= project.GetFileCodeModel(node)!);

        public Document Document {
            get {
                if (node.IsFolder || project.DTE?.Documents is not { } documents) {
                    return null!;
                }
                string path = node.FullPath.ToString();
                foreach (Document document in documents) {
                    if (SolutionPaths.AreSame(document.FullName, path)) {
                        return document;
                    }
                }
                return null!;
            }
        }

        public EnvDTE.Project SubProject => null!;
        public EnvDTE.Project ContainingProject => project;

        /// <summary>
        /// Saves the open document of the file, if any.
        /// </summary>
        /// <param name="FileName">A new file name, or empty to save in place.</param>
        public void Save(string FileName = "") {
            if (!string.IsNullOrEmpty(FileName)) {
                SaveAs(FileName);
                return;
            }
            Document?.Save();
        }

        /// <summary>
        /// Saves the file under a new name in the same project folder, and points the item at it.
        /// </summary>
        /// <param name="NewFileName">The new full path.</param>
        /// <returns>True.</returns>
        public bool SaveAs(string NewFileName) {
            Document?.Save();
            project.SaveItemAs(node, SolutionPaths.ToUPath(NewFileName));
            return true;
        }

        /// <summary>
        /// Opens the file through DTE.ItemOperations.
        /// </summary>
        /// <param name="ViewKind">The view to open.</param>
        /// <returns>The window, or null for a folder.</returns>
        /// <exception cref="InvalidOperationException">The DTE has no ItemOperations.</exception>
        public Window Open(string ViewKind = "{00000000-0000-0000-0000-000000000000}") {
            if (node.IsFolder) {
                return null!;
            }
            ItemOperations operations = project.DTE?.ItemOperations ?? throw new InvalidOperationException("The DTE has no ItemOperations to open files with");
            return operations.OpenFile(node.FullPath.ToString(), ViewKind);
        }

        /// <summary>
        /// Removes the item from the project (excludes it); the file stays on disk.
        /// </summary>
        public void Remove() => project.RemoveNode(node, deleteFromStorage: false);

        /// <summary>
        /// Removes the item from the project and deletes the file or folder (a link only loses its link).
        /// </summary>
        public void Delete() => project.RemoveNode(node, deleteFromStorage: true);

        public void ExpandView() => node.IsExpanded = true;

        public override string ToString() => node.DisplayPath;
    }

    /// <summary>
    /// The items of a project, a folder, or the files that depend on a file.
    /// </summary>
    public sealed class ProjectFileItems : ProjectItems {
        readonly Project project;
        readonly VSHierarchyNode owner;

        internal ProjectFileItems(Project project, VSHierarchyNode owner) {
            this.project = project;
            this.owner = owner;
        }

        IEnumerable<ProjectFileItem> Items => owner.Children.OfType<ProjectItemNode>().Select(x => x.Automation);

        /// <summary>
        /// The folder new items go to: the owner if it is a folder or the root, else the owner's folder.
        /// </summary>
        VSHierarchyNode TargetFolder => owner is ProjectItemNode { IsFolder: false } file ? file.Folder : owner;

        /// <summary>
        /// Gets an item by its 1-based index or by its name.
        /// </summary>
        /// <param name="index">An int, or a string compared without case.</param>
        /// <returns>The item.</returns>
        /// <exception cref="ArgumentException">No item matches <paramref name="index"/>.</exception>
        public ProjectItem Item(object index) {
            switch (index) {
                case int i: {
                    ProjectFileItem[] items = Items.ToArray();
                    if (i >= 1 && i <= items.Length) {
                        return items[i - 1];
                    }
                    break;
                }
                case string name: {
                    ProjectFileItem? found = Items.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                    if (found is not null) {
                        return found;
                    }
                    break;
                }
            }
            throw new ArgumentException($"There is no project item '{index}'", nameof(index));
        }

        public IEnumerator GetEnumerator() => Items.ToList().GetEnumerator();

        /// <summary>
        /// Adds an existing file. A file inside the project folder is included where it is; a file outside it
        /// is linked into this folder.
        /// </summary>
        /// <param name="FileName">The full path of the file.</param>
        /// <returns>The new item.</returns>
        public ProjectItem AddFromFile(string FileName) => project.AddExistingFile(TargetFolder, SolutionPaths.ToUPath(FileName), copy: false).Automation;

        /// <summary>
        /// Copies a file into this folder and adds the copy.
        /// </summary>
        /// <param name="FilePath">The full path of the file to copy.</param>
        /// <returns>The new item.</returns>
        public ProjectItem AddFromFileCopy(string FilePath) => project.AddExistingFile(TargetFolder, SolutionPaths.ToUPath(FilePath), copy: true).Automation;

        /// <summary>
        /// Adds a folder and every file below it. A folder outside the project is copied into this folder first.
        /// </summary>
        /// <param name="Directory">The full path of the folder.</param>
        /// <returns>The item of the folder.</returns>
        public ProjectItem AddFromDirectory(string Directory) => project.AddExistingDirectory(TargetFolder, SolutionPaths.ToUPath(Directory)).Automation;

        /// <summary>
        /// Creates a new item from a template (run through the template wizard for .vstemplate and .zip
        /// templates, copied otherwise).
        /// </summary>
        /// <param name="FileName">The template.</param>
        /// <param name="Name">The name of the new item.</param>
        /// <returns>The new item, or null if the template made no item.</returns>
        public ProjectItem AddFromTemplate(string FileName, string Name) => project.AddFromTemplate(TargetFolder, SolutionPaths.ToUPath(FileName), Name)?.Automation!;

        /// <summary>
        /// Creates a folder on disk and adds it.
        /// </summary>
        /// <param name="Name">The folder name.</param>
        /// <param name="Kind">Must be the physical folder kind; virtual folders do not exist in these projects.</param>
        /// <returns>The new folder.</returns>
        /// <exception cref="NotSupportedException"><paramref name="Kind"/> is not the physical folder kind.</exception>
        public ProjectItem AddFolder(string Name, string Kind = "{6BB5F8EF-4483-11D3-8BCF-00C04F8EC28C}") {
            if (!string.IsNullOrEmpty(Kind) && !string.Equals(Kind, EnvDTE.Constants.vsProjectItemKindPhysicalFolder, StringComparison.OrdinalIgnoreCase)) {
                throw new NotSupportedException("Only physical folders can be added to this project");
            }
            return project.AddFolder(TargetFolder, Name).Automation;
        }

        public object Parent => owner is ProjectItemNode node ? node.Automation : project;
        public int Count => Items.Count();
        public DTE DTE => project.DTE;
        public string Kind => project.Kind;
        public EnvDTE.Project ContainingProject => project;
    }
}
