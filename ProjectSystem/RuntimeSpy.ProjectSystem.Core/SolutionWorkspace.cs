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
using RuntimeSpy.ProjectSystem.Core.Utils;
using RuntimeSpy.VirtualMachine;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   The solution of the IDE, stored on the disk of the virtual machine, with the operations that
    ///   Solution Explorer and the New Project window offer.
    /// </para>
    /// <para>
    ///   Each operation validates its input first, checks that the disk has room, and updates the disk
    ///   usage afterwards. The message of what it throws can be shown to the user.
    /// </para>
    /// </summary>
    public sealed class SolutionWorkspace {
        public const string SolutionItemsFolderName = "Solution Items";
        const string NEW_FOLDER_NAME = "NewFolder";

        // Room asked for before writing the solution file, on top of its current size.
        const long SOLUTION_FILE_HEADROOM = 64 * 1024;

        readonly VMDisk disk;
        readonly IdeSolution solution;

        /// <summary>
        /// Creates the workspace. No solution is open yet.
        /// </summary>
        /// <param name="disk">The disk of the virtual machine.</param>
        /// <param name="utilityService">The windows the project system needs from the host.</param>
        /// <param name="projectFactories">The project types that can be loaded, or null for none.</param>
        public SolutionWorkspace(VMDisk disk, IProjectSystemUtilityService utilityService, ProjectFactoryCatalog? projectFactories = null) {
            this.disk = disk;
            DTE = new RuntimeSpyDTE();
            ProjectFactoryCatalog factories = projectFactories ?? new(Array.Empty<Lazy<IVsProjectFactory, ProjectFactoryMetadata>>());
            UPath placeholder = UPath.Combine(DefaultLocation, "Solution1.sln");
            solution = new IdeSolution(new FileEntry(disk.FileSystem, placeholder), DTE, utilityService, factories);
            DTE.Attach(solution);
        }

        /// <summary>
        /// Raised after an operation changed files on the disk.
        /// </summary>
        public event EventHandler? StorageChanged;

        /// <summary>
        /// Raised after the file of a solution item was renamed, with the old and the new path.
        /// </summary>
        public event Action<UPath, UPath>? FileRenamed;

        /// <summary>
        /// The folder new solutions are created in, unless the user chooses another one.
        /// </summary>
        public static UPath DefaultLocation => UPath.Combine(StoragePaths.DriveRoot, "source/repos");

        public RuntimeSpyDTE DTE { get; }
        public Solution Solution => solution;
        public IFileSystem FileSystem => disk.FileSystem;
        public bool IsOpen => solution.IsOpen;

        /// <summary>
        /// Whether the open solution, or one of its projects, has changes that <see cref="SaveAsync"/> would write.
        /// </summary>
        public bool HasUnsavedChanges => IsOpen && (solution.IsDirty || DirtyProjects.Any());

        IEnumerable<Project> DirtyProjects => solution.ProjectNodes.Select(x => x.ExternalObject).OfType<Project>().Where(x => x.IsDirty);

        #region The solution

        /// <summary>
        /// Creates an empty solution in a new folder with the same name, as Visual Studio does, and opens it.
        /// </summary>
        /// <param name="location">The folder to create the solution folder in. It is created if needed.</param>
        /// <param name="name">The solution name, without an extension.</param>
        /// <exception cref="ArgumentException">The name is not valid.</exception>
        /// <exception cref="IOException">The solution exists already, or the disk is full.</exception>
        /// <exception cref="InvalidOperationException">The open solution has unsaved changes.</exception>
        public void CreateBlankSolution(UPath location, string name) {
            StoragePaths.EnsureValidName(name);
            EnsureNoUnsavedChanges();

            string fileName = name + ".sln";
            UPath directory = StoragePaths.FindChild(FileSystem, location, name) ?? UPath.Combine(location, name);
            if (FileSystem.FileExists(directory)) {
                throw new IOException($"A file named '{name}' already exists in '{StoragePaths.ToDisplay(location)}'.");
            }
            if (StoragePaths.FindChild(FileSystem, directory, fileName) is UPath existing) {
                throw new IOException($"'{StoragePaths.ToDisplay(existing)}' already exists. Choose another name or location.");
            }
            EnsureSpace(SOLUTION_FILE_HEADROOM);

            try {
                FileSystem.CreateDirectory(directory);
                // The extension is given explicitly: a name such as "Parser.slnx" is a name here, not a format.
                Marshal.ThrowExceptionForHR(solution.CreateSolution(directory.ToString(), fileName, 0));
                solution.VSHierarchy.Root.IsExpanded = true;
            } finally {
                OnStorageChanged();
            }
        }

        /// <summary>
        /// Opens a .sln or .slnx file.
        /// </summary>
        /// <param name="file">The solution file.</param>
        /// <returns>A task that completes when the solution is open.</returns>
        /// <exception cref="InvalidOperationException">The open solution has unsaved changes.</exception>
        public async Task OpenAsync(UPath file) {
            EnsureNoUnsavedChanges();
            await solution.OpenAsync(file.ToString());
            solution.VSHierarchy.Root.IsExpanded = true;
        }

        /// <summary>
        /// Writes the solution file, and the files of the projects that changed.
        /// </summary>
        /// <returns>A task that completes when the files are written.</returns>
        /// <exception cref="IOException">The disk is full.</exception>
        public async Task SaveAsync() {
            UPath file = solution.SolutionFile.Path;
            long currentLength = FileSystem.FileExists(file) ? FileSystem.GetFileLength(file) : 0;
            EnsureSpace(currentLength + SOLUTION_FILE_HEADROOM);
            try {
                foreach (Project project in DirtyProjects.ToArray()) {
                    project.Save();
                }
                await solution.SaveAsync();
            } finally {
                OnStorageChanged();
            }
        }

        /// <summary>
        /// Closes the solution. Unsaved changes are lost, so ask the user and call <see cref="SaveAsync"/> first.
        /// </summary>
        public void CloseWithoutSaving() {
            if (IsOpen) {
                solution.Close(SaveFirst: false);
            }
        }

        void EnsureNoUnsavedChanges() {
            if (HasUnsavedChanges) {
                throw new InvalidOperationException("The open solution has unsaved changes. Save or close it first.");
            }
        }

        #endregion

        #region Solution folders and items

        /// <summary>
        /// Adds a solution folder with a free name (NewFolder1, NewFolder2...), for the user to rename.
        /// </summary>
        /// <param name="selected">The selected node: the folder goes into the solution folder it is, or is in.</param>
        /// <returns>The node of the new folder.</returns>
        /// <exception cref="InvalidOperationException">No solution is open.</exception>
        public SolutionItemNode AddSolutionFolder(VSHierarchyNode? selected) {
            EnsureOpen();
            SolutionItemNode? parent = GetContainingFolder(selected);
            int number = 1;
            while (FindFolder(parent, NEW_FOLDER_NAME + number) is not null) {
                number++;
            }
            return AddSolutionFolder(parent, NEW_FOLDER_NAME + number);
        }

        /// <summary>
        /// Adds a solution folder.
        /// </summary>
        /// <param name="parent">The solution folder to add it to, or null for the solution itself.</param>
        /// <param name="name">The folder name.</param>
        /// <returns>The node of the new folder.</returns>
        /// <exception cref="ArgumentException">The name is not valid.</exception>
        /// <exception cref="InvalidOperationException">No solution is open, or the folder exists already.</exception>
        public SolutionItemNode AddSolutionFolder(SolutionItemNode? parent, string name) {
            EnsureOpen();
            StoragePaths.EnsureValidName(name);
            EnsureFolderNameIsFree(parent, name, null);
            SolutionItemNode node = ((SolutionFolderProject)solution.AddSolutionFolder(parent, name)).Node;
            (parent ?? solution.VSHierarchy.Root).IsExpanded = true;
            return node;
        }

        /// <summary>
        /// Creates an empty file next to the solution file and adds it as a solution item.
        /// </summary>
        /// <param name="selected">The selected node. Outside of a solution folder, the item goes to the "Solution Items" folder.</param>
        /// <param name="fileName">The name of the file.</param>
        /// <returns>The node of the new item.</returns>
        /// <exception cref="ArgumentException">The name is not valid.</exception>
        /// <exception cref="IOException">The file exists already, or the disk is full.</exception>
        /// <exception cref="InvalidOperationException">No solution is open.</exception>
        public SolutionItemNode AddNewItem(VSHierarchyNode? selected, string fileName) {
            EnsureOpen();
            StoragePaths.EnsureValidName(fileName);
            UPath directory = solution.SolutionDirectoryPath;
            if (StoragePaths.FindChild(FileSystem, directory, fileName) is UPath existing) {
                throw new IOException($"'{StoragePaths.ToDisplay(existing)}' already exists. Use Add Existing Item to add it to the solution.");
            }
            EnsureSpace(0);
            UPath path = UPath.Combine(directory, fileName);
            try {
                FileSystem.CreateDirectory(directory);
                FileSystem.WriteAllBytes(path, Array.Empty<byte>());
                return AddExistingItem(selected, path);
            } finally {
                OnStorageChanged();
            }
        }

        /// <summary>
        /// Adds a file as a solution item, leaving it where it is.
        /// </summary>
        /// <param name="selected">The selected node. Outside of a solution folder, the item goes to the "Solution Items" folder.</param>
        /// <param name="file">The file.</param>
        /// <returns>The node of the new item.</returns>
        /// <exception cref="FileNotFoundException">The file does not exist.</exception>
        /// <exception cref="InvalidOperationException">No solution is open, or the folder has the file already.</exception>
        public SolutionItemNode AddExistingItem(VSHierarchyNode? selected, UPath file) {
            EnsureOpen();
            if (!FileSystem.FileExists(file)) {
                throw new FileNotFoundException($"'{StoragePaths.ToDisplay(file)}' does not exist.");
            }
            SolutionItemNode folder = GetContainingFolder(selected)
                ?? FindFolder(null, SolutionItemsFolderName)
                ?? AddSolutionFolder(null, SolutionItemsFolderName);
            if (folder.Children.OfType<SolutionItemNode>().Any(x => x.IsFile && SolutionPaths.AreSame(x.FilePath, file.ToString()))) {
                throw new InvalidOperationException($"'{file.GetName()}' is already in the folder '{folder.Name}'.");
            }
            SolutionItemNode node = ((SolutionFolderItem)solution.AddSolutionItem(folder, file.ToString(), copy: false)).Node;
            folder.IsExpanded = true;
            return node;
        }

        /// <summary>
        /// Renames a solution folder, or a solution item together with its file.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <param name="newName">The new name.</param>
        /// <exception cref="ArgumentException">The name is not valid.</exception>
        /// <exception cref="IOException">A file with the new name exists already.</exception>
        /// <exception cref="InvalidOperationException">A folder with the new name exists already, or the node cannot be renamed.</exception>
        public void Rename(SolutionItemNode node, string newName) {
            newName = newName.Trim();
            if (newName == node.Name) {
                return;
            }
            StoragePaths.EnsureValidName(newName);
            if (node.IsFolder) {
                EnsureFolderNameIsFree(node.Parent as SolutionItemNode, newName, node);
                solution.RenameFolder(node, newName);
            } else if (node.IsFile) {
                UPath oldPath = SolutionPaths.ToUPath(node.FilePath!);
                if (StoragePaths.FindChild(FileSystem, oldPath.GetDirectory(), newName) is UPath existing && existing != oldPath) {
                    throw new IOException($"'{StoragePaths.ToDisplay(existing)}' already exists.");
                }
                solution.RenameSolutionItem(node, newName);
                FileRenamed?.Invoke(oldPath, SolutionPaths.ToUPath(node.FilePath!));
                OnStorageChanged();
            } else {
                throw new InvalidOperationException("Projects cannot be renamed yet.");
            }
        }

        /// <summary>
        /// Removes a node from the solution.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <param name="deleteFile">For a solution item, whether to delete its file too.</param>
        public void Remove(SolutionItemNode node, bool deleteFile = false) {
            solution.RemoveNode(node, deleteFile
                ? (uint)__VSDELETEITEMOPERATION.DELITEMOP_DeleteFromStorage
                : (uint)__VSDELETEITEMOPERATION.DELITEMOP_RemoveFromProject);
            if (deleteFile) {
                OnStorageChanged();
            }
        }

        /// <summary>
        /// The solution folder a node is, or is in; null for one directly under the solution.
        /// </summary>
        static SolutionItemNode? GetContainingFolder(VSHierarchyNode? node) {
            while (node is not null and not SolutionItemNode { IsFolder: true }) {
                node = node.Parent;
            }
            return node as SolutionItemNode;
        }

        SolutionItemNode? FindFolder(SolutionItemNode? parent, string name) {
            return (parent ?? solution.VSHierarchy.Root).Children
                .OfType<SolutionItemNode>()
                .FirstOrDefault(x => x.IsFolder && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        void EnsureFolderNameIsFree(SolutionItemNode? parent, string name, SolutionItemNode? except) {
            SolutionItemNode? existing = FindFolder(parent, name);
            if (existing is not null && existing != except) {
                throw new InvalidOperationException($"There is already a solution folder named '{existing.Name}' here.");
            }
        }

        #endregion

        void EnsureOpen() {
            if (!IsOpen) {
                throw new InvalidOperationException("No solution is open.");
            }
        }

        /// <summary>
        /// Runs an operation that adds files to the disk: checks that they fit, and updates the disk usage afterwards.
        /// </summary>
        /// <param name="lengths">The sizes of the files, in bytes.</param>
        /// <param name="operation">The operation.</param>
        /// <returns>A task that completes when the operation has.</returns>
        /// <exception cref="IOException">There is not enough space.</exception>
        public async Task AddFilesAsync(IEnumerable<long> lengths, Func<Task> operation) {
            EnsureSpace(lengths.Sum(VMDisk.GetChargedBytes));
            try {
                await operation();
            } finally {
                OnStorageChanged();
            }
        }

        void EnsureSpace(long bytes) {
            disk.RecalculateUsage();
            if (disk.UsedBytes + VMDisk.GetChargedBytes(bytes) > disk.QuotaBytes) {
                throw new IOException("There is not enough space on Local Disk (C:).");
            }
        }

        void OnStorageChanged() {
            disk.RecalculateUsage();
            StorageChanged?.Invoke(this, EventArgs.Empty);
        }

        sealed class IdeSolution : Solution {
            public IdeSolution(FileEntry fileEntry, IPsDTE dte, IProjectSystemUtilityService utilityService, ProjectFactoryCatalog projectFactories)
                : base(fileEntry, dte, utilityService, projectFactories) {
            }

            /// <summary>
            /// There are no user options to store yet.
            /// </summary>
            /// <returns>S_OK</returns>
            public override int WriteUserOptsFile() => HResult.S_OK;
        }
    }
}
