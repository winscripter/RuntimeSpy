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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Zio;
using OLEServiceProvider = Microsoft.VisualStudio.OLE.Interop.IServiceProvider;

namespace RuntimeSpy.ProjectSystem.Core {
    // The files and folders of a project: the hierarchy built from the model, adding, removing, renaming,
    // and the IVsProject members.
    partial class Project {
        readonly ProjectFileItems rootItems;

        #region Hooks for the file format

        /// <summary>
        /// The item type a new file gets (for example Compile for a .cs file of a C# project). None by default.
        /// </summary>
        /// <param name="fileName">The file name.</param>
        /// <returns>The item type.</returns>
        protected virtual string GetDefaultItemType(string fileName) => ProjectItemTypes.None;

        /// <summary>
        /// Whether the format includes this item without listing it (the default items of SDK-style MSBuild
        /// projects). Such items are not written to the project file. False by default.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>True if the item needs no entry in the project file.</returns>
        protected virtual bool IsIncludedByDefault(ProjectModelItem item) => false;

        /// <summary>
        /// Called when an item is added to the model, before <see cref="IsIncludedByDefault"/> is asked.
        /// </summary>
        /// <param name="item">The item.</param>
        protected virtual void OnItemAdded(ProjectModelItem item) {
        }

        /// <summary>
        /// Called when an item is removed from the model.
        /// </summary>
        /// <param name="item">The item. <see cref="ProjectModelItem.IsImplicit"/> says whether it was a default item.</param>
        protected virtual void OnItemRemoved(ProjectModelItem item) {
        }

        /// <summary>
        /// Called when a default item stops being one (its item type, or something else about it, changed),
        /// so the format can exclude it from the default items.
        /// </summary>
        /// <param name="item">The item, already changed.</param>
        /// <param name="originalInclude">Its Include before the change.</param>
        protected virtual void OnItemNoLongerDefault(ProjectModelItem item, string originalInclude) {
        }

        /// <summary>
        /// Called after the hierarchy was built from the model: on load, and whenever it is built again, which
        /// removes every node first. Add nodes that are not files here, such as <see cref="CustomHierarchyNode"/>s.
        /// </summary>
        protected virtual void OnHierarchyBuilt() {
        }

        /// <summary>
        /// The code model of a file. None (null) by default.
        /// </summary>
        /// <param name="node">The file.</param>
        /// <returns>The code model, or null.</returns>
        protected virtual FileCodeModel? CreateFileCodeModel(ProjectItemNode node) => null;

        internal FileCodeModel? GetFileCodeModel(ProjectItemNode node) => CreateFileCodeModel(node);

        /// <summary>
        /// Recomputes whether an item is a default item, after it was added or changed.
        /// </summary>
        void Classify(ProjectModelItem item, string? originalInclude = null) {
            bool wasImplicit = item.IsImplicit;
            bool nowImplicit = IsIncludedByDefault(item);
            if (wasImplicit && !nowImplicit) {
                OnItemNoLongerDefault(item, originalInclude ?? item.Include);
            }
            item.IsImplicit = nowImplicit;
            if (nowImplicit) {
                item.IsChanged = false;
            } else {
                IsDirty = true;
            }
        }

        #endregion

        #region Building the hierarchy

        /// <summary>
        /// Rebuilds the hierarchy from the model.
        /// </summary>
        void RebuildHierarchy() {
            hierarchy.RemoveChildren(hierarchy.Root);
            // Files that depend on others come last, so their parents exist.
            foreach (ProjectModelItem item in model.Items.OrderBy(x => x.GetMetadata("DependentUpon") is null ? 0 : 1)) {
                if (ProjectItemTypes.IsNonFileItem(item.ItemType)) {
                    continue;
                }
                if (string.Equals(item.ItemType, ProjectItemTypes.Folder, StringComparison.OrdinalIgnoreCase)) {
                    if (EnsureFolder(item.Include) is ProjectItemNode folder) {
                        folder.Item = item;
                    }
                } else {
                    CreateFileNode(item);
                }
            }
            OnHierarchyBuilt();
        }

        /// <summary>
        /// Where an item shows in the hierarchy, relative to the project folder: its Link; for a file outside
        /// the project folder, just its name at the top; otherwise its Include.
        /// </summary>
        static string DisplayPathOf(ProjectModelItem item) {
            string? link = item.GetMetadata("Link");
            if (!string.IsNullOrEmpty(link)) {
                return ProjectModel.NormalizePath(link!);
            }
            string include = ProjectModel.NormalizePath(item.Include);
            if (include.StartsWith("..", StringComparison.Ordinal) || include.Contains(':') || item.Include.StartsWith("/", StringComparison.Ordinal)) {
                return SplitPath(include).Last();
            }
            return include;
        }

        static string[] SplitPath(string path) => path.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);

        static string ParentOf(string displayPath) {
            int slash = displayPath.LastIndexOf('\\');
            return slash < 0 ? string.Empty : displayPath.Substring(0, slash);
        }

        ProjectItemNode CreateFileNode(ProjectModelItem item) {
            string display = DisplayPathOf(item);
            VSHierarchyNode folder = EnsureFolder(ParentOf(display));
            VSHierarchyNode parent = folder;
            string? dependentUpon = item.GetMetadata("DependentUpon");
            if (!string.IsNullOrEmpty(dependentUpon)) {
                string parentName = SplitPath(dependentUpon!).Last();
                parent = folder.Children.OfType<ProjectItemNode>().FirstOrDefault(x => !x.IsFolder && string.Equals(x.Name, parentName, StringComparison.OrdinalIgnoreCase)) ?? folder;
            }
            ProjectItemNode node = new(this, SplitPath(display).Last(), false, item) {
                IsHidden = string.Equals(item.GetMetadata("Visible"), "false", StringComparison.OrdinalIgnoreCase),
            };
            InsertSorted(parent, node);
            return node;
        }

        /// <summary>
        /// The folder node for a path relative to the project folder (the root for an empty path), creating
        /// the missing folders.
        /// </summary>
        VSHierarchyNode EnsureFolder(string relativePath) {
            VSHierarchyNode current = hierarchy.Root;
            foreach (string part in SplitPath(relativePath)) {
                ProjectItemNode? next = current.Children.OfType<ProjectItemNode>().FirstOrDefault(x => x.IsFolder && string.Equals(x.Name, part, StringComparison.OrdinalIgnoreCase));
                if (next is null) {
                    next = new ProjectItemNode(this, part, true, null);
                    InsertSorted(current, next);
                }
                current = next;
            }
            return current;
        }

        /// <summary>
        /// Inserts a node among its siblings in Solution Explorer order: folders first, then by name.
        /// </summary>
        void InsertSorted(VSHierarchyNode parent, ProjectItemNode node) {
            VSHierarchyNode? previous = null;
            foreach (VSHierarchyNode child in parent.Children) {
                if (child is ProjectItemNode other && Compare(other, node) > 0) {
                    break;
                }
                previous = child;
            }
            hierarchy.InsertItem(parent, node, previous);

            static int Compare(ProjectItemNode a, ProjectItemNode b) {
                if (a.IsFolder != b.IsFolder) {
                    return a.IsFolder ? -1 : 1;
                }
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>
        /// Every file and folder node.
        /// </summary>
        public IEnumerable<ProjectItemNode> ItemNodes => hierarchy.Items.OfType<ProjectItemNode>();

        /// <summary>
        /// Finds the file or folder node of a full path, or null.
        /// </summary>
        /// <param name="path">The full path.</param>
        /// <returns>The node, or null.</returns>
        public ProjectItemNode? FindNode(string path) => ItemNodes.FirstOrDefault(x => SolutionPaths.AreSame(x.FullPath.ToString(), path));

        UPath FolderPath(VSHierarchyNode folder) => folder is ProjectItemNode node ? node.FullPath : ProjectDirectory;

        string FolderRelativePath(VSHierarchyNode folder) => folder is ProjectItemNode node ? node.DisplayPath : string.Empty;

        string RelativeToProject(UPath path) => SolutionPaths.MakeRelative(ProjectDirectory, path);

        bool IsInProjectDirectory(UPath path) => path.IsInDirectory(ProjectDirectory, recursive: true);

        static void CheckItemName(string name) {
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || name == "." || name == "..") {
                throw new ArgumentException($"'{name}' is not a valid file or folder name", nameof(name));
            }
        }

        #endregion

        #region Adding items

        ProjectItemNode AddToModel(ProjectModelItem item) {
            model.Items.Add(item);
            OnItemAdded(item);
            Classify(item);
            return CreateFileNode(item);
        }

        /// <summary>
        /// Adds an existing file to a folder.
        /// </summary>
        /// <param name="folder">The folder (or the root).</param>
        /// <param name="file">The file.</param>
        /// <param name="copy">
        /// True to copy the file into the folder first. Without copying, a file inside the project folder is
        /// included where it is, and a file outside it is linked into <paramref name="folder"/>.
        /// </param>
        /// <returns>The node of the file (the existing one if the project already has it).</returns>
        /// <exception cref="FileNotFoundException">The file does not exist.</exception>
        internal ProjectItemNode AddExistingFile(VSHierarchyNode folder, UPath file, bool copy) {
            if (!fileSystem.FileExists(file)) {
                throw new FileNotFoundException("The file does not exist", file.ToString());
            }
            UPath folderPath = FolderPath(folder);
            if (copy && file.GetDirectory() != folderPath) {
                UPath target = UPath.Combine(folderPath, file.GetName());
                fileSystem.CreateDirectory(folderPath);
                fileSystem.CopyFile(file, target, overwrite: false);
                file = target;
            }
            if (FindNode(file.ToString()) is { } existing) {
                return existing;
            }

            ProjectModelItem item = new(GetDefaultItemType(file.GetName()), RelativeToProject(file));
            if (!IsInProjectDirectory(file)) {
                string folderRelative = FolderRelativePath(folder);
                item.Metadata["Link"] = folderRelative.Length == 0 ? file.GetName() : folderRelative + "\\" + file.GetName();
            }
            return AddToModel(item);
        }

        /// <summary>
        /// Links a file into a folder without copying it, wherever it is.
        /// </summary>
        ProjectItemNode AddLink(VSHierarchyNode folder, UPath file) {
            if (!fileSystem.FileExists(file)) {
                throw new FileNotFoundException("The file does not exist", file.ToString());
            }
            string folderRelative = FolderRelativePath(folder);
            ProjectModelItem item = new(GetDefaultItemType(file.GetName()), RelativeToProject(file));
            item.Metadata["Link"] = folderRelative.Length == 0 ? file.GetName() : folderRelative + "\\" + file.GetName();
            return AddToModel(item);
        }

        /// <summary>
        /// Adds a folder and every file below it. A folder outside the project folder is copied into
        /// <paramref name="folder"/> first.
        /// </summary>
        /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
        internal ProjectItemNode AddExistingDirectory(VSHierarchyNode folder, UPath directory) {
            if (!fileSystem.DirectoryExists(directory)) {
                throw new DirectoryNotFoundException(directory.ToString());
            }
            if (!IsInProjectDirectory(directory)) {
                UPath target = UPath.Combine(FolderPath(folder), directory.GetName());
                CopyDirectory(directory, target);
                directory = target;
            }
            ProjectItemNode folderNode = (ProjectItemNode)EnsureFolder(RelativeToProject(directory));
            bool any = false;
            foreach (UPath file in fileSystem.EnumerateFiles(directory, "*", SearchOption.AllDirectories)) {
                AddExistingFile(EnsureFolder(RelativeToProject(file.GetDirectory())), file, copy: false);
                any = true;
            }
            if (!any && folderNode.Item is null) {
                AddFolderItem(folderNode);
            }
            return folderNode;
        }

        void CopyDirectory(UPath source, UPath target) {
            fileSystem.CreateDirectory(target);
            foreach (UPath file in fileSystem.EnumerateFiles(source, "*", SearchOption.AllDirectories)) {
                UPath destination = UPath.Combine(target, SolutionPaths.MakeRelative(source, file).Replace('\\', '/'));
                fileSystem.CreateDirectory(destination.GetDirectory());
                fileSystem.CopyFile(file, destination, overwrite: false);
            }
        }

        /// <summary>
        /// Creates a folder on disk and adds it to the project.
        /// </summary>
        internal ProjectItemNode AddFolder(VSHierarchyNode parent, string name) {
            CheckItemName(name);
            string relative = FolderRelativePath(parent);
            relative = relative.Length == 0 ? name : relative + "\\" + name;
            fileSystem.CreateDirectory(SolutionPaths.Resolve(ProjectDirectory, relative));
            ProjectItemNode folder = (ProjectItemNode)EnsureFolder(relative);
            if (folder.Item is null) {
                AddFolderItem(folder);
            }
            return folder;
        }

        void AddFolderItem(ProjectItemNode folder) {
            ProjectModelItem item = new(ProjectItemTypes.Folder, folder.DisplayPath + "\\");
            model.Items.Add(item);
            folder.Item = item;
            IsDirty = true;
        }

        /// <summary>
        /// Creates an item from a template: the template wizard for .vstemplate and .zip templates, a copy
        /// of the template otherwise.
        /// </summary>
        /// <returns>The first new item, or null if the template made none.</returns>
        internal ProjectItemNode? AddFromTemplate(VSHierarchyNode folder, UPath template, string itemName) {
            return IsItemTemplateFile(template)
                ? RunItemTemplate(folder, template, itemName).FirstOrDefault()
                : CloneFile(folder, template, itemName);
        }

        static bool IsItemTemplateFile(UPath file) {
            string? extension = file.GetExtensionWithDot();
            return string.Equals(extension, ".vstemplate", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".zip", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".vsz", StringComparison.OrdinalIgnoreCase);
        }

        ProjectItemNode CloneFile(VSHierarchyNode folder, UPath template, string itemName) {
            CheckItemName(itemName);
            UPath target = UPath.Combine(FolderPath(folder), itemName);
            if (fileSystem.FileExists(target)) {
                throw new IOException($"The file '{target}' already exists");
            }
            fileSystem.CreateDirectory(target.GetDirectory());
            fileSystem.CopyFile(template, target, overwrite: false);
            return AddExistingFile(folder, target, copy: false);
        }

        #endregion

        #region Removing, renaming, changing items

        /// <summary>
        /// Removes a file or folder (and what is in it) from the project.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <param name="deleteFromStorage">True to delete the file or folder too; a link only loses its link.</param>
        internal void RemoveNode(ProjectItemNode node, bool deleteFromStorage) {
            OnNodeDeleting(node, deleteFromStorage);
            hierarchy.RemoveItem(node);
        }

        /// <summary>
        /// Updates the model (and the disk) for a node about to leave the hierarchy, whether through
        /// <see cref="RemoveNode"/> or the hierarchy's delete handler.
        /// </summary>
        internal void OnNodeDeleting(ProjectItemNode node, bool deleteFromStorage) {
            foreach (ProjectItemNode child in node.Children.OfType<ProjectItemNode>().ToArray()) {
                OnNodeDeleting(child, deleteFromStorage);
            }
            UPath path = node.FullPath;
            if (node.Item is { } item) {
                model.Items.Remove(item);
                OnItemRemoved(item);
                IsDirty = true;
            }
            if (!deleteFromStorage || node.IsLink) {
                return;
            }
            if (node.IsFolder) {
                if (fileSystem.DirectoryExists(path)) {
                    fileSystem.DeleteDirectory(path, isRecursive: true);
                }
            } else if (fileSystem.FileExists(path)) {
                fileSystem.DeleteFile(path);
            }
        }

        /// <summary>
        /// Renames a file or folder, on disk and in the project. A link is renamed in the project only.
        /// </summary>
        internal void RenameNode(ProjectItemNode node, string newName) {
            CheckItemName(newName);
            if (node.Name == newName) {
                return;
            }
            string oldName = node.Name;

            if (node.IsFolder) {
                UPath oldPath = node.FullPath;
                string oldRelative = node.DisplayPath;
                string newRelative = ParentOf(oldRelative).Length == 0 ? newName : ParentOf(oldRelative) + "\\" + newName;
                if (fileSystem.DirectoryExists(oldPath)) {
                    fileSystem.MoveDirectory(oldPath, SolutionPaths.Resolve(ProjectDirectory, newRelative));
                }
                foreach (ProjectModelItem item in model.Items) {
                    string originalInclude = item.Include;
                    item.Include = ReplacePrefix(item.Include, oldRelative, newRelative);
                    if (item.GetMetadata("Link") is { } link) {
                        item.SetMetadata("Link", ReplacePrefix(link, oldRelative, newRelative));
                    }
                    if (item.IsChanged) {
                        Classify(item, originalInclude);
                    }
                }
                node.Name = newName;
                IsDirty = true;
                return;
            }

            ProjectModelItem fileItem = node.Item!;
            string original = fileItem.Include;
            if (node.IsLink) {
                string link = ProjectModel.NormalizePath(fileItem.GetMetadata("Link")!);
                fileItem.SetMetadata("Link", ParentOf(link).Length == 0 ? newName : ParentOf(link) + "\\" + newName);
            } else {
                UPath oldPath = node.FullPath;
                UPath newPath = UPath.Combine(oldPath.GetDirectory(), newName);
                if (fileSystem.FileExists(oldPath)) {
                    fileSystem.MoveFile(oldPath, newPath);
                }
                fileItem.Include = RelativeToProject(newPath);
            }
            foreach (ProjectItemNode child in node.Children.OfType<ProjectItemNode>()) {
                if (child.Item is { } childItem && string.Equals(childItem.GetMetadata("DependentUpon"), oldName, StringComparison.OrdinalIgnoreCase)) {
                    childItem.SetMetadata("DependentUpon", newName);
                    Classify(childItem);
                }
            }
            Classify(fileItem, original);
            node.Name = newName;
        }

        static string ReplacePrefix(string path, string oldPrefix, string newPrefix) {
            string normalized = ProjectModel.NormalizePath(path);
            if (string.Equals(normalized, oldPrefix, StringComparison.OrdinalIgnoreCase)) {
                return newPrefix + (path.EndsWith("\\", StringComparison.Ordinal) || path.EndsWith("/", StringComparison.Ordinal) ? "\\" : string.Empty);
            }
            if (normalized.StartsWith(oldPrefix + "\\", StringComparison.OrdinalIgnoreCase)) {
                return newPrefix + normalized.Substring(oldPrefix.Length) + (path.EndsWith("\\", StringComparison.Ordinal) ? "\\" : string.Empty);
            }
            return path;
        }

        /// <summary>
        /// Changes the item type (build action) of a file.
        /// </summary>
        internal void SetItemType(ProjectItemNode node, string itemType) {
            if (node.Item is not { } item || string.IsNullOrWhiteSpace(itemType) || item.ItemType == itemType) {
                return;
            }
            item.ItemType = itemType;
            Classify(item);
        }

        /// <summary>
        /// Copies a file to a new path and points its item there.
        /// </summary>
        internal void SaveItemAs(ProjectItemNode node, UPath newPath) {
            if (node.IsFolder || node.Item is not { } item) {
                throw new InvalidOperationException("Only files can be saved under another name");
            }
            UPath oldPath = node.FullPath;
            if (oldPath != newPath) {
                fileSystem.CreateDirectory(newPath.GetDirectory());
                fileSystem.CopyFile(oldPath, newPath, overwrite: true);
            }
            MoveItem(node, item, newPath);
        }

        void MoveItem(ProjectItemNode node, ProjectModelItem item, UPath newPath) {
            string original = item.Include;
            item.Include = RelativeToProject(newPath);
            item.SetMetadata("Link", IsInProjectDirectory(newPath) ? null : newPath.GetName());
            Classify(item, original);
            hierarchy.RemoveItem(node);
            CreateFileNode(item);
        }

        /// <summary>
        /// Rewrites item paths for a project file that moves to another folder.
        /// </summary>
        void RebaseItems(UPath oldDirectory, UPath newDirectory) {
            foreach (ProjectModelItem item in model.Items) {
                if (item.ItemType is ProjectItemTypes.Reference or ProjectItemTypes.PackageReference or ProjectItemTypes.Using) {
                    if (item.GetMetadata("HintPath") is { } hintPath) {
                        item.SetMetadata("HintPath", SolutionPaths.MakeRelative(newDirectory, SolutionPaths.Resolve(oldDirectory, hintPath)));
                    }
                    continue;
                }
                string original = item.Include;
                UPath full = SolutionPaths.Resolve(oldDirectory, item.Include);
                item.Include = SolutionPaths.MakeRelative(newDirectory, full) + (original.EndsWith("\\", StringComparison.Ordinal) ? "\\" : string.Empty);
                Classify(item, original);
            }
            RebuildHierarchy();
        }

        #endregion

        #region IVsProject

        bool TryGetNode(uint itemid, out VSHierarchyNode node) => hierarchy.TryGetItem(itemid, out node!);

        /// <summary>
        /// The folder an item ID stands for: a folder, the root, or the folder of a file.
        /// </summary>
        bool TryGetFolder(uint itemid, out VSHierarchyNode folder) {
            folder = hierarchy.Root;
            if (!TryGetNode(itemid, out VSHierarchyNode node)) {
                return false;
            }
            folder = node is ProjectItemNode { IsFolder: false } file ? file.Folder : node;
            return true;
        }

        public int IsDocumentInProject(string pszMkDocument, out int pfFound, VSDOCUMENTPRIORITY[] pdwPriority, out uint pitemid) {
            int hr = IsDocumentInProject2(pszMkDocument, out pfFound, out int priority, out pitemid);
            if (pdwPriority is { Length: > 0 }) {
                pdwPriority[0] = (VSDOCUMENTPRIORITY)priority;
            }
            return hr;
        }

        /// <summary>
        /// Whether a document belongs to the project: DP_Standard if it does, DP_CanAddAsNonMember for a file
        /// in the project folder that is not in the project, DP_Unsupported otherwise.
        /// </summary>
        public int IsDocumentInProject2(string pszMkDocument, out int pfFound, out int pdwPriority2, out uint pitemid) {
            ProjectItemNode? node = string.IsNullOrEmpty(pszMkDocument) ? null : FindNode(pszMkDocument);
            if (node is { IsFolder: false }) {
                pfFound = 1;
                pdwPriority2 = (int)VSDOCUMENTPRIORITY.DP_Standard;
                pitemid = node.ItemID;
                return HResult.S_OK;
            }
            pfFound = 0;
            pitemid = VSItemID.Nil;
            bool inFolder = !string.IsNullOrEmpty(pszMkDocument) && IsInProjectDirectory(SolutionPaths.ToUPath(pszMkDocument));
            pdwPriority2 = (int)(inFolder ? VSDOCUMENTPRIORITY.DP_CanAddAsNonMember : VSDOCUMENTPRIORITY.DP_Unsupported);
            return HResult.S_OK;
        }

        /// <summary>
        /// The document of an item: the full path of a file or folder, or of the project file for the root.
        /// </summary>
        public int GetMkDocument(uint itemid, out string pbstrMkDocument) {
            if (!hierarchy.TryGetItem(itemid, out VSHierarchyNode? child)) {
                pbstrMkDocument = string.Empty;
                return HResult.DISP_E_MEMBERNOTFOUND;
            }

            switch (child.ExternalObject) {
                case EnvDTE.ProjectItem projectItem:
                    pbstrMkDocument = projectItem.FileNames[1];
                    return HResult.S_OK;

                case EnvDTE.Project project:
                    pbstrMkDocument = project.FileName;
                    return HResult.S_OK;

                default:
                    pbstrMkDocument = string.Empty;
                    return HResult.DISP_E_MEMBERNOTFOUND;
            }
        }

        public int OpenItem(uint itemid, ref Guid rguidLogicalView, nint punkDocDataExisting, out IVsWindowFrame ppWindowFrame) {
            Guid editor = Guid.Empty;
            return OpenItemWithSpecific(itemid, 0, ref editor, null!, ref rguidLogicalView, punkDocDataExisting, out ppWindowFrame);
        }

        public int ReopenItem(uint itemid, ref Guid rguidEditorType, string pszPhysicalView, ref Guid rguidLogicalView, nint punkDocDataExisting, out IVsWindowFrame ppWindowFrame) {
            return OpenItemWithSpecific(itemid, 0, ref rguidEditorType, pszPhysicalView, ref rguidLogicalView, punkDocDataExisting, out ppWindowFrame);
        }

        /// <summary>
        /// Opens a file in an editor, through <see cref="IProjectSystemUtilityService.OpenDocument"/>.
        /// </summary>
        /// <returns>S_OK, E_INVALIDARG for an unknown item or a folder, or E_FAIL if the host opened no window.</returns>
        public int OpenItemWithSpecific(uint itemid, uint grfEditorFlags, ref Guid rguidEditorType, string pszPhysicalView, ref Guid rguidLogicalView, nint punkDocDataExisting, out IVsWindowFrame ppWindowFrame) {
            ppWindowFrame = null!;
            if (!TryGetNode(itemid, out VSHierarchyNode node) || node is not ProjectItemNode { IsFolder: false } file) {
                return HResult.E_INVALIDARG;
            }
            ppWindowFrame = utilityService.OpenDocument(file.FullPath.ToString(), rguidEditorType, pszPhysicalView, rguidLogicalView)!;
            return ppWindowFrame is null ? HResult.E_FAIL : HResult.S_OK;
        }

        public int GetItemContext(uint itemid, out OLEServiceProvider ppSP) {
            ppSP = hierarchy.Site!;
            return HResult.S_OK;
        }

        /// <summary>
        /// A file name that does not exist yet in a folder: Class1.cs, Class2.cs... for the root "Class".
        /// A root that already ends with a digit is tried as it is first.
        /// </summary>
        public int GenerateUniqueItemName(uint itemidLoc, string pszExt, string pszSuggestedRoot, out string pbstrItemName) {
            pbstrItemName = string.Empty;
            if (!TryGetFolder(itemidLoc, out VSHierarchyNode folder)) {
                return HResult.E_INVALIDARG;
            }
            UPath folderPath = FolderPath(folder);
            string extension = pszExt ?? string.Empty;
            string root = string.IsNullOrEmpty(pszSuggestedRoot) ? "Item" : pszSuggestedRoot;
            string candidate = char.IsDigit(root[root.Length - 1]) ? root : root + "1";
            while (Taken(candidate + extension)) {
                candidate = NameUtils.GenerateUniqueName(candidate);
            }
            pbstrItemName = candidate + extension;
            return HResult.S_OK;

            bool Taken(string name) => fileSystem.FileExists(UPath.Combine(folderPath, name))
                || fileSystem.DirectoryExists(UPath.Combine(folderPath, name))
                || folder.Children.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        public int AddItem(uint itemidLoc, VSADDITEMOPERATION dwAddItemOperation, string pszItemName, uint cFilesToOpen, string[] rgpszFilesToOpen, nint hwndDlgOwner, VSADDRESULT[] pResult) {
            Guid editor = Guid.Empty;
            Guid view = Guid.Empty;
            return AddItemWithSpecific(itemidLoc, dwAddItemOperation, pszItemName, cFilesToOpen, rgpszFilesToOpen, hwndDlgOwner, 0, ref editor, null!, ref view, pResult);
        }

        /// <summary>
        /// Adds items to a folder.
        /// </summary>
        /// <param name="itemidLoc">The folder (a file stands for its folder).</param>
        /// <param name="dwAddItemOperation">
        /// OPENFILE adds existing files (copied into the folder unless they are already there), LINKTOFILE links
        /// them, CLONEFILE copies the template <paramref name="rgpszFilesToOpen"/>[0] as <paramref name="pszItemName"/>,
        /// RUNWIZARD runs the item template <paramref name="rgpszFilesToOpen"/>[0].
        /// </param>
        /// <param name="pszItemName">The name of the new item, for CLONEFILE and RUNWIZARD.</param>
        /// <param name="cFilesToOpen">The number of files.</param>
        /// <param name="rgpszFilesToOpen">The files or the template.</param>
        /// <param name="hwndDlgOwner">Not used.</param>
        /// <param name="grfEditorFlags">__VSSPECIFICEDITORFLAGS; with VSSPECIFICEDITOR_DoOpen the new items are opened.</param>
        /// <param name="rguidEditorType">The editor to open them with.</param>
        /// <param name="pszPhysicalView">The physical view to open.</param>
        /// <param name="rguidLogicalView">The logical view to open.</param>
        /// <param name="pResult">Receives ADDRESULT_Success or ADDRESULT_Failure.</param>
        /// <returns>S_OK, E_INVALIDARG, or the HRESULT of the failure.</returns>
        public int AddItemWithSpecific(uint itemidLoc, VSADDITEMOPERATION dwAddItemOperation, string pszItemName, uint cFilesToOpen, string[] rgpszFilesToOpen, nint hwndDlgOwner, uint grfEditorFlags, ref Guid rguidEditorType, string pszPhysicalView, ref Guid rguidLogicalView, VSADDRESULT[] pResult) {
            SetResult(VSADDRESULT.ADDRESULT_Failure);
            if (!TryGetFolder(itemidLoc, out VSHierarchyNode folder)) {
                return HResult.E_INVALIDARG;
            }
            string[] files = (rgpszFilesToOpen ?? Array.Empty<string>()).Take((int)cFilesToOpen).ToArray();
            List<ProjectItemNode> added = new();
            try {
                switch (dwAddItemOperation) {
                    case VSADDITEMOPERATION.VSADDITEMOP_OPENFILE:
                        foreach (string file in files) {
                            UPath path = SolutionPaths.ToUPath(file);
                            added.Add(AddExistingFile(folder, path, copy: path.GetDirectory() != FolderPath(folder)));
                        }
                        break;
                    case VSADDITEMOPERATION.VSADDITEMOP_LINKTOFILE:
                        foreach (string file in files) {
                            added.Add(AddLink(folder, SolutionPaths.ToUPath(file)));
                        }
                        break;
                    case VSADDITEMOPERATION.VSADDITEMOP_CLONEFILE:
                        if (files.Length == 0 || string.IsNullOrEmpty(pszItemName)) {
                            return HResult.E_INVALIDARG;
                        }
                        added.Add(CloneFile(folder, SolutionPaths.ToUPath(files[0]), pszItemName));
                        break;
                    case VSADDITEMOPERATION.VSADDITEMOP_RUNWIZARD:
                        if (files.Length == 0 || string.IsNullOrEmpty(pszItemName)) {
                            return HResult.E_INVALIDARG;
                        }
                        added.AddRange(RunItemTemplate(folder, SolutionPaths.ToUPath(files[0]), pszItemName));
                        break;
                    default:
                        return HResult.E_INVALIDARG;
                }
            } catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException or InvalidDataException or UnauthorizedAccessException) {
                return ex.HResult < 0 ? ex.HResult : HResult.E_FAIL;
            }

            SetResult(VSADDRESULT.ADDRESULT_Success);
            if ((grfEditorFlags & (uint)__VSSPECIFICEDITORFLAGS.VSSPECIFICEDITOR_DoOpen) != 0) {
                foreach (ProjectItemNode node in added.Where(x => !x.IsFolder)) {
                    utilityService.OpenDocument(node.FullPath.ToString(), rguidEditorType, pszPhysicalView, rguidLogicalView);
                }
            }
            return HResult.S_OK;

            void SetResult(VSADDRESULT result) {
                if (pResult is { Length: > 0 }) {
                    pResult[0] = result;
                }
            }
        }

        /// <summary>
        /// Removes an item from the project; the file stays on disk.
        /// </summary>
        public int RemoveItem(uint dwReserved, uint itemid, out int pfResult) {
            pfResult = 0;
            if (!TryGetNode(itemid, out VSHierarchyNode node) || node is not ProjectItemNode item) {
                return HResult.E_INVALIDARG;
            }
            RemoveNode(item, deleteFromStorage: false);
            pfResult = 1;
            return HResult.S_OK;
        }

        /// <summary>
        /// Points an item at a file that was moved or renamed (the file is already at its new path).
        /// </summary>
        public int TransferItem(string pszMkDocumentOld, string pszMkDocumentNew, IVsWindowFrame punkWindowFrame) {
            ProjectItemNode? node = FindNode(pszMkDocumentOld);
            if (node is not { IsFolder: false, Item: { } item }) {
                return HResult.E_INVALIDARG;
            }
            MoveItem(node, item, SolutionPaths.ToUPath(pszMkDocumentNew));
            return HResult.S_OK;
        }

        #endregion

        #region Item Types and File Ending With

        IEnumerable<ProjectItemNode> FileNodes => ItemNodes.Where(x => !x.IsFolder);

        /// <summary>
        /// Whether there's a file in this project that ends with <paramref name="pszEndingWith"/>.
        /// </summary>
        /// <param name="pszEndingWith">String that a filename must end with</param>
        /// <param name="pfDoesContain">1 is moved here if a file ending with <paramref name="pszEndingWith"/> was found... otherwise, 0.</param>
        /// <returns>S_OK</returns>
        public int ContainsFileEndingWith(string pszEndingWith, out int pfDoesContain) {
            // filenames are case-insensitive
            pfDoesContain = FileNodes.Any(x => x.Name.EndsWith(pszEndingWith, FileStringComparison)) ? 1 : 0;
            return HResult.S_OK;
        }

        /// <summary>
        /// Whether there's a file in this project whose item type is <paramref name="pszItemType"/>.
        /// </summary>
        /// <param name="pszItemType">The item type</param>
        /// <param name="pfDoesContain">1 is moved here if a file with <paramref name="pszItemType"/>... otherwise, 0.</param>
        /// <returns>S_OK</returns>
        public int ContainsFileWithItemType(string pszItemType, out int pfDoesContain) {
            pfDoesContain = FileNodes.Any(x => string.Equals(x.Item?.ItemType, pszItemType, StringComparison.OrdinalIgnoreCase)) ? 1 : 0;
            return HResult.S_OK;
        }

        public int GetFilesEndingWith(string pszEndingWith, uint celt, uint[] rgItemids, out uint pcActual) {
            return FillItemIDs(FileNodes.Where(x => x.Name.EndsWith(pszEndingWith, FileStringComparison)), celt, rgItemids, out pcActual);
        }

        public int GetFilesWithItemType(string pszItemType, uint celt, uint[] rgItemids, out uint pcActual) {
            return FillItemIDs(FileNodes.Where(x => string.Equals(x.Item?.ItemType, pszItemType, StringComparison.OrdinalIgnoreCase)), celt, rgItemids, out pcActual);
        }

        /// <summary>
        /// Writes up to <paramref name="celt"/> item IDs; <paramref name="pcActual"/> gets the total, as the
        /// interface asks (call with 0 to learn the size).
        /// </summary>
        static int FillItemIDs(IEnumerable<ProjectItemNode> nodes, uint celt, uint[] rgItemids, out uint pcActual) {
            int actual = 0;
            foreach (ProjectItemNode node in nodes) {
                if (rgItemids is not null && actual < celt && actual < rgItemids.Length) {
                    rgItemids[actual] = node.ItemID;
                }
                actual++;
            }
            pcActual = (uint)actual;
            return HResult.S_OK;
        }

        #endregion
    }
}
