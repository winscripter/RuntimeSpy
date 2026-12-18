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
using Microsoft.VisualStudio.SolutionPersistence.Model;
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

    /// <summary>
    /// <para>
    ///   The solution: IVsSolution for packages and EnvDTE.Solution for automation, over one
    ///   <see cref="VSHierarchy"/>. Projects, solution folders and solution items are
    ///   <see cref="SolutionItemNode"/> children of its root; each project nests its own hierarchy.
    /// </para>
    /// <para>
    ///   The class is split over several files: Solution.Persistence.cs (opening, saving, closing),
    ///   Solution.Projects.cs (projects, folders, solution items, virtual projects, projrefs),
    ///   Solution.Factories.cs (factories, templates, the New Project window) and Solution.Events.cs.
    /// </para>
    /// </summary>
    [Serializable]
    public abstract partial class Solution : NotifyPropertyChanges,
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
        FileEntry slnFile;
        readonly VSHierarchy vsHierarchy;
        readonly IPsDTE dte2;
        bool dirty;
        readonly IProjectSystemUtilityService utilityService;
        readonly SolutionProjects projects;
        readonly SolutionGlobals globals;
        DTEPropertyCollection? properties;

        /// <summary>
        /// Creates the solution object. No solution is open yet: call <see cref="Open(string)"/> or
        /// <see cref="CreateSolution(string, string, uint)"/>.
        /// </summary>
        /// <param name="fileEntry">The solution file. It does not have to exist yet.</param>
        /// <param name="dte2">The DTE.</param>
        /// <param name="utilityService">The UI the solution needs from the host.</param>
        /// <param name="projectFactories">The project factories, usually imported through MEF.</param>
        protected Solution(FileEntry fileEntry, IPsDTE dte2, IProjectSystemUtilityService utilityService, ProjectFactoryCatalog projectFactories) {
            slnFile = fileEntry;
            vsHierarchy = new(slnFile.NameWithoutExtension);
            this.dte2 = dte2;
            this.utilityService = utilityService;
            this.projectFactories = projectFactories;
            projects = new SolutionProjects(this);
            globals = new SolutionGlobals(this);

            SolutionBuild = new SolutionBuild(this);
        }

        // invoked after confirming the "save all changes" dialog, if any
        int CloseInternal() {
            if (!IsOpen) {
                return HResult.E_FAIL;
            }
            if (!QueryCloseSolution()) {
                return HResult.E_ABORT;
            }
            SaveEverything();
            if (IsDirty || isTemporary) {
                SaveSolutionFile();
            }
            int hrUserOpts = WriteUserOptsFile();
            if (hrUserOpts < 0) {
                return hrUserOpts;      // Failed
            }
            CloseCore();
            return HResult.S_OK;
        }

        int CloseNoSave() {
            if (!IsOpen) {
                return HResult.S_OK;
            }
            if (!QueryCloseSolution()) {
                return HResult.E_ABORT;
            }
            CloseCore();
            return HResult.S_OK;
        }

        /// <summary>
        /// Closes the solution.
        /// </summary>
        /// <param name="SaveFirst">
        /// True to save first. If anything is unsaved, the Save Changes window is shown and the solution
        /// closes once the user answers; otherwise it closes straight away.
        /// </param>
        public void Close(bool SaveFirst = false) {
            if (SaveFirst) {
                List<VSHierarchyNode> thoseNodesWeWant = vsHierarchy.Root.DescendantsAndSelf
                    .Where(x =>
                        (x.ExternalObject is EnvDTE.Project prj && prj.IsDirty) ||
                        (x.ExternalObject is EnvDTE.ProjectItem item && item.IsDirty))
                    .ToList();
                if (IsDirty) {
                    thoseNodesWeWant.Insert(0, vsHierarchy.Root);
                }
                if (thoseNodesWeWant.Count > 0) {
                    utilityService.ShowSaveAllChanges(
                        thoseNodesWeWant,
                        onSave: () => Marshal.ThrowExceptionForHR(CloseInternal()),
                        onDontSave: () => Marshal.ThrowExceptionForHR(CloseNoSave()),
                        onCancel: () => { });
                } else {
                    Marshal.ThrowExceptionForHR(CloseInternal());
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

        /// <summary>
        /// Finds a solution folder by its path in the solution, such as src/tests (slashes or backslashes,
        /// leading and trailing ones optional, case ignored).
        /// </summary>
        /// <param name="relativeFolderPath">The path of the folder inside the solution.</param>
        /// <param name="node">The folder node, when found.</param>
        /// <returns>True if the folder exists.</returns>
        public bool TryGetChildFolderNode(string relativeFolderPath, [NotNullWhen(true)] out VSHierarchyNode? node) {
            string wanted = "/" + relativeFolderPath.Replace('\\', '/').Trim('/') + "/";
            node = vsHierarchy.Items
                .OfType<SolutionItemNode>()
                .FirstOrDefault(x => x.Model is SolutionFolderModel folder && string.Equals(folder.Path, wanted, StringComparison.OrdinalIgnoreCase));
            return node is not null;
        }

        /// <summary>
        /// Gets a top-level project or solution folder by its 1-based index, unique name or name.
        /// </summary>
        /// <param name="index">An int or a string.</param>
        /// <returns>The project.</returns>
        public EnvDTE.Project Item(object index) => projects.Item(index);

        public IEnumerator GetEnumerator() => projects.GetEnumerator();

        /// <summary>
        /// The properties of the solution: Name, Path and Description.
        /// </summary>
        public EnvDTE.Properties Properties => properties ??= new DTEPropertyCollection(DTE, this)
            .Add("Name", () => SolutionName)
            .Add("Path", () => FullName)
            .Add("Description", () => model?.Description ?? string.Empty, value => {
                EnsureModel().Description = Convert.ToString(value);
                IsDirty = true;
            });

        public Globals Globals => globals;

        /// <summary>
        /// The top-level projects and solution folders.
        /// </summary>
        public Projects Projects => projects;

        #region Unique Names

        /// <summary>
        /// The unique name of a project: the one its automation object gives, or else the path of its
        /// project file relative to the solution folder (which is what Visual Studio uses).
        /// </summary>
        internal string GetUniqueNameOf(SolutionItemNode node) => GetUniqueName(node);

        string GetUniqueName(SolutionItemNode node) {
            if (node.ExternalObject is EnvDTE.Project project && !string.IsNullOrEmpty(project.UniqueName)) {
                return project.UniqueName;
            }
            return node.FilePath is null ? node.Name : GetStoredPath(SolutionPaths.ToUPath(node.FilePath));
        }

        public int GetProjectOfUniqueName(string pszUniqueName, [MaybeNull] out IVsHierarchy ppHierarchy) {
            SolutionItemNode? found = ProjectNodes.FirstOrDefault(x => string.Equals(GetUniqueName(x), pszUniqueName, StringComparison.OrdinalIgnoreCase));
            if (found?.NestedHierarchy is not null) {
                ppHierarchy = found.NestedHierarchy;
                return HResult.S_OK;
            }
            ppHierarchy = null!;
            return HResult.DISP_E_MEMBERNOTFOUND;
        }

        public int GetUniqueNameOfProject(IVsHierarchy pHierarchy, out string pbstrUniqueName) {
            SolutionItemNode? node = FindProjectNode(pHierarchy);
            if (node is not null) {
                pbstrUniqueName = GetUniqueName(node);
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
                s = NameUtils.GenerateUniqueName(s);

            pbstrProjectName = s;
            return HResult.S_OK;
        }

        #endregion

        #region GUIDs

        /// <summary>
        /// Gets the hierarchy of a project from its project ID (VSHPROPID_ProjectIDGuid, not the project type).
        /// For an unloaded project this is its stub hierarchy.
        /// </summary>
        /// <param name="rguidProjectID">The project ID.</param>
        /// <param name="ppHierarchy">The hierarchy.</param>
        /// <returns>S_OK, or E_FAIL if no project has this ID.</returns>
        public int GetProjectOfGuid(ref Guid rguidProjectID, [MaybeNull] out IVsHierarchy ppHierarchy) {
            ppHierarchy = FindProjectNode(rguidProjectID)?.NestedHierarchy;
            return ppHierarchy is null ? HResult.E_FAIL : HResult.S_OK;
        }

        /// <summary>
        /// Gets the project ID of a project.
        /// </summary>
        /// <param name="pHierarchy">The hierarchy of the project.</param>
        /// <param name="pguidProjectID">The project ID.</param>
        /// <returns>S_OK, or E_INVALIDARG for a hierarchy that is not a project of this solution.</returns>
        public int GetGuidOfProject(IVsHierarchy pHierarchy, out Guid pguidProjectID) {
            SolutionItemNode? node = FindProjectNode(pHierarchy);
            pguidProjectID = node?.ProjectID ?? Guid.Empty;
            return node is null ? HResult.E_INVALIDARG : HResult.S_OK;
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
        /// <remarks>
        /// <para>
        ///   Loaded and unloaded flags select ordinary projects; the virtual flags select virtual projects
        ///   (visible ones have ADDVP_AddToProjectWindow). EPF_MATCHTYPE, EPF_FAULTED and EPF_NOTFAULTED then
        ///   narrow that selection down. Solution folders are never included.
        /// </para>
        /// </remarks>
        public int GetProjectEnum(uint grfEnumFlags, ref Guid rguidEnumOnlyThisType, out IEnumHierarchies ppenum) {
            __VSENUMPROJFLAGS enumProjFlags = (__VSENUMPROJFLAGS)grfEnumFlags;
            __VSENUMPROJFLAGS2 enumProjFlags2 = (__VSENUMPROJFLAGS2)grfEnumFlags;

            bool thoseLoadedInSolution = enumProjFlags.HasFlag(__VSENUMPROJFLAGS.EPF_LOADEDINSOLUTION);
            bool thoseUnloadedInSolution = enumProjFlags.HasFlag(__VSENUMPROJFLAGS.EPF_UNLOADEDINSOLUTION);
            bool virtualVisible = enumProjFlags.HasFlag(__VSENUMPROJFLAGS.EPF_VIRTUALVISIBLEPROJECT);
            bool virtualHidden = enumProjFlags.HasFlag(__VSENUMPROJFLAGS.EPF_VIRTUALNONVISIBLEPROJECT);
            bool matchTypes = enumProjFlags.HasFlag(__VSENUMPROJFLAGS.EPF_MATCHTYPE);

            bool faulted = enumProjFlags2.HasFlag(__VSENUMPROJFLAGS2.EPF_FAULTED);
            bool nonFaulted = enumProjFlags2.HasFlag(__VSENUMPROJFLAGS2.EPF_NOTFAULTED);

            bool typeExists = !Unsafe.IsNullRef(ref rguidEnumOnlyThisType);
            Guid guidEnumOnlyThisType = typeExists ? rguidEnumOnlyThisType : Guid.Empty;

            IEnumerable<SolutionItemNode> projects = ProjectNodes
                .Where(x => {
                    bool selected;
                    if (x.IsVirtualProject) {
                        bool visible = (x.VirtualProjectFlags!.Value & (uint)__VSADDVPFLAGS.ADDVP_AddToProjectWindow) != 0;
                        selected = visible ? virtualVisible : virtualHidden;
                    } else {
                        selected = x.ProjectUnloadStatus is null ? thoseLoadedInSolution : thoseUnloadedInSolution;
                    }
                    if (!selected) {
                        return false;
                    }

                    if (matchTypes && typeExists && x.TypeGuid != guidEnumOnlyThisType) {
                        return false;
                    }

                    // Only one of the two narrows the selection; both (or neither) means "either".
                    if (faulted != nonFaulted && x.IsFaulted != faulted) {
                        return false;
                    }

                    return true;
                });

            IEnumerable<IVsHierarchy> filter = projects.Select(x => x.NestedHierarchy!).Where(x => x is not null);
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

        /// <summary>
        /// No extender providers are registered, so there are no extenders.
        /// </summary>
        /// <param name="ExtenderName">The extender name.</param>
        /// <returns>Null.</returns>
        public object get_Extender(string ExtenderName) => null!;

        public object ExtenderNames => Array.Empty<object>();

        public string ExtenderCATID => EnvDTE.Constants.vsCATIDSolutionBrowseObject;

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

        #endregion

        #region Solution Events

        int IVsSolution2.AdviseSolutionEvents(IVsSolutionEvents pSink, out uint pdwCookie) {
            return ((IVsSolution)this).AdviseSolutionEvents(pSink, out pdwCookie);
        }

        // Cookies are the index in solutionEvents plus one: 0 is VSCOOKIE_NIL, which callers treat as "not advised".
        int IVsSolution.AdviseSolutionEvents(IVsSolutionEvents pSink, out uint pdwCookie) {
            if (pSink is null) {
                pdwCookie = 0;
                return HResult.E_INVALIDARG;
            }
            solutionEvents.Add(pSink);
            pdwCookie = (uint)solutionEvents.Count;
            OnSolutionEventsAdded(pSink);
            return HResult.S_OK;
        }

        int IVsSolution2.UnadviseSolutionEvents(uint dwCookie) => ((IVsSolution)this).UnadviseSolutionEvents(dwCookie);

        int IVsSolution.UnadviseSolutionEvents(uint dwCookie) {
            if (dwCookie == 0 || dwCookie > solutionEvents.Count || solutionEvents[(int)dwCookie - 1] is null)
                return HResult.E_INVALIDARG;
            solutionEvents[(int)dwCookie - 1] = null;
            return HResult.S_OK;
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
        /// <summary>
        /// Moves a project into a solution folder, or back to the solution node.
        /// </summary>
        /// <param name="pProject">The hierarchy of the project.</param>
        /// <param name="pParent">The nested hierarchy of a solution folder, or null (or the solution hierarchy) for the solution node.</param>
        /// <returns>
        /// E_INVALIDARG if <paramref name="pProject"/> is not a project of this solution, otherwise S_OK.
        /// </returns>
        public int SetProjectParent(IVsHierarchy pProject, IVsHierarchy pParent) {
            SolutionItemNode? project = FindProjectNode(pProject);
            if (project is null)
                return HResult.E_INVALIDARG;
            VSHierarchyNode parent = ResolveParent(pParent);
            if (project.Parent == parent)
                return HResult.S_OK;

            vsHierarchy.MoveItem(project, parent, parent.LastChild);
            if (project.Model is SolutionItemModel item) {
                item.MoveToFolder((parent as SolutionItemNode)?.Model as SolutionFolderModel);
                IsDirty = true;
            }
            return HResult.S_OK;
        }

        /// <summary>
        /// Gets a solution property (__VSPROPID), or else a property of the solution node.
        /// </summary>
        /// <param name="propid">A __VSPROPID or VSHPROPID value.</param>
        /// <param name="pvar">The value.</param>
        /// <returns>S_OK, or the result of the hierarchy for other properties.</returns>
        public int GetProperty(int propid, out object pvar) {
            switch ((__VSPROPID)propid) {
                case __VSPROPID.VSPROPID_SolutionDirectory:
                    pvar = SolutionRootDirectory.EndsWith("/", StringComparison.Ordinal) ? SolutionRootDirectory : SolutionRootDirectory + "/";
                    return HResult.S_OK;
                case __VSPROPID.VSPROPID_SolutionFileName:
                    pvar = FullName;
                    return HResult.S_OK;
                case __VSPROPID.VSPROPID_SolutionBaseName:
                    pvar = SolutionName;
                    return HResult.S_OK;
                case __VSPROPID.VSPROPID_UserOptionsFileName:
                    pvar = GetSuoFilePath();
                    return HResult.S_OK;
                case __VSPROPID.VSPROPID_IsSolutionOpen:
                    pvar = IsOpen;
                    return HResult.S_OK;
                case __VSPROPID.VSPROPID_IsSolutionDirty:
                    pvar = IsDirty;
                    return HResult.S_OK;
                case __VSPROPID.VSPROPID_ProjectCount:
                    pvar = ProjectNodes.Count();
                    return HResult.S_OK;
                case __VSPROPID.VSPROPID_IsSolutionSaveAsRequired:
                    pvar = isTemporary;
                    return HResult.S_OK;
                case __VSPROPID.VSPROPID_IsSolutionOpening:
                    pvar = false;
                    return HResult.S_OK;
                case __VSPROPID.VSPROPID_CountOfProjectsBeingLoaded:
                    pvar = 0;
                    return HResult.S_OK;
                case __VSPROPID.VSPROPID_SolutionNodeCaption:
                    pvar = vsHierarchy.Root.Caption;
                    return HResult.S_OK;
            }
            return vsHierarchy.GetProperty(VSItemID.Root, propid, out pvar);
        }

        public int SetProperty(int propid, object var) {
            if (propid == (int)__VSPROPID.VSPROPID_SolutionNodeCaption) {
                vsHierarchy.Root.Caption = var as string ?? null!;
                return HResult.S_OK;
            }
            return vsHierarchy.SetProperty(VSItemID.Root, propid, var);
        }

        public bool ContainsProjectWithName(string name, StringComparison stringComparison = StringComparison.OrdinalIgnoreCase) {
            return EnumerateAllProjects().Any(x => x.Name.Equals(name, stringComparison));
        }

        public int EnsureSolutionIsLoaded(uint grfFlags) {
            return 0;
        }

        public int GenerateNextDefaultProjectName(string pszBaseName, string pszLocation, out string pbstrProjectName) {
            return GenerateUniqueProjectName(pszBaseName, out pbstrProjectName);
        }

        public int UpdateProjectFileLocation(IVsHierarchy pHierarchy) => 0;

        public int GetSolutionInfo(out string pbstrSolutionDirectory, out string pbstrSolutionFile, out string pbstrUserOptsFile) {
            pbstrSolutionDirectory = SolutionRootDirectory;
            pbstrSolutionFile = SolutionFileName;
            pbstrUserOptsFile = GetSuoFilePath();
            return HResult.S_OK;
        }

        /// <summary>
        /// Finds the project item of a file, among the solution items and the items of every loaded project.
        /// </summary>
        /// <param name="FileName">The full path of the file.</param>
        /// <returns>The item, or null if no project has the file (as in Visual Studio).</returns>
        public EnvDTE.ProjectItem FindProjectItem(string FileName) {
            foreach (VSHierarchyNode node in vsHierarchy.Items) {
                if (node.ExternalObject is EnvDTE.ProjectItem item && Matches(item)) {
                    return item;
                }
                if (node.ExternalObject is EnvDTE.Project project && node is SolutionItemNode { IsProject: true } && project.ProjectItems is { } items) {
                    EnvDTE.ProjectItem? found = Search(items);
                    if (found is not null) {
                        return found;
                    }
                }
            }
            return null!;

            EnvDTE.ProjectItem? Search(ProjectItems items) {
                foreach (EnvDTE.ProjectItem item in DTEEnumHelpers.Enumerate(items)) {
                    if (Matches(item)) {
                        return item;
                    }
                    if (item.ProjectItems is { } children) {
                        EnvDTE.ProjectItem? found = Search(children);
                        if (found is not null) {
                            return found;
                        }
                    }
                }
                return null;
            }

            bool Matches(EnvDTE.ProjectItem item) => item.FileCount > 0 && SolutionPaths.AreSame(item.FileNames[1], FileName);
        }

        #endregion
    }
}
