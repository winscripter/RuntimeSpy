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
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.Linq;
using VSLangProj;
using VSLangProj140;
using VSLangProj150;
using VSLangProj80;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    public abstract class Project :
        ExtenderSupportingAPI,
        IVsProject,
        IVsProject2,
        IVsProject3,
        IVsProject4,
        IVsProject5,
        EnvDTE.Project,
        VSProject,
        VSProject2,
        VSProject3,
        VSProject4,
        INotifyPropertyChanged,
        INotifyPropertyChanging {
        /// <summary>
        /// StringComparison for filenames
        /// </summary>
        const StringComparison FileStringComparison = StringComparison.OrdinalIgnoreCase;

        bool isDirty;
        bool gone;
        string projectName;
        readonly string? templatePath;
        readonly ProjectImports projectImports;
        readonly IFileSystem fileSystem;
        FileEntry? mainProjectFile;         // For traditional projects (e.g. C# project), that have a project file (such as csproj, vbproj, vcxproj)
        DirectoryEntry? mainDirectory;      // For folders (which are still treated as projects)
        readonly VSHierarchyNode hierarchyNode;

        public Project(string name, IFileSystem fileSystem, VSHierarchyNode hierarchyNode, string? templatePath = null) {
            CheckProjectName(name);
            projectName = name;
            projectImports = new(this);
            this.fileSystem = Requires.NotNull(fileSystem, nameof(fileSystem));
            this.hierarchyNode = Requires.NotNull(hierarchyNode, nameof(hierarchyNode));
            this.templatePath = templatePath;
        }

        protected virtual void DeleteCore() {
        }

        /// <summary>
        /// The node of this project inside its own hierarchy (usually the root).
        /// </summary>
        public VSHierarchyNode HierarchyNode => hierarchyNode;

        /// <summary>
        /// The hierarchy of this project: the files and folders it holds. The solution nests it under
        /// the project's node in the solution hierarchy.
        /// </summary>
        public VSHierarchy? Hierarchy => hierarchyNode.Hierarchy;

        [Import]
        public DTE DTE { get; set; } = null!;

        /// <summary>
        /// Whether this project was created from a template.
        /// </summary>
        public bool ProjectCreatedFromTemplate => templatePath is not null;

        /// <summary>
        /// Ensures this project wasn't deleted AND is present in the current solution.
        /// </summary>
        protected void EnsurePresent() {
            if (gone) {
                throw new InvalidOperationException("This project was deleted or is no longer part of the current solution");
            }
        }

        protected virtual void CheckProjectName(string projectName) {
            if (string.IsNullOrWhiteSpace(projectName)) {
                throw new InvalidOperationException("Project name cannot be empty");
            }
        }

        public Imports Imports => projectImports;

        [Category("Project changes")]
        [DisplayName("Project is dirty")]
        [Description(
            "Whether the project contains unsaved changes and the user must save them before closing the project.  " +
            "This applies to any unsaved file inside the project, and the project file itself (e.g. csproj, vbproj, etc).  " +
            "To save changes, the user must use the Save (Ctrl+S) or Save All (Ctrl+Shift+S) feature to ensure that changes persist.")]
        [DefaultValue(false)]
        [Bindable(true)]
        public bool IsDirty {
            get {
                EnsurePresent();
                return isDirty;
            }
            set {
                EnsurePresent();
                if (isDirty != value) {
                    RaisePropertyChanging(nameof(IsDirty));
                    isDirty = value;
                    RaisePropertyChanged(nameof(IsDirty));
                }
            }
        }

        // NOTE: I've tested this, and Visual Studio doesn't like empty project names.
        // I've created a blank class library named ClassLibrary1.csproj, then renamed
        // it in File Explorer to just .csproj, and when I started Visual Studio
        // and opened the solution, the project failed to load with error:
        //      "parameter cannot start with null or be empty"
        // So, we know that we have to reject empty/wspace project names.
        [Category("Project info")]
        [DisplayName("Project name")]
        [Description(
            "The name of the project.  The user can choose a name when creating a project, or rename it.  " +
            "By default, project names cannot be null, empty, or white-space.  However, custom implementations  " +
            "can override this behavior through the protected virtual function 'CheckProjectName'.")]
        [Bindable(true)]
        public string Name {
            get {
                EnsurePresent();
                return projectName;
            }
            set {
                EnsurePresent();
                CheckProjectName(value);
                if (projectName != value) {
                    RaisePropertyChanging(nameof(Name));
                    projectName = value;
                    RaisePropertyChanged(nameof(Name));
                }
            }
        }

        public abstract int IsDocumentInProject(string pszMkDocument, out int pfFound, VSDOCUMENTPRIORITY[] pdwPriority, out uint pitemid);
        public abstract int OpenItem(uint itemid, ref Guid rguidLogicalView, nint punkDocDataExisting, out IVsWindowFrame ppWindowFrame);
        public abstract int GetItemContext(uint itemid, out Microsoft.VisualStudio.OLE.Interop.IServiceProvider ppSP);
        public abstract int GenerateUniqueItemName(uint itemidLoc, string pszExt, string pszSuggestedRoot, out string pbstrItemName);
        public abstract int AddItem(uint itemidLoc, VSADDITEMOPERATION dwAddItemOperation, string pszItemName, uint cFilesToOpen, string[] rgpszFilesToOpen, nint hwndDlgOwner, VSADDRESULT[] pResult);
        public abstract int RemoveItem(uint dwReserved, uint itemid, out int pfResult);
        public abstract int ReopenItem(uint itemid, ref Guid rguidEditorType, string pszPhysicalView, ref Guid rguidLogicalView, nint punkDocDataExisting, out IVsWindowFrame ppWindowFrame);
        public abstract int AddItemWithSpecific(uint itemidLoc, VSADDITEMOPERATION dwAddItemOperation, string pszItemName, uint cFilesToOpen, string[] rgpszFilesToOpen, nint hwndDlgOwner, uint grfEditorFlags, ref Guid rguidEditorType, string pszPhysicalView, ref Guid rguidLogicalView, VSADDRESULT[] pResult);
        public abstract int OpenItemWithSpecific(uint itemid, uint grfEditorFlags, ref Guid rguidEditorType, string pszPhysicalView, ref Guid rguidLogicalView, nint punkDocDataExisting, out IVsWindowFrame ppWindowFrame);
        public abstract int TransferItem(string pszMkDocumentOld, string pszMkDocumentNew, IVsWindowFrame punkWindowFrame);
        public abstract int IsDocumentInProject2(string pszMkDocument, out int pfFound, out int pdwPriority2, out uint pitemid);
        public abstract void SaveAs(string NewFileName);
        public abstract void Save(string FileName = "");

        public abstract string FileName { get; }

        public abstract Projects Collection { get; }

        public abstract ProjectItems ProjectItems { get; }

        public abstract EnvDTE.Properties Properties { get; }

        public abstract string UniqueName { get; }

        public abstract object Object { get; }

        public abstract string FullName { get; }

        public abstract bool Saved { get; set; }

        public abstract ConfigurationManager ConfigurationManager { get; }

        public abstract Globals Globals { get; }

        public abstract ProjectItem ParentProjectItem { get; }

        public abstract CodeModel CodeModel { get; }

        public abstract ProjectItem CreateWebReferencesFolder();
        public abstract ProjectItem AddWebReference(string bstrUrl);
        public abstract void Refresh();
        public abstract void CopyProject(string bstrDestFolder, string bstrDestUNCPath, prjCopyProjectOption copyProjectOption, string bstrUsername, string bstrPassword);
        public abstract void Exec(prjExecCommand command, int bSuppressUI, object varIn, out object pVarOut);
        public abstract void GenerateKeyPairFiles(string strPublicPrivateFile, string strPublicOnlyFile = "0");
        public abstract string GetUniqueFilename(object pDispatch, string bstrRoot, string bstrDesiredExt);

        public abstract References References { get; }

        public abstract ProjectItem WebReferencesFolder { get; }

        public abstract bool WorkOffline { get; set; }

        public abstract VSProjectEvents Events { get; }

        public abstract object PublishManager { get; }

        public abstract AnalyzerReferences AnalyzerReferences { get; }

        public abstract PackageReferences PackageReferences { get; }

        public string TemplatePath {
            get {
                if (ProjectCreatedFromTemplate)
                    return templatePath!;
                throw new InvalidOperationException("This project does not have a template path associated with it");
            }
        }

        public virtual VSProjectEvents2 Events2 {
            get {
                if (Events is VSProjectEvents2 vspe2)
                    return vspe2;
                throw new NotImplementedException("This implementation does not support VSProjectEvents2");
            }
        }

        public virtual void Delete() {
            if (gone) {
                throw new InvalidOperationException("This project was already deleted, or is no longer part of the current solution.");
            }

            gone = true;
            DeleteCore();
        }

        #region Misc

        public int GetMkDocument(uint itemid, out string pbstrMkDocument) {
            VSHierarchy hierarchy = hierarchyNode.Hierarchy!;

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

        #endregion

        #region Item Types and File Ending With

        /// <summary>
        /// Whether there's a file in this project that ends with <paramref name="pszEndingWith"/>.
        /// </summary>
        /// <param name="pszEndingWith">String that a filename must end with</param>
        /// <param name="pfDoesContain">1 is moved here if a file ending with <paramref name="pszEndingWith"/> was found... otherwise, 0.</param>
        /// <returns>S_OK</returns>
        public int ContainsFileEndingWith(string pszEndingWith, out int pfDoesContain) {
            foreach (EnvDTE.ProjectItem prjItem in DTEEnumHelpers.Enumerate(ProjectItems)) {
                string name = prjItem.Name;

                // filenames are case-insensitive
                if (name.EndsWith(pszEndingWith, FileStringComparison)) {
                    pfDoesContain = 1;
                    return 0;
                }
            }

            pfDoesContain = 0;
            return 0;
        }

        /// <summary>
        /// Whether there's a file in this project whose item type is <paramref name="pszItemType"/>.
        /// </summary>
        /// <param name="pszItemType">The item type</param>
        /// <param name="pfDoesContain">1 is moved here if a file with <paramref name="pszItemType"/>... otherwise, 0.</param>
        /// <returns>S_OK</returns>
        public int ContainsFileWithItemType(string pszItemType, out int pfDoesContain) {
            foreach (EnvDTE.ProjectItem prjItem in DTEEnumHelpers.Enumerate(ProjectItems)) {
                string itemType = prjItem.Kind;

                if (itemType == pszItemType) {
                    pfDoesContain = 1;
                    return 0;
                }
            }

            pfDoesContain = 0;
            return 0;
        }

        public int GetFilesEndingWith(string pszEndingWith, uint celt, uint[] rgItemids, out uint pcActual) {
            Debug.Assert(celt == rgItemids.Length);

            int top = 0;
            int limit = rgItemids.Length;
            int actual = 0;

            foreach (IProjectItemEx prjItem in DTEEnumHelpers.Enumerate(ProjectItems).OfType<IProjectItemEx>()) {
                if (!prjItem.Name.EndsWith(pszEndingWith, FileStringComparison))
                    continue;

                actual++;
                if (top < limit)
                    rgItemids[top++] = prjItem.ItemID;
            }

            pcActual = (uint)actual;
            return 0;
        }

        public int GetFilesWithItemType(string pszItemType, uint celt, uint[] rgItemids, out uint pcActual) {
            Debug.Assert(celt == rgItemids.Length);

            int top = 0;
            int limit = rgItemids.Length;
            int actual = 0;

            foreach (IProjectItemEx prjItem in DTEEnumHelpers.Enumerate(ProjectItems).OfType<IProjectItemEx>()) {
                if (prjItem.Kind != pszItemType)
                    continue;

                actual++;
                if (top < limit)
                    rgItemids[top++] = prjItem.ItemID;
            }

            pcActual = (uint)actual;
            return 0;
        }

        #endregion

        #region VSLangProj duplicate properties

        EnvDTE.Project VSProject.Project => this;

        EnvDTE.Project VSProject2.Project => this;

        EnvDTE.Project VSProject3.Project => this;

        EnvDTE.Project VSProject4.Project => this;

        #endregion

        #region Identification

        /// <summary>
        /// See <see cref="ProjectGuids"/>.
        /// </summary>
        public abstract string Kind { get; }

        /// <summary>
        /// Whether the project can be started.
        /// </summary>
        public virtual bool CanRun =>
            !(Kind.Equals(ProjectGuids.MiscellaneousFile, StringComparison.OrdinalIgnoreCase)
            || Kind.Equals(ProjectGuids.SharedProject, StringComparison.OrdinalIgnoreCase)
            || Kind.Equals(ProjectGuids.Unmodelled, StringComparison.OrdinalIgnoreCase)
            || Kind.Equals(ProjectGuids.SolutionFolder, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Whether this is a folder.  Solution folders are, like projects, built with <see cref="EnvDTE.Project"/>.
        /// </summary>
        public virtual bool IsFolder => Kind.Equals(ProjectGuids.SolutionFolder, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Whether this is a shared project.
        /// </summary>
        public virtual bool IsSharedProject => Kind.Equals(ProjectGuids.SharedProject, StringComparison.OrdinalIgnoreCase);

        #endregion

        #region Build Manager

        public abstract BuildManagerBase BuildManager { get; }

        BuildManager VSProject4.BuildManager => BuildManager;

        BuildManager VSProject3.BuildManager => BuildManager;

        BuildManager VSProject2.BuildManager => BuildManager;

        BuildManager VSProject.BuildManager => BuildManager;

        #endregion
    }
}
