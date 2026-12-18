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
using EnvDTE100;
using EnvDTE80;
using EnvDTE90;
using Microsoft.VisualStudio.Shell.Interop;
using RSLicenseUI;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    public readonly struct EnvDTEProjectWithNode {
        public EnvDTEProjectWithNode(EnvDTE.Project project, VSHierarchyNode node) {
            Project = project;
            Node = node;
        }

        public EnvDTE.Project Project { get; }
        public VSHierarchyNode Node { get; }
    }

    public readonly struct ConcreteProjectWithNode {
        public ConcreteProjectWithNode(Project project, VSHierarchyNode node) {
            Project = project;
            Node = node;
        }

        public Project Project { get; }
        public VSHierarchyNode Node { get; }
    }

    [Serializable]
    public abstract class Solution : NotifyPropertyChanges,
                                     IVsSolution,
                                     IVsSolution2,
                                     IVsSolution3,
                                     IVsSolution4,
                                     IVsSolution5,
                                     IVsSolution6,
                                     IVsSolution7,
                                     IVsSolution8,
                                     EnvDTE.Solution,
                                     Solution2,  // Visual Studio 2005
                                     Solution3,  // Visual Studio 2008
                                     Solution4   /* Visual Studio 2010 */ {
        static readonly Guid GUID_SLN_FOLDER = new(ProjectGuids.SolutionFolder);
        static readonly object SYNC_ROOT = new();
        const StringComparison PROJECT_STRING_COMPARISON = StringComparison.OrdinalIgnoreCase;

        readonly List<IVsSolutionEvents?> solutionEvents = new();
        readonly FileEntry slnFile;
        readonly string solutionName;
        readonly VSHierarchy vsHierarchy;
        readonly IPsDTE dte2;
        bool dirty;
        readonly IProjectSystemUtilityService utilityService;

        protected Solution(FileEntry fileEntry, IPsDTE dte2, IProjectSystemUtilityService utilityService) {
            slnFile = fileEntry;
            solutionName = slnFile.NameWithoutExtension;
            vsHierarchy = new(solutionName);
            this.dte2 = dte2;
            this.utilityService = utilityService;

            SolutionBuild = new SolutionBuild(this);
        }

        // invoked after confirming the "save all changes" dialog, if any
        int CloseInternal() {
            if (!IsOpen) {
                return HResult.E_FAIL;
            }
            SaveEverything();
            int hrUserOpts = WriteUserOptsFile();
            if (hrUserOpts < 0) {
                return hrUserOpts;      // Failed
            }
            vsHierarchy.RemoveChildren(vsHierarchy.Root);
            dte2.CloseSolution();
            return HResult.S_OK;
        }

        int CloseNoSave() {
            vsHierarchy.RemoveChildren(vsHierarchy.Root);
            dte2.CloseSolution();
            return HResult.S_OK;
        }

        public void Close(bool SaveFirst = false) {
            if (SaveFirst) {
                IEnumerable<VSHierarchyNode> nodes = vsHierarchy.Root.Children;
                IEnumerable<VSHierarchyNode> thoseNodesWeWant = nodes
                    .Where(x =>
                        (x.ExternalObject is EnvDTE.Project prj && prj.IsDirty) ||
                        (x.ExternalObject is EnvDTE.ProjectItem item && item.IsDirty) ||
                        (x.ExternalObject is EnvDTE.Solution sln && sln.IsDirty));
                if (thoseNodesWeWant.Any()) {
                    utilityService.ShowSaveAllChanges(
                        thoseNodesWeWant,
                        onSave: () => Marshal.ThrowExceptionForHR(CloseInternal()),
                        onDontSave: () => Marshal.ThrowExceptionForHR(CloseNoSave()),
                        onCancel: () => { });
                }
            } else {
                Marshal.ThrowExceptionForHR(CloseNoSave());
            }
        }

        void SaveEverything() {
            Save(vsHierarchy.Root);

            static void Save(VSHierarchyNode hierarchyNode) {
                foreach (VSHierarchyNode child in hierarchyNode.Children) {
                    if (child.ExternalObject is EnvDTE.ProjectItem item) {
                        item.Save();
                    } else if (child.ExternalObject is EnvDTE.Project prj) {
                        prj.Save();
                    }
                    Save(child);
                }
            }
        }

        public virtual string GetSuoFilePath() {
            // {root}\.vs\{slnName}\v{version}\.suo
            return Path.Combine(SolutionRootDirectory, ".vs", SolutionName, "v" + RSVersion.Current.ToString(), ".suo");
        }

        public FileEntry SolutionFile => slnFile;
        public string SolutionFileName => slnFile.Name;
        public string SolutionName => slnFile.NameWithoutExtension;
        public string SolutionRootDirectory => slnFile.Directory.Path.ToAbsolute().ToString();
        
        /// <summary>
        /// Gets the <see cref="EnvDTE.SolutionBuild"/> instance associated with this solution.
        /// You can use it to build, rebuild, clean, start, and manage this solution.
        /// </summary>
        public virtual EnvDTE.SolutionBuild SolutionBuild { get; }

        /// <summary>
        /// Whether the solution has unsaved changes.
        /// </summary>
        /// <remarks>
        /// This is technically the opposite of <see cref="Saved"/>, but Microsoft documents this
        /// as "Microsoft Internal Use only". It is therefore recommended to always use <see cref="Saved"/>.
        /// </remarks>
        [Bindable(true)]
        public bool IsDirty {
            get => dirty;
            set {
                if (value != dirty) {
                    RaisePropertyChanging(nameof(IsDirty));
                    RaisePropertyChanging(nameof(Saved));
                    dirty = value;
                    RaisePropertyChanged(nameof(IsDirty));
                    RaisePropertyChanged(nameof(Saved));
                }
            }
        }

        /// <summary>
        /// Whether the solution has no unsaved changes, and it's safe to close it.
        /// </summary>
        [Bindable(true)]
        public bool Saved {
            get => !dirty;
            set {
                if (value != !dirty) {
                    RaisePropertyChanging(nameof(Saved));
                    RaisePropertyChanging(nameof(IsDirty));
                    dirty = !value;
                    RaisePropertyChanged(nameof(Saved));
                    RaisePropertyChanged(nameof(IsDirty));
                }
            }
        }

        /// <summary>
        /// The implementation of <see cref="IVsHierarchy"/> associated with this solution.
        /// </summary>
        public VSHierarchy VSHierarchy => vsHierarchy;

        /// <summary>
        /// Counts the number of projects.
        /// </summary>
        public int Count {
            get {
                lock (SYNC_ROOT) {
                    int numProjs = 0;
                    EnumNode(vsHierarchy.Root);
                    return numProjs;

                    void EnumNode(VSHierarchyNode node) {
                        if (node.ExternalObject is EnvDTE.Project) {
                            numProjs++;
                        }

                        foreach (VSHierarchyNode child in node.Children) {
                            EnumNode(child);
                        }
                    }
                }
            }
        }

        protected virtual void OnSolutionEventsAdded(IVsSolutionEvents newSolutionEvents) {
        }

        public bool TryGetProjectWithUniqueName(string uniqueName, [NotNullWhen(true)] out EnvDTE.Project? proj) {
            proj = EnumerateAllProjects().FirstOrDefault(x => x.UniqueName == uniqueName);
            return proj is not null;
        }

        public bool TryGetChildFolderNode(string relativeFolderPath, [NotNullWhen(true)] out VSHierarchyNode? node) {
            node = null;

            string rootFolderPath = this.slnFile.Directory.Path.ToString();
            string targetFolderPath = Path.GetFullPath(Path.Combine(rootFolderPath, relativeFolderPath));

            VSHierarchyNode? foundNode = TryFindOne(vsHierarchy.Root);
            node = foundNode;
            return node is not null;

            VSHierarchyNode? TryFindOne(VSHierarchyNode baseNode) {
                if (baseNode.TypeGuid == GUID_SLN_FOLDER && baseNode.ExternalObject is EnvDTE.ProjectItem prjItem && prjItem.FileCount > 0) {
                    string folderPath = Path.GetFullPath(prjItem.FileNames[1]);

                    if (string.Equals(folderPath, targetFolderPath, StringComparison.OrdinalIgnoreCase))
                        return baseNode;
                }

                foreach (VSHierarchyNode child in baseNode.Children) {
                    VSHierarchyNode? search = TryFindOne(child);
                    if (search is not null)
                        return search;
                }

                return null;
            }
        }

        public int CreateProject(ref Guid rguidProjectType, string lpszMoniker, string lpszLocation, string lpszName, uint grfCreateFlags, ref Guid iidProject, out nint ppProject) => throw new NotImplementedException();
        public int SaveSolutionElement(uint grfSaveOpts, IVsHierarchy pHier, uint docCookie) => throw new NotImplementedException();
        public int CloseSolutionElement(uint grfCloseOpts, IVsHierarchy pHier, uint docCookie) => throw new NotImplementedException();
        public int OpenSolutionFile(uint grfOpenOpts, string pszFilename) => throw new NotImplementedException();
        public int CreateSolution(string lpszLocation, string lpszName, uint grfCreateFlags) => throw new NotImplementedException();
        public int GetProjectFactory(uint dwReserved, Guid[] pguidProjectType, string pszMkProject, out IVsProjectFactory ppProjectFactory) => throw new NotImplementedException();
        public int QueryRenameProject(IVsProject pProject, string pszMkOldName, string pszMkNewName, uint dwReserved, out int pfRenameCanContinue) => throw new NotImplementedException();
        public int CreateNewProjectViaDlg(string pszExpand, string pszSelect, uint dwReserved) => throw new NotImplementedException();
        public int GetProjectFilesInSolution(uint grfGetOpts, uint cProjects, string[] rgbstrProjectNames, out uint pcProjectsFetched) => throw new NotImplementedException();
        public int CanCreateNewProjectAtLocation(int fCreateNewSolution, string pszFullProjectFilePath, out int pfCanCreate) => throw new NotImplementedException();
        public int GetProjectFactory(uint dwReserved, ref Guid pguidProjectType, string pszMkProject, out IVsProjectFactory ppProjectFactory) => throw new NotImplementedException();
        public int CreateNewProjectViaDlgEx(string pszDlgTitle, string pszTemplateDir, string pszExpand, string pszSelect, string pszHelpTopic, uint cnpvdeFlags, IVsBrowseProjectLocation pBrowse) => throw new NotImplementedException();
        public int GetUniqueUINameOfProject(IVsHierarchy pHierarchy, out string pbstrUniqueName) => throw new NotImplementedException();
        public int UpdateProjectFileLocationForUpgrade(string pszCurrentLocation, string pszUpgradedLocation) => throw new NotImplementedException();
        public Guid GetGuidOfProjectFile(string pszProjectFile) => throw new NotImplementedException();
        public int AddNewProjectFromTemplate(string szTemplatePath, Array rgCustomParams, string szTargetFramework, string szDestinationFolder, string szProjectName, IVsHierarchy pParent, out IVsHierarchy ppNewProj) => throw new NotImplementedException();
        public int AddExistingProject(string szFullPath, IVsHierarchy pParent, out IVsHierarchy ppNewProj) => throw new NotImplementedException();
        public int BrowseForExistingProject(string szDialogTitle, string szStartupLocation, Guid preferedProjectType, out string pbstrSelected) => throw new NotImplementedException();
        public EnvDTE.Project Item(object index) => throw new NotImplementedException();
        public IEnumerator GetEnumerator() => throw new NotImplementedException();
        public void SaveAs(string FileName) => throw new NotImplementedException();
        public EnvDTE.Project AddFromTemplate(string FileName, string Destination, string ProjectName, bool Exclusive = false) => throw new NotImplementedException();
        public EnvDTE.Project AddFromFile(string FileName, bool Exclusive = false) => throw new NotImplementedException();
        public void Open(string FileName) => throw new NotImplementedException();
        public void Remove(EnvDTE.Project proj) => throw new NotImplementedException();
        public void Create(string Destination, string Name) => throw new NotImplementedException();
        public string ProjectItemsTemplatePath(string ProjectKind) => throw new NotImplementedException();
        public string get_TemplatePath(string ProjectType) => throw new NotImplementedException();

        public EnvDTE.Properties Properties => throw new NotImplementedException();

        public Globals Globals => throw new NotImplementedException();

        public Projects Projects => throw new NotImplementedException();

        public EnvDTE.Project AddSolutionFolder(string Name) => throw new NotImplementedException();
        public string GetProjectTemplate(string TemplateName, string Language) => throw new NotImplementedException();
        public string GetProjectItemTemplate(string TemplateName, string Language) => throw new NotImplementedException();
        public Templates GetProjectItemTemplates(string Language, string CustomDataSignature) => throw new NotImplementedException();
        public EnvDTE.Project AddFromTemplateEx(string FileName, string Destination, string ProjectName, string SolutionName, bool Exclusive = true, uint Options = 0) => throw new NotImplementedException();

        #region Unique Names

        public int GetProjectOfUniqueName(string pszUniqueName, [MaybeNull] out IVsHierarchy ppHierarchy) {
            IEnumerable<ConcreteProjectWithNode> nodes = EnumerateAllConcreteProjectsWithNodes();
            ConcreteProjectWithNode found = nodes.FirstOrDefault(x => x.Project.UniqueName.Equals(pszUniqueName, StringComparison.OrdinalIgnoreCase));
            if (found.Project is not null && found.Node is not null) {
                ppHierarchy = found.Node.NestedHierarchy!;
                return HResult.S_OK;
            }
            ppHierarchy = null!;
            return HResult.DISP_E_MEMBERNOTFOUND;
        }

        public int GetUniqueNameOfProject(IVsHierarchy pHierarchy, out string pbstrUniqueName) {
            if (pHierarchy is VSHierarchyNode n && n.ExternalObject is EnvDTE.Project prj) {
                pbstrUniqueName = prj.UniqueName;
                return HResult.S_OK;
            }

            pbstrUniqueName = string.Empty;
            return HResult.E_INVALIDARG;
        }

        public int GenerateUniqueProjectName(string lpszRoot, out string pbstrProjectName) {
            if (!ContainsProjectWithName(lpszRoot, PROJECT_STRING_COMPARISON)) {
                // There's already no project with this name, so we don't need the numeric suffix loop.
                pbstrProjectName = lpszRoot;
                return HResult.S_OK;
            }

            string s = NameUtils.GenerateUniqueName(lpszRoot);
            while (ContainsProjectWithName(s, PROJECT_STRING_COMPARISON))
                s = NameUtils.GenerateUniqueName(lpszRoot);

            pbstrProjectName = s;
            return HResult.S_OK;
        }

        #endregion

        #region Virtual Projects

        public int AddVirtualProjectEx(IVsHierarchy pHierarchy, uint grfAddVPFlags, ref Guid rguidProjectID) => throw new NotImplementedException();
        public int RemoveVirtualProject(IVsHierarchy pHierarchy, uint grfRemoveVPFlags) => throw new NotImplementedException();
        public int GetVirtualProjectFlags(IVsHierarchy pHierarchy, out uint pgrfAddVPFlags) => throw new NotImplementedException();
        public int AddVirtualProject(IVsHierarchy pHierarchy, uint grfAddVPFlags) => throw new NotImplementedException();

        #endregion

        #region GUIDs

        public int GetProjectOfGuid(ref Guid rguidProjectID, [MaybeNull] out IVsHierarchy ppHierarchy) {
            Guid guidProjectID = rguidProjectID;
            EnvDTEProjectWithNode node = EnumerateAllProjectsWithNodes().FirstOrDefault(x => x.Node.TypeGuid == guidProjectID);

            if (node.Project is null || node.Node is null) {
                // We got default(EnvDTEProjectWithNode)
                ppHierarchy = null;
                return HResult.E_FAIL;
            }

            // Else, we found it.
            ppHierarchy = node.Node.NestedHierarchy;
            return HResult.S_OK;
        }

        public int GetGuidOfProject(IVsHierarchy pHierarchy, out Guid pguidProjectID) {
            if (pHierarchy is not VSHierarchy vsh) {
                pguidProjectID = Guid.Empty;
                return HResult.E_POINTER;
            }

            pguidProjectID = vsh.Root.TypeGuid;
            return HResult.S_OK;
        }

        #endregion

        #region Project Loads

        public int ReloadProject(ref Guid guidProjectID) {
            Marshal.ThrowExceptionForHR(GetProjectOfGuid(ref guidProjectID, out IVsHierarchy? ppHierarchy));
            VSHierarchyNode hierarchyNode = (VSHierarchyNode)ppHierarchy!;
            hierarchyNode.ProjectUnloadStatus = _VSProjectUnloadStatus.UNLOADSTATUS_UnloadedByUser;
            hierarchyNode.ProjectUnloadStatus = null;
            return HResult.S_OK;
        }

        public int UnloadProject(ref Guid guidProjectID, uint dwUnloadStatus) {
            Marshal.ThrowExceptionForHR(GetProjectOfGuid(ref guidProjectID, out IVsHierarchy? ppHierarchy));
            VSHierarchyNode hierarchyNode = (VSHierarchyNode)ppHierarchy!;
            hierarchyNode.ProjectUnloadStatus = (_VSProjectUnloadStatus)dwUnloadStatus;
            return HResult.S_OK;
        }

        #endregion

        #region Enumeration

        /// <summary>
        /// Enumerates projects that meet the specified criteria.
        /// </summary>
        /// <param name="grfEnumFlags">
        /// A filter for projects.  See <see cref="__VSENUMPROJFLAGS"/> and <see cref="__VSENUMPROJFLAGS2"/>.
        /// </param>
        /// <param name="rguidEnumOnlyThisType">
        /// When <paramref name="grfEnumFlags"/> contains the <see cref="__VSENUMPROJFLAGS.EPF_MATCHTYPE"/> flag,
        /// this contains the GUID whose <see cref="__VSHPROPID.VSHPROPID_TypeGuid"/> property has to be
        /// equal to this GUID.
        /// </param>
        /// <param name="ppenum">
        /// Enumerator containing hierarchies which ONLY meet the specified criteria, given the flags
        /// and (possibly, if the according flag is present), matching type GUID.
        /// </param>
        /// <returns>
        /// S_OK
        /// </returns>
        public int GetProjectEnum(uint grfEnumFlags, ref Guid rguidEnumOnlyThisType, out IEnumHierarchies ppenum) {
            __VSENUMPROJFLAGS enumProjFlags = (__VSENUMPROJFLAGS)grfEnumFlags;
            __VSENUMPROJFLAGS2 enumProjFlags2 = (__VSENUMPROJFLAGS2)grfEnumFlags;

            bool thoseLoadedInSolution = enumProjFlags.HasFlag(__VSENUMPROJFLAGS.EPF_LOADEDINSOLUTION);
            bool thoseUnloadedInSolution = enumProjFlags.HasFlag(__VSENUMPROJFLAGS.EPF_UNLOADEDINSOLUTION);
            bool matchTypes = enumProjFlags.HasFlag(__VSENUMPROJFLAGS.EPF_MATCHTYPE);

            bool faulted = enumProjFlags2.HasFlag(__VSENUMPROJFLAGS2.EPF_FAULTED);
            bool nonFaulted = enumProjFlags2.HasFlag(__VSENUMPROJFLAGS2.EPF_NOTFAULTED);

            bool typeExists = !Unsafe.IsNullRef(ref rguidEnumOnlyThisType);
            Guid guidEnumOnlyThisType = typeExists ? rguidEnumOnlyThisType : Guid.Empty;

            IEnumerable<ConcreteProjectWithNode> projects = EnumerateAllConcreteProjectsWithNodes()
                .Where(x => {
                    if (thoseLoadedInSolution) {
                        if (x.Node.ProjectUnloadStatus is null) {
                            return true;
                        }
                    }

                    if (thoseUnloadedInSolution) {
                        if (x.Node.ProjectUnloadStatus is not null) {
                            return true;
                        }
                    }

                    if (matchTypes && typeExists) {
                        if (x.Node.TypeGuid == guidEnumOnlyThisType) {
                            return true;
                        }
                    }

                    if (faulted) {
                        if (x.Node.IsFaulted) {
                            return true;
                        }
                    }

                    if (nonFaulted) {
                        if (!x.Node.IsFaulted) {
                            return true;
                        }
                    }

                    return false;
                });

            IEnumerable<IVsHierarchy> filter = projects.Select(x => x.Node.NestedHierarchy!);
            ppenum = new EnumHierarchies(filter.ToArray());
            return HResult.S_OK;
        }

        /// <summary>
        /// Enums all projects through the hierarchy.
        /// </summary>
        /// <returns>The projects.</returns>
        public IEnumerable<EnvDTE.Project> EnumerateAllProjects() {
            return Traverse(vsHierarchy.Items);

            static IEnumerable<EnvDTE.Project> Traverse(IEnumerable<VSHierarchyNode> vsNodes) {
                foreach (VSHierarchyNode vsNode in vsNodes) {
                    if (vsNode.ExternalObject is EnvDTE.Project prj)
                        yield return prj;

                    foreach (EnvDTE.Project childProject in Traverse(vsNode.Children))
                        yield return childProject;
                }
            }
        }

        public IEnumerable<EnvDTEProjectWithNode> EnumerateAllProjectsWithNodes() {
            return Traverse(vsHierarchy.Items);

            static IEnumerable<EnvDTEProjectWithNode> Traverse(IEnumerable<VSHierarchyNode> vsNodes) {
                foreach (VSHierarchyNode vsNode in vsNodes) {
                    if (vsNode.ExternalObject is EnvDTE.Project prj)
                        yield return new(prj, vsNode);

                    foreach (EnvDTEProjectWithNode childProject in Traverse(vsNode.Children))
                        yield return childProject;
                }
            }
        }

        /// <summary>
        /// Enums all projects through the hierarchy.
        /// </summary>
        /// <returns>The projects.</returns>
        public IEnumerable<Project> EnumerateAllConcreteProjects() {
            return EnumerateAllProjects().Cast<Project>();
        }

        public IEnumerable<ConcreteProjectWithNode> EnumerateAllConcreteProjectsWithNodes() {
            return Traverse(vsHierarchy.Items);

            static IEnumerable<ConcreteProjectWithNode> Traverse(IEnumerable<VSHierarchyNode> vsNodes) {
                foreach (VSHierarchyNode vsNode in vsNodes) {
                    if (vsNode.ExternalObject is Project prj)
                        yield return new(prj, vsNode);

                    foreach (ConcreteProjectWithNode childProject in Traverse(vsNode.Children))
                        yield return childProject;
                }
            }
        }

        #endregion

        #region Open/close folders

        public void OpenFolder(string folderPath) {
            if (!TryGetChildFolderNode(folderPath, out VSHierarchyNode? node))
                throw new DirectoryNotFoundException(folderPath);
            node.IsExpanded = true;
        }
        public void CloseFolder(string folderPath) {
            if (!TryGetChildFolderNode(folderPath, out VSHierarchyNode? node))
                throw new DirectoryNotFoundException(folderPath);
            node.IsExpanded = false;
        }

        #endregion

        #region Not Supported and Abstract members

        public object get_Extender(string ExtenderName) => throw new NotImplementedException();
        public object ExtenderNames => throw new NotImplementedException();
        public string ExtenderCATID => throw new NotImplementedException();
        public int OpenSolutionViaDlg(string pszStartDirectory, int fDefaultToAllProjectsFilter) => throw new NotImplementedException();

        public int CheckForAndSaveDeferredSaveSolution(int fCloseSolution, string pszMessage, string pszTitle, uint grfFlags) => throw new NotImplementedException();

        //
        // Projref
        //

        public int GetProjectOfProjref(string pszProjref, out IVsHierarchy ppHierarchy, out string pbstrUpdatedProjref, VSUPDATEPROJREFREASON[] puprUpdateReason) => throw new NotImplementedException();
        public int GetProjrefOfProject(IVsHierarchy pHierarchy, out string pbstrProjref) => throw new NotImplementedException();
        public int GetItemOfProjref(string pszProjref, out IVsHierarchy ppHierarchy, out uint pitemid, out string pbstrUpdatedProjref, VSUPDATEPROJREFREASON[] puprUpdateReason) => throw new NotImplementedException();
        public int GetProjrefOfItem(IVsHierarchy pHierarchy, uint itemid, out string pbstrProjref) => throw new NotImplementedException();
        public int GetItemInfoOfProjref(string pszProjref, int propid, out object pvar) => throw new NotImplementedException();
        public int GetProjectInfoOfProjref(string pszProjref, int propid, out object pvar) => throw new NotImplementedException();

        /// <summary>
        /// Writes or updates the solution user options file (*.suo).
        /// </summary>
        /// <returns>The HRESULT.</returns>
        public abstract int WriteUserOptsFile();

        /// <summary>
        /// Checks whether background solution load is enabled.
        /// </summary>
        /// <remarks>
        /// This feature is not implemented.
        /// </remarks>
        /// <param name="pfIsEnabled">Whether it's enabled.</param>
        /// <returns>E_NOTIMPL</returns>
        public virtual int IsBackgroundSolutionLoadEnabled(out bool pfIsEnabled) {
            // TODO: This feature is not supported: Background Solution Load
            pfIsEnabled = false;
            return HResult.E_NOTIMPL;
        }

        /// <summary>
        /// Not implemented.  Deferred solution load is meant to keep most projects unloaded until they're
        /// actually in use.
        /// </summary>
        /// <returns>False</returns>
        public virtual bool IsSolutionLoadDeferred() => false;

        /// <summary>
        /// Not implemented.  Deferred solution load is meant to keep most projects unloaded until they're
        /// actually in use.
        /// </summary>
        /// <returns>False</returns>
        public bool IsDeferredProjectLoadAllowed(string projectFullPath) => false;

        public int QueryEditSolutionFile(out uint pdwEditResult) {
            pdwEditResult = 0;
            return 0;
        }

        public int AdviseSolutionEventsEx(ref Guid guidCallerId, object pSink, out uint pdwCookie) => throw new NotImplementedException();
        public int BatchProjectAction(uint action, uint dwFlags, uint dwNumProjects, Guid[] rgProjects, out IVsBatchProjectActionContext pContext) => throw new NotImplementedException();
        public int IsBatchProjectActionBlocking(uint action, uint dwFlags, uint dwNumProjects, Guid[] rgProjects, out int pfIsBlocking) => throw new NotImplementedException();
        public int GetCurrentBatchProjectAction(out IVsBatchProjectActionContext pContext) => throw new NotImplementedException();
        public void ResolveFaultedProjects(uint cHierarchies, IVsHierarchy[] rgHierarchies, IVsPropertyBag pProjectFaultResolutionContext, out uint pcResolved, out uint pcFailed) => throw new NotImplementedException();

        #endregion

        #region Solution Events

        int IVsSolution2.AdviseSolutionEvents(IVsSolutionEvents pSink, out uint pdwCookie) {
            return ((IVsSolution)this).AdviseSolutionEvents(pSink, out pdwCookie);
        }

        int IVsSolution.AdviseSolutionEvents(IVsSolutionEvents pSink, out uint pdwCookie) {
            uint index = (uint)solutionEvents.Count;
            pdwCookie = index;
            solutionEvents.Add(pSink);
            OnSolutionEventsAdded(pSink);
            return 0;
        }

        int IVsSolution2.UnadviseSolutionEvents(uint dwCookie) => ((IVsSolution)this).UnadviseSolutionEvents(dwCookie);

        int IVsSolution.UnadviseSolutionEvents(uint dwCookie) {
            if (dwCookie < 0 || dwCookie >= solutionEvents.Count)
                return unchecked((int)0x80004005);
            solutionEvents[(int)dwCookie] = null;
            return 0;
        }

        #endregion

        #region Misc

        public bool IsOpen => dte2.IsSolutionOpen;
        public DTE DTE => dte2;
        public DTE Parent => DTE;
        public string FileName => slnFile.Name;
        public string FullName => slnFile.FullName;

        /// <summary>
        /// These are deprecated, so we don't support them.
        /// </summary>
        public EnvDTE.AddIns AddIns => throw new NotImplementedException();

        /// <summary>
        /// Updates parent of an IVsHierarchy representing a project node.
        /// </summary>
        /// <param name="pProject">Project whose parent will be updated.</param>
        /// <param name="pParent">New parent node.</param>
        /// <returns>
        /// E_INVALIDARG if either or both of the parameters aren't <see cref="VSHierarchyNode"/>,
        /// otherwise S_OK.
        /// </returns>
        public int SetProjectParent(IVsHierarchy pProject, IVsHierarchy pParent) {
            if (pProject is not VSHierarchyNode project || pParent is not VSHierarchyNode parent)
                return HResult.E_INVALIDARG;
            project.Parent = parent;
            return HResult.S_OK;
        }

        public int EnsureProjectsAreLoaded(uint cProjects, Guid[] guidProjects, uint grfFlags) {
            Debug.Assert(cProjects == guidProjects.Length);

            // grfFlags is a __VSPROJECTLOADFLAGS, but its values are undocumented. :(

            IEnumerable<ConcreteProjectWithNode> projectsThatWeWant = EnumerateAllConcreteProjectsWithNodes().Where(x => guidProjects.Contains(x.Node.TypeGuid));
            int numActuallyUnLoaded = projectsThatWeWant.Count(x => x.Node.ProjectUnloadStatus is not null);

            if (numActuallyUnLoaded != projectsThatWeWant.Count()) {
                return HResult.S_FALSE;
            }

            return HResult.S_OK;
        }

        public int GetProperty(int propid, out object pvar) {
            return vsHierarchy.GetProperty(VSItemID.Root, propid, out pvar);
        }

        public int SetProperty(int propid, object var) {
            return vsHierarchy.SetProperty(VSItemID.Root, propid, var);
        }

        public bool ContainsProjectWithName(string name, StringComparison stringComparison = StringComparison.OrdinalIgnoreCase) {
            return EnumerateAllProjects().Any(x => x.Name.Equals(name, stringComparison));
        }

        public int OnAfterRenameProject(IVsProject pProject, string pszMkOldName, string pszMkNewName, uint dwReserved) {
            if (pszMkNewName != pszMkOldName) {
                if (pProject is not VSHierarchyNode node)
                    return HResult.E_NOTIMPL;

                VSHierarchyNode hierarchy = node.Parent!;
                hierarchy.Name = pszMkNewName;
            }

            return HResult.S_OK;
        }

        public int EnsureProjectIsLoaded(ref Guid guidProject, uint grfFlags) {
            return EnsureProjectsAreLoaded(0, new[] { guidProject }, grfFlags);
        }
        public int EnsureSolutionIsLoaded(uint grfFlags) {
            return 0;
        }

        public int GenerateNextDefaultProjectName(string pszBaseName, string pszLocation, out string pbstrProjectName) {
            return GenerateUniqueProjectName(pszBaseName, out pbstrProjectName);
        }

        public int GetProjectTypeGuid(uint dwReserved, string pszMkProject, out Guid pguidProjectType) {
            Guid? result = Search(vsHierarchy.Root);
            pguidProjectType = result ?? Guid.Empty;
            return result is not null ? HResult.S_OK : HResult.DISP_E_MEMBERNOTFOUND;

            Guid? Search(VSHierarchyNode node) {
                if (node.ExternalObject is EnvDTE.Project prj && prj.UniqueName.Equals(pszMkProject, StringComparison.OrdinalIgnoreCase))
                    return node.TypeGuid;

                foreach (VSHierarchyNode child in node.Children) {
                    Guid? guid = Search(child);
                    if (guid is not null)
                        return guid;
                }

                return null;
            }
        }

        public int UpdateProjectFileLocation(IVsHierarchy pHierarchy) => 0;

        public int GetSolutionInfo(out string pbstrSolutionDirectory, out string pbstrSolutionFile, out string pbstrUserOptsFile) {
            pbstrSolutionDirectory = SolutionRootDirectory;
            pbstrSolutionFile = SolutionFileName;
            pbstrUserOptsFile = GetSuoFilePath();
            return HResult.S_OK;
        }

        public ProjectItem FindProjectItem(string FileName) {
            return (ProjectItem)vsHierarchy.Root.Children.First(x => x.ExternalObject is ProjectItem item && item.FileNames[1].Equals(FileName, StringComparison.OrdinalIgnoreCase)).ExternalObject!;
        }

        #endregion
    }
}
