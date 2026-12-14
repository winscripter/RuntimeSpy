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
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    public abstract class Solution : IVsSolution,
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
        class View : SolutionView {
            readonly SolutionExplorer explorer;

            public override bool IsScoped => throw new NotImplementedException();

            public override void CollapseAll() => throw new NotImplementedException();
            public override HierarchyItem GetHierarchy() => throw new NotImplementedException();
            public override void Home() => throw new NotImplementedException();
            public override void Properties() => throw new NotImplementedException();
            public override void Properties(HierarchyItem target) => throw new NotImplementedException();
            public override void Refresh() => throw new NotImplementedException();
            public override void ScopeToThis(HierarchyItem target) => throw new NotImplementedException();

            public override void Search(string? query) => explorer.Search(query!);

            public override void ShowAllFiles() => throw new NotImplementedException();
        }

        readonly List<IVsSolutionEvents?> solutionEvents = new();
        readonly FileEntry slnFile;
        readonly string solutionName;
        readonly VSHierarchy vsHierarchy;

        protected Solution(FileEntry fileEntry) {
            slnFile = fileEntry;
            solutionName = slnFile.NameWithoutExtension;
            vsHierarchy = new(solutionName);
        }

        protected virtual void OnSolutionEventsAdded(IVsSolutionEvents newSolutionEvents) {
        }

        public int GetProjectEnum(uint grfEnumFlags, ref Guid rguidEnumOnlyThisType, out IEnumHierarchies ppenum) => throw new NotImplementedException();
        public int CreateProject(ref Guid rguidProjectType, string lpszMoniker, string lpszLocation, string lpszName, uint grfCreateFlags, ref Guid iidProject, out nint ppProject) => throw new NotImplementedException();
        public int GenerateUniqueProjectName(string lpszRoot, out string pbstrProjectName) => throw new NotImplementedException();
        public int GetProjectOfGuid(ref Guid rguidProjectID, out IVsHierarchy ppHierarchy) => throw new NotImplementedException();
        public int GetGuidOfProject(IVsHierarchy pHierarchy, out Guid pguidProjectID) => throw new NotImplementedException();
        public int GetSolutionInfo(out string pbstrSolutionDirectory, out string pbstrSolutionFile, out string pbstrUserOptsFile) => throw new NotImplementedException();
        public int SaveSolutionElement(uint grfSaveOpts, IVsHierarchy pHier, uint docCookie) => throw new NotImplementedException();
        public int CloseSolutionElement(uint grfCloseOpts, IVsHierarchy pHier, uint docCookie) => throw new NotImplementedException();
        public int GetProjectOfProjref(string pszProjref, out IVsHierarchy ppHierarchy, out string pbstrUpdatedProjref, VSUPDATEPROJREFREASON[] puprUpdateReason) => throw new NotImplementedException();
        public int GetProjrefOfProject(IVsHierarchy pHierarchy, out string pbstrProjref) => throw new NotImplementedException();
        public int GetProjectInfoOfProjref(string pszProjref, int propid, out object pvar) => throw new NotImplementedException();
        public int AddVirtualProject(IVsHierarchy pHierarchy, uint grfAddVPFlags) => throw new NotImplementedException();
        public int GetItemOfProjref(string pszProjref, out IVsHierarchy ppHierarchy, out uint pitemid, out string pbstrUpdatedProjref, VSUPDATEPROJREFREASON[] puprUpdateReason) => throw new NotImplementedException();
        public int GetProjrefOfItem(IVsHierarchy pHierarchy, uint itemid, out string pbstrProjref) => throw new NotImplementedException();
        public int GetItemInfoOfProjref(string pszProjref, int propid, out object pvar) => throw new NotImplementedException();
        public int GetProjectOfUniqueName(string pszUniqueName, out IVsHierarchy ppHierarchy) => throw new NotImplementedException();
        public int GetUniqueNameOfProject(IVsHierarchy pHierarchy, out string pbstrUniqueName) => throw new NotImplementedException();
        public int OpenSolutionFile(uint grfOpenOpts, string pszFilename) => throw new NotImplementedException();
        public int QueryEditSolutionFile(out uint pdwEditResult) => throw new NotImplementedException();
        public int CreateSolution(string lpszLocation, string lpszName, uint grfCreateFlags) => throw new NotImplementedException();
        public int GetProjectFactory(uint dwReserved, Guid[] pguidProjectType, string pszMkProject, out IVsProjectFactory ppProjectFactory) => throw new NotImplementedException();
        public int GetProjectTypeGuid(uint dwReserved, string pszMkProject, out Guid pguidProjectType) => throw new NotImplementedException();
        public int OpenSolutionViaDlg(string pszStartDirectory, int fDefaultToAllProjectsFilter) => throw new NotImplementedException();
        public int AddVirtualProjectEx(IVsHierarchy pHierarchy, uint grfAddVPFlags, ref Guid rguidProjectID) => throw new NotImplementedException();
        public int QueryRenameProject(IVsProject pProject, string pszMkOldName, string pszMkNewName, uint dwReserved, out int pfRenameCanContinue) => throw new NotImplementedException();
        public int OnAfterRenameProject(IVsProject pProject, string pszMkOldName, string pszMkNewName, uint dwReserved) => throw new NotImplementedException();
        public int RemoveVirtualProject(IVsHierarchy pHierarchy, uint grfRemoveVPFlags) => throw new NotImplementedException();
        public int CreateNewProjectViaDlg(string pszExpand, string pszSelect, uint dwReserved) => throw new NotImplementedException();
        public int GetVirtualProjectFlags(IVsHierarchy pHierarchy, out uint pgrfAddVPFlags) => throw new NotImplementedException();
        public int GenerateNextDefaultProjectName(string pszBaseName, string pszLocation, out string pbstrProjectName) => throw new NotImplementedException();
        public int GetProjectFilesInSolution(uint grfGetOpts, uint cProjects, string[] rgbstrProjectNames, out uint pcProjectsFetched) => throw new NotImplementedException();
        public int CanCreateNewProjectAtLocation(int fCreateNewSolution, string pszFullProjectFilePath, out int pfCanCreate) => throw new NotImplementedException();
        public int GetProjectFactory(uint dwReserved, ref Guid pguidProjectType, string pszMkProject, out IVsProjectFactory ppProjectFactory) => throw new NotImplementedException();
        public int UpdateProjectFileLocation(IVsHierarchy pHierarchy) => throw new NotImplementedException();
        public int CreateNewProjectViaDlgEx(string pszDlgTitle, string pszTemplateDir, string pszExpand, string pszSelect, string pszHelpTopic, uint cnpvdeFlags, IVsBrowseProjectLocation pBrowse) => throw new NotImplementedException();
        public int GetUniqueUINameOfProject(IVsHierarchy pHierarchy, out string pbstrUniqueName) => throw new NotImplementedException();
        public int CheckForAndSaveDeferredSaveSolution(int fCloseSolution, string pszMessage, string pszTitle, uint grfFlags) => throw new NotImplementedException();
        public int UpdateProjectFileLocationForUpgrade(string pszCurrentLocation, string pszUpgradedLocation) => throw new NotImplementedException();
        public void ResolveFaultedProjects(uint cHierarchies, IVsHierarchy[] rgHierarchies, IVsPropertyBag pProjectFaultResolutionContext, out uint pcResolved, out uint pcFailed) => throw new NotImplementedException();
        public Guid GetGuidOfProjectFile(string pszProjectFile) => throw new NotImplementedException();
        public int EnsureProjectsAreLoaded(uint cProjects, Guid[] guidProjects, uint grfFlags) => throw new NotImplementedException();
        public int EnsureProjectIsLoaded(ref Guid guidProject, uint grfFlags) => throw new NotImplementedException();
        public int EnsureSolutionIsLoaded(uint grfFlags) => throw new NotImplementedException();
        public int ReloadProject(ref Guid guidProjectID) => throw new NotImplementedException();
        public int UnloadProject(ref Guid guidProjectID, uint dwUnloadStatus) => throw new NotImplementedException();
        public int SetProjectParent(IVsHierarchy pProject, IVsHierarchy pParent) => throw new NotImplementedException();
        public int AddNewProjectFromTemplate(string szTemplatePath, Array rgCustomParams, string szTargetFramework, string szDestinationFolder, string szProjectName, IVsHierarchy pParent, out IVsHierarchy ppNewProj) => throw new NotImplementedException();
        public int AddExistingProject(string szFullPath, IVsHierarchy pParent, out IVsHierarchy ppNewProj) => throw new NotImplementedException();
        public int BrowseForExistingProject(string szDialogTitle, string szStartupLocation, Guid preferedProjectType, out string pbstrSelected) => throw new NotImplementedException();
        public void OpenFolder(string folderPath) => throw new NotImplementedException();
        public void CloseFolder(string folderPath) => throw new NotImplementedException();
        public int AdviseSolutionEventsEx(ref Guid guidCallerId, object pSink, out uint pdwCookie) => throw new NotImplementedException();
        public int BatchProjectAction(uint action, uint dwFlags, uint dwNumProjects, Guid[] rgProjects, out IVsBatchProjectActionContext pContext) => throw new NotImplementedException();
        public int IsBatchProjectActionBlocking(uint action, uint dwFlags, uint dwNumProjects, Guid[] rgProjects, out int pfIsBlocking) => throw new NotImplementedException();
        public int GetCurrentBatchProjectAction(out IVsBatchProjectActionContext pContext) => throw new NotImplementedException();
        public EnvDTE.Project Item(object index) => throw new NotImplementedException();
        public IEnumerator GetEnumerator() => throw new NotImplementedException();
        public void SaveAs(string FileName) => throw new NotImplementedException();
        public EnvDTE.Project AddFromTemplate(string FileName, string Destination, string ProjectName, bool Exclusive = false) => throw new NotImplementedException();
        public EnvDTE.Project AddFromFile(string FileName, bool Exclusive = false) => throw new NotImplementedException();
        public void Open(string FileName) => throw new NotImplementedException();
        public void Close(bool SaveFirst = false) => throw new NotImplementedException();
        public void Remove(EnvDTE.Project proj) => throw new NotImplementedException();
        public void Create(string Destination, string Name) => throw new NotImplementedException();
        public ProjectItem FindProjectItem(string FileName) => throw new NotImplementedException();
        public string ProjectItemsTemplatePath(string ProjectKind) => throw new NotImplementedException();
        public string get_TemplatePath(string ProjectType) => throw new NotImplementedException();
        public object get_Extender(string ExtenderName) => throw new NotImplementedException();

        public int Count => throw new NotImplementedException();

        public string FileName => slnFile.Name;

        public EnvDTE.Properties Properties => throw new NotImplementedException();

        public bool IsDirty { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public string FullName => throw new NotImplementedException();

        public bool Saved { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public Globals Globals => throw new NotImplementedException();

        public EnvDTE.AddIns AddIns => throw new NotImplementedException();

        public object ExtenderNames => throw new NotImplementedException();

        public string ExtenderCATID => throw new NotImplementedException();

        public bool IsOpen => throw new NotImplementedException();

        public EnvDTE.SolutionBuild SolutionBuild => throw new NotImplementedException();

        public Projects Projects => throw new NotImplementedException();

        public EnvDTE.Project AddSolutionFolder(string Name) => throw new NotImplementedException();
        public string GetProjectTemplate(string TemplateName, string Language) => throw new NotImplementedException();
        public string GetProjectItemTemplate(string TemplateName, string Language) => throw new NotImplementedException();
        public Templates GetProjectItemTemplates(string Language, string CustomDataSignature) => throw new NotImplementedException();
        public EnvDTE.Project AddFromTemplateEx(string FileName, string Destination, string ProjectName, string SolutionName, bool Exclusive = true, uint Options = 0) => throw new NotImplementedException();

        [Import]
        public DTE DTE { get; set; } = null!;

        public DTE Parent => DTE;

        public int GetProperty(int propid, out object pvar) {
            return vsHierarchy.GetProperty(VSItemID.Root, propid, out pvar);
        }

        public int SetProperty(int propid, object var) {
            return vsHierarchy.SetProperty(VSItemID.Root, propid, var);
        }

        #region Not Supported and Abstract members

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
    }
}
