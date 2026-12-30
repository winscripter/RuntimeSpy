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
using Microsoft.VisualStudio.SolutionPersistence.Model;
using Microsoft.VisualStudio.SolutionPersistence.Serializer;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    // Opening, creating, saving and closing the solution file.
    //
    // The SolutionModel (Microsoft.VisualStudio.SolutionPersistence) is what gets written to the .sln or
    // .slnx file. Every change made through the solution (adding a project, a folder, a solution item...)
    // updates the model and the hierarchy together, so saving is only a matter of serializing the model.
    //
    // The serializers are asynchronous. The IVsSolution and EnvDTE methods are not, so they wait for them;
    // the solution file is read into memory first, so in practice the serializers finish without
    // yielding. In the browser, prefer OpenAsync and SaveAsync.
    partial class Solution {
        SolutionModel? model;
        bool isTemporary;

        /// <summary>
        /// The parsed solution file, or null when no solution is open.
        /// </summary>
        internal SolutionModel? Model => model;

        /// <summary>
        /// The build manager, as its concrete type; null if a subclass replaced it with another implementation.
        /// </summary>
        internal SolutionBuild? SolutionBuildManager => SolutionBuild as SolutionBuild;

        /// <summary>
        /// The file system the solution lives in.
        /// </summary>
        public IFileSystem FileSystem => slnFile.FileSystem;

        /// <summary>
        /// The folder of the solution file.
        /// </summary>
        public UPath SolutionDirectoryPath => slnFile.Path.GetDirectory();

        /// <summary>
        /// Whether the solution was created with CSF_TEMPORARY and has not been saved yet (a deferred-save
        /// solution, as Visual Studio creates when a project is opened on its own).
        /// </summary>
        public bool IsTemporary => isTemporary;

        static bool IsSolutionFile(UPath path) {
            string? extension = path.GetExtensionWithDot();
            return string.Equals(extension, ".sln", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".slnx", StringComparison.OrdinalIgnoreCase);
        }

        static bool IsSlnx(UPath path) => string.Equals(path.GetExtensionWithDot(), ".slnx", StringComparison.OrdinalIgnoreCase);

        static Task<SolutionModel> ReadModelAsync(UPath path, Stream stream, CancellationToken cancellationToken) {
            return IsSlnx(path)
                ? SolutionSerializers.SlnXml.OpenAsync(stream, cancellationToken)
                : SolutionSerializers.SlnFileV12.OpenAsync(stream, cancellationToken);
        }

        static Task WriteModelAsync(UPath path, Stream stream, SolutionModel solutionModel, CancellationToken cancellationToken) {
            return IsSlnx(path)
                ? SolutionSerializers.SlnXml.SaveAsync(stream, solutionModel, cancellationToken)
                : SolutionSerializers.SlnFileV12.SaveAsync(stream, solutionModel, cancellationToken);
        }

        SolutionModel EnsureModel() {
            if (model is null) {
                throw new InvalidOperationException("No solution is open");
            }
            return model;
        }

        /// <summary>
        /// Opens an empty temporary solution next to the current solution file if no solution is open, like
        /// Visual Studio does when a project is added with no solution open.
        /// </summary>
        void EnsureSolutionOpen() {
            if (IsOpen && model is not null) {
                return;
            }
            int hr = CreateSolution(SolutionRootDirectory, SolutionName, (uint)__VSCREATESOLUTIONFLAGS.CSF_TEMPORARY);
            if (hr < 0) {
                throw new InvalidOperationException($"Could not create a solution (0x{hr:X8})");
            }
        }

        #region Open

        /// <summary>
        /// <para>
        ///   Opens a solution file (.sln or .slnx) and loads its projects. If <paramref name="fileName"/> is
        ///   a project file instead, a temporary solution is created next to it and the project is added to it.
        /// </para>
        /// <para>
        ///   An open solution is closed first. It must not have unsaved changes: there are no modal
        ///   prompts, so save it or close it yourself before opening another one.
        /// </para>
        /// </summary>
        /// <param name="fileName">The solution or project file.</param>
        /// <param name="cancellationToken">Cancels reading the file.</param>
        /// <returns>A task that completes when the solution is open.</returns>
        /// <exception cref="FileNotFoundException">The file does not exist.</exception>
        /// <exception cref="InvalidOperationException">The open solution has unsaved changes.</exception>
        public async Task OpenAsync(string fileName, CancellationToken cancellationToken = default) {
            UPath path = SolutionPaths.ToUPath(fileName);
            if (!FileSystem.FileExists(path)) {
                throw new FileNotFoundException("The solution file does not exist", path.ToString());
            }
            CloseBeforeReplacing();

            if (!IsSolutionFile(path)) {
                // A project on its own: VS creates a temporary solution with the same name.
                Marshal.ThrowExceptionForHR(CreateSolution(path.GetDirectory().ToString(), path.GetNameWithoutExtension()!, (uint)__VSCREATESOLUTIONFLAGS.CSF_TEMPORARY));
                AddFromFile(path.ToString(), false, null);
                return;
            }

            SolutionModel loaded;
            using (MemoryStream stream = new(FileSystem.ReadAllBytes(path), writable: false)) {
                loaded = await ReadModelAsync(path, stream, cancellationToken).ConfigureAwait(false);
            }

            slnFile = new FileEntry(FileSystem, path);
            vsHierarchy.Root.Name = slnFile.NameWithoutExtension;
            model = loaded;
            isTemporary = false;
            BuildHierarchyFromModel(loaded);
            SolutionBuildManager?.LoadConfigurations(loaded);
            IsDirty = false;

            dte2.NotifySolutionOpen();
            RaiseAfterOpenSolution(newSolution: false);
        }

#pragma warning disable VSTHRD002 // EnvDTE and IVsSolution are synchronous; the file is read into memory first, so the serializer does not yield.
        public void Open(string FileName) => _ = OpenAsync(FileName);   // ! .GetAwaiter().GetResult() causes a crash in Blazor WASM
#pragma warning restore VSTHRD002

        /// <summary>
        /// Opens a solution or a project file.
        /// </summary>
        /// <param name="grfOpenOpts">__VSSLNOPENOPTIONS. With SLNOPENOPT_AddToCurrent, a project file is added to the open solution.</param>
        /// <param name="pszFilename">The solution or project file.</param>
        /// <returns>S_OK, or the HRESULT of the failure.</returns>
        public int OpenSolutionFile(uint grfOpenOpts, string pszFilename) {
            try {
                UPath path = SolutionPaths.ToUPath(pszFilename);
                if ((grfOpenOpts & (uint)__VSSLNOPENOPTIONS.SLNOPENOPT_AddToCurrent) != 0 && IsOpen && !IsSolutionFile(path)) {
                    AddFromFile(path.ToString(), false, null);
                } else {
                    Open(path.ToString());
                }
                return HResult.S_OK;
            } catch (Exception ex) {
                return ex.HResult < 0 ? ex.HResult : HResult.E_FAIL;
            }
        }

        /// <summary>
        /// Shows the Open Solution window; the solution is opened when the user picks a file.
        /// </summary>
        /// <param name="pszStartDirectory">The folder to start in, or null for the solution folder.</param>
        /// <param name="fDefaultToAllProjectsFilter">Non-zero to start on the "All Project Files" filter.</param>
        /// <returns>S_OK; the window is not modal.</returns>
        public int OpenSolutionViaDlg(string pszStartDirectory, int fDefaultToAllProjectsFilter) {
            utilityService.ShowOpenSolutionDialog(
                string.IsNullOrEmpty(pszStartDirectory) ? SolutionRootDirectory : pszStartDirectory,
                fDefaultToAllProjectsFilter != 0,
                path => Marshal.ThrowExceptionForHR(OpenSolutionFile(0, path)));
            return HResult.S_OK;
        }

        void BuildHierarchyFromModel(SolutionModel solutionModel) {
            Dictionary<SolutionFolderModel, SolutionItemNode> folderNodes = new();

            foreach (SolutionFolderModel folder in solutionModel.SolutionFolders) {
                SolutionItemNode folderNode = GetFolderNode(folder);
                foreach (string file in folder.Files ?? (IReadOnlyList<string>)Array.Empty<string>()) {
                    vsHierarchy.AddItem(folderNode, CreateFileNode(file));
                }
            }

            foreach (SolutionProjectModel project in solutionModel.SolutionProjects) {
                VSHierarchyNode parent = project.Parent is null ? vsHierarchy.Root : GetFolderNode(project.Parent);
                SolutionItemNode node = CreateProjectNode(project);
                vsHierarchy.AddItem(parent, node);
                LoadProject(node, added: false);
            }

            SolutionItemNode GetFolderNode(SolutionFolderModel folder) {
                if (folderNodes.TryGetValue(folder, out SolutionItemNode? existing)) {
                    return existing;
                }
                VSHierarchyNode parent = folder.Parent is null ? vsHierarchy.Root : GetFolderNode(folder.Parent);
                SolutionItemNode node = CreateFolderNode(folder);
                folderNodes.Add(folder, node);
                vsHierarchy.AddItem(parent, node);
                return node;
            }
        }

        SolutionItemNode CreateFolderNode(SolutionFolderModel folder) {
            SolutionItemNode node = new(this, SolutionItemKind.Folder, folder.ActualDisplayName) {
                Model = folder,
                TypeGuid = folder.TypeId,
            };
            node.ProjectID = folder.Id;
            node.ExternalObject = new SolutionFolderProject(this, node);

            // Like in Visual Studio, a solution folder has a hierarchy of its own, so IVsSolution callers can
            // name it as a parent (SetProjectParent, AddExistingProject...). Its children stay in the solution
            // hierarchy, under the folder node.
            VSHierarchy folderHierarchy = new(folder.ActualDisplayName);
            folderHierarchy.Root.TypeGuid = folder.TypeId;
            folderHierarchy.Root.SetProperty((int)__VSHPROPID.VSHPROPID_ProjectIDGuid, folder.Id);
            folderHierarchy.Root.ExternalObject = node.ExternalObject;
            node.NestedHierarchy = folderHierarchy;
            return node;
        }

        SolutionItemNode CreateFileNode(string storedPath) {
            UPath fullPath = SolutionPaths.Resolve(SolutionDirectoryPath, storedPath);
            SolutionItemNode node = new(this, SolutionItemKind.File, fullPath.GetName()) {
                FilePath = fullPath.ToString(),
                ModelFilePath = storedPath,
            };
            node.ExternalObject = GetParentProjectItem(node);
            return node;
        }

        SolutionItemNode CreateProjectNode(SolutionProjectModel project) {
            UPath fullPath = SolutionPaths.Resolve(SolutionDirectoryPath, project.FilePath);
            SolutionItemNode node = new(this, SolutionItemKind.Project, project.ActualDisplayName) {
                Model = project,
                FilePath = fullPath.ToString(),
                TypeGuid = project.TypeId,
            };
            node.ProjectID = project.Id;
            return node;
        }

        #endregion

        #region Create

        /// <summary>
        /// Creates an empty solution and opens it.
        /// </summary>
        /// <param name="lpszLocation">The folder of the solution file, or null for the folder of the current one.</param>
        /// <param name="lpszName">The solution name. Without an extension, .sln is used; give .slnx for the XML format.</param>
        /// <param name="grfCreateFlags">
        /// __VSCREATESOLUTIONFLAGS: CSF_OVERWRITE replaces an existing file, CSF_TEMPORARY delays writing the file
        /// until the solution is saved, CSF_DELAYNOTIFY skips the open notifications.
        /// </param>
        /// <returns>S_OK, E_INVALIDARG, a file-exists HRESULT, or E_FAIL if the open solution has unsaved changes.</returns>
        public int CreateSolution(string lpszLocation, string lpszName, uint grfCreateFlags) {
            if (string.IsNullOrWhiteSpace(lpszName)) {
                return HResult.E_INVALIDARG;
            }

            UPath directory = string.IsNullOrEmpty(lpszLocation) ? SolutionDirectoryPath : SolutionPaths.ToUPath(lpszLocation);
            string fileName = IsSolutionFile(new UPath(lpszName)) ? lpszName : lpszName + ".sln";
            UPath path = UPath.Combine(directory, fileName);

            bool overwrite = (grfCreateFlags & (uint)__VSCREATESOLUTIONFLAGS.CSF_OVERWRITE) != 0;
            bool temporary = (grfCreateFlags & (uint)__VSCREATESOLUTIONFLAGS.CSF_TEMPORARY) != 0;
            bool delayNotify = (grfCreateFlags & (uint)__VSCREATESOLUTIONFLAGS.CSF_DELAYNOTIFY) != 0;

            if (!temporary && !overwrite && FileSystem.FileExists(path)) {
                return HResult.HRESULT_FILE_EXISTS;
            }
            try {
                CloseBeforeReplacing();
            } catch (InvalidOperationException) {
                return HResult.E_FAIL;
            }

            slnFile = new FileEntry(FileSystem, path);
            vsHierarchy.Root.Name = slnFile.NameWithoutExtension;
            model = new SolutionModel();
            SolutionBuildManager?.LoadConfigurations(model);
            isTemporary = temporary;
            if (temporary) {
                IsDirty = true;
            } else {
                SaveSolutionFile();
            }

            if (!delayNotify) {
                dte2.NotifySolutionOpen();
                RaiseAfterOpenSolution(newSolution: true);
            }
            return HResult.S_OK;
        }

        /// <summary>
        /// Creates an empty solution and opens it.
        /// </summary>
        /// <param name="Destination">The folder of the solution file.</param>
        /// <param name="Name">The solution name.</param>
        public void Create(string Destination, string Name) => Marshal.ThrowExceptionForHR(CreateSolution(Destination, Name, 0));

        /// <summary>
        /// Closes the open solution, if any, so another one can take its place.
        /// </summary>
        /// <exception cref="InvalidOperationException">The open solution has unsaved changes.</exception>
        void CloseBeforeReplacing() {
            if (!IsOpen) {
                return;
            }
            if (IsDirty && !isTemporary) {
                throw new InvalidOperationException("The open solution has unsaved changes; save or close it first");
            }
            Marshal.ThrowExceptionForHR(CloseNoSave());
        }

        #endregion

        #region Save

        /// <summary>
        /// <para>
        ///   Writes the solution file.
        /// </para>
        /// <para>
        ///   The .slnx format does not store project IDs: every project gets an ID derived from its path. When
        ///   a solution is written as .slnx, projects and folders therefore take those IDs, here and in their
        ///   hierarchies, so they match what the file gives when it is opened again.
        /// </para>
        /// </summary>
        /// <param name="cancellationToken">Cancels writing.</param>
        /// <returns>A task that completes when the file is written.</returns>
        /// <exception cref="InvalidOperationException">No solution is open.</exception>
        public async Task SaveAsync(CancellationToken cancellationToken = default) {
            SolutionModel solutionModel = EnsureModel();
            byte[] contents;
            using (MemoryStream stream = new()) {
                await WriteModelAsync(slnFile.Path, stream, solutionModel, cancellationToken).ConfigureAwait(false);
                contents = stream.ToArray();
            }
            FileSystem.CreateDirectory(SolutionDirectoryPath);
            FileSystem.WriteAllBytes(slnFile.Path, contents);
            SyncProjectIDsFromModel();
            isTemporary = false;
            IsDirty = false;
        }

        /// <summary>
        /// Writes the solution file and waits for it.
        /// </summary>
#pragma warning disable VSTHRD002 // EnvDTE and IVsSolution are synchronous; the file is read into memory first, so the serializer does not yield.
        public void SaveSolutionFile() => SaveAsync().GetAwaiter().GetResult();
#pragma warning restore VSTHRD002

        /// <summary>
        /// <para>
        ///   Saves the solution under another name. Paths stored in the solution are rewritten if the
        ///   folder changes. The extension decides the format, so saving a .sln as .slnx converts it.
        /// </para>
        /// </summary>
        /// <param name="FileName">The new solution file.</param>
        public void SaveAs(string FileName) {
            EnsureModel();
            UPath path = SolutionPaths.ToUPath(FileName);
            if (!IsSolutionFile(path)) {
                path = new UPath(path.ToString() + ".sln");
            }

            UPath newDirectory = path.GetDirectory();
            if (newDirectory != SolutionDirectoryPath) {
                RebaseStoredPaths(newDirectory);
            }
            slnFile = new FileEntry(FileSystem, path);
            vsHierarchy.Root.Name = slnFile.NameWithoutExtension;
            SaveSolutionFile();
        }

        /// <summary>
        /// Gives projects and folders the IDs the model has, which change when the serializer replaces
        /// explicit IDs by path-derived ones (as the .slnx writer does).
        /// </summary>
        void SyncProjectIDsFromModel() {
            foreach (SolutionItemNode node in vsHierarchy.Items.OfType<SolutionItemNode>()) {
                if (node.Model is not { } item || node.ProjectID == item.Id) {
                    continue;
                }
                Guid projectID = item.Id;
                node.ProjectID = projectID;
                node.NestedHierarchy?.SetGuidProperty(VSItemID.Root, (int)__VSHPROPID.VSHPROPID_ProjectIDGuid, ref projectID);
            }
        }

        void RebaseStoredPaths(UPath newDirectory) {
            foreach (SolutionItemNode node in vsHierarchy.Items.OfType<SolutionItemNode>()) {
                if (node.FilePath is null) {
                    continue;
                }
                string relative = SolutionPaths.MakeRelative(newDirectory, SolutionPaths.ToUPath(node.FilePath));
                if (node.Model is SolutionProjectModel project) {
                    project.FilePath = relative;
                } else if (node.IsFile && node.Parent is SolutionItemNode { Model: SolutionFolderModel folder } && node.ModelFilePath is not null) {
                    folder.RemoveFile(node.ModelFilePath);
                    folder.AddFile(relative);
                    node.ModelFilePath = relative;
                }
            }
        }

        /// <summary>
        /// Saves the whole solution or one project.
        /// </summary>
        /// <param name="grfSaveOpts">__VSSLNSAVEOPTIONS. SLNSAVEOPT_PromptSave is treated as SLNSAVEOPT_SaveIfDirty: there are no modal prompts.</param>
        /// <param name="pHier">A project, or null (or the solution hierarchy) for the whole solution.</param>
        /// <param name="docCookie">Must be 0: documents are saved by the editor, not through the solution.</param>
        /// <returns>S_OK, E_NOTIMPL for a document cookie, E_INVALIDARG for an unknown hierarchy, or the HRESULT of a failure.</returns>
        public int SaveSolutionElement(uint grfSaveOpts, IVsHierarchy pHier, uint docCookie) {
            if (docCookie != 0) {
                return HResult.E_NOTIMPL;
            }
            bool force = (grfSaveOpts & (uint)__VSSLNSAVEOPTIONS.SLNSAVEOPT_ForceSave) != 0;
            bool skipProjects = (grfSaveOpts & (uint)__VSSLNSAVEOPTIONS.SLNSAVEOPT_SkipProj) != 0;
            bool skipSolution = (grfSaveOpts & (uint)__VSSLNSAVEOPTIONS.SLNSAVEOPT_SkipSolution) != 0;
            bool skipUserOptions = (grfSaveOpts & (uint)__VSSLNSAVEOPTIONS.SLNSAVEOPT_SkipUserOptFile) != 0;

            try {
                if (pHier is not null && pHier != (IVsHierarchy)vsHierarchy) {
                    SolutionItemNode? node = FindProjectNode(pHier);
                    if (node is null) {
                        return HResult.E_INVALIDARG;
                    }
                    if (!skipProjects && node.ExternalObject is EnvDTE.Project project && (force || project.IsDirty)) {
                        project.Save();
                    }
                    return HResult.S_OK;
                }

                if (!IsOpen) {
                    return HResult.E_FAIL;
                }
                if (!skipProjects) {
                    foreach (SolutionItemNode node in ProjectNodes) {
                        if (node.ExternalObject is EnvDTE.Project project && !node.IsVirtualProject && (force || project.IsDirty)) {
                            project.Save();
                        }
                    }
                }
                if (!skipSolution && (force || IsDirty)) {
                    SaveSolutionFile();
                }
                if (!skipUserOptions) {
                    return WriteUserOptsFile();
                }
                return HResult.S_OK;
            } catch (Exception ex) {
                return ex.HResult < 0 ? ex.HResult : HResult.E_FAIL;
            }
        }

        /// <summary>
        /// <para>
        ///   For a solution created with CSF_TEMPORARY, asks the user whether to save it. The prompt is not
        ///   modal: this returns straight away, and the solution is saved (and closed, if
        ///   <paramref name="fCloseSolution"/> is non-zero) when the user answers.
        /// </para>
        /// </summary>
        /// <param name="fCloseSolution">Non-zero to close the solution after the prompt.</param>
        /// <param name="pszMessage">Not used; the host shows its own Save Changes window.</param>
        /// <param name="pszTitle">Not used.</param>
        /// <param name="grfFlags">Not used.</param>
        /// <returns>S_OK</returns>
        public int CheckForAndSaveDeferredSaveSolution(int fCloseSolution, string pszMessage, string pszTitle, uint grfFlags) {
            if (!IsOpen || !isTemporary) {
                return HResult.S_OK;
            }
            utilityService.ShowSaveAllChanges(
                new[] { vsHierarchy.Root },
                onSave: () => {
                    SaveSolutionFile();
                    if (fCloseSolution != 0) {
                        Marshal.ThrowExceptionForHR(CloseInternal());
                    }
                },
                onDontSave: () => {
                    if (fCloseSolution != 0) {
                        Marshal.ThrowExceptionForHR(CloseNoSave());
                    }
                },
                onCancel: () => { });
            return HResult.S_OK;
        }

        #endregion

        #region Close

        /// <summary>
        /// Closes the whole solution, or unloads or removes one project.
        /// </summary>
        /// <param name="grfCloseOpts">
        /// __VSSLNCLOSEOPTIONS: the low word holds __VSSLNSAVEOPTIONS for saving first; SLNCLOSEOPT_UnloadProject
        /// unloads the project, SLNCLOSEOPT_DeleteProject removes it from the solution.
        /// </param>
        /// <param name="pHier">A project, or null (or the solution hierarchy) for the whole solution.</param>
        /// <param name="docCookie">Must be 0.</param>
        /// <returns>S_OK, E_NOTIMPL for a document cookie, E_INVALIDARG for an unknown hierarchy, or the HRESULT of a failure.</returns>
        public int CloseSolutionElement(uint grfCloseOpts, IVsHierarchy pHier, uint docCookie) {
            if (docCookie != 0) {
                return HResult.E_NOTIMPL;
            }
            uint saveOptions = grfCloseOpts & (uint)__VSSLNCLOSEOPTIONS.SLNCLOSEOPT_SLNSAVEOPT_MASK;
            bool noSave = (saveOptions & (uint)__VSSLNSAVEOPTIONS.SLNSAVEOPT_NoSave) == (uint)__VSSLNSAVEOPTIONS.SLNSAVEOPT_NoSave;

            if (pHier is null || pHier == (IVsHierarchy)vsHierarchy) {
                if (!noSave) {
                    int hrSave = SaveSolutionElement(saveOptions, null!, 0);
                    if (hrSave < 0) {
                        return hrSave;
                    }
                }
                return CloseNoSave();
            }

            SolutionItemNode? node = FindProjectNode(pHier);
            if (node is null) {
                return HResult.E_INVALIDARG;
            }
            if (!noSave) {
                int hrSave = SaveSolutionElement(saveOptions, pHier, 0);
                if (hrSave < 0) {
                    return hrSave;
                }
            }
            try {
                if ((grfCloseOpts & (uint)__VSSLNCLOSEOPTIONS.SLNCLOSEOPT_DeleteProject) != 0) {
                    RemoveNode(node);
                    return HResult.S_OK;
                }
                return UnloadProjectNode(node, _VSProjectUnloadStatus.UNLOADSTATUS_UnloadedByUser);
            } catch (Exception ex) {
                return ex.HResult < 0 ? ex.HResult : HResult.E_FAIL;
            }
        }

        /// <summary>
        /// Tells every project it is closing, closes the project hierarchies and empties the solution.
        /// </summary>
        void CloseCore() {
            RaiseBeforeCloseSolution();
            foreach (SolutionItemNode node in ProjectNodes.ToArray()) {
                if (node.NestedHierarchy is { } hierarchy) {
                    RaiseBeforeCloseProject(hierarchy, removed: false);
                    hierarchy.Close();
                }
            }
            vsHierarchy.RemoveChildren(vsHierarchy.Root);
            model = null;
            SolutionBuildManager?.LoadConfigurations(null);
            isTemporary = false;
            globals.ClearTransient();
            IsDirty = false;
            dte2.CloseSolution();
            RaiseAfterCloseSolution();
        }

        #endregion
    }
}
