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

using Microsoft;
using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   The Add New Item / Add Existing Item dialog service (SVsAddProjectItemDlg).
    /// </para>
    /// <para>
    ///   As in Visual Studio, the dialog adds what the user picks to the project itself, through
    ///   <see cref="IVsProject.AddItem"/> (or <see cref="IVsProject3.AddItemWithSpecific"/>). There are no modal
    ///   dialogs in RuntimeSpy, so the Add*Dlg methods show the window and return S_OK straight away; the item
    ///   is added when the user confirms. The in/out location and filter arguments are passed to the window and
    ///   left unchanged, and "don't show again" is never set.
    /// </para>
    /// <para>
    ///   The IVsFilterAddProjectItemDlg members are the default filter, used when the project has none: they
    ///   hide nothing. Derive from this class to filter.
    /// </para>
    /// </summary>
    public class AddProjectItemDlg : IVsAddProjectItemDlg, IVsAddProjectItemDlg2, IVsAddProjectItemDlg3, IVsAddWebReferenceDlg, IVsAddWebReferenceDlg2, IVsFilterAddProjectItemDlg, IVsFilterAddProjectItemDlg2 {
        readonly IProjectSystemUtilityService utilityService;
        readonly Solution? solution;

        /// <summary>
        /// Creates the dialog service.
        /// </summary>
        /// <param name="utilityService">Shows the window.</param>
        /// <param name="solution">The solution, used to find projects by ID for the *Remotable methods; may be null.</param>
        public AddProjectItemDlg(IProjectSystemUtilityService utilityService, Solution? solution = null) {
            this.utilityService = Requires.NotNull(utilityService, nameof(utilityService));
            this.solution = solution;
        }

        #region Showing the window

        int IVsAddProjectItemDlg.AddProjectItemDlg(uint itemidLoc, ref Guid rguidProject, IVsProject pProject, uint grfAddFlags, string lpszExpand, string lpszSelect, ref string pbstrLocation, ref string pbstrFilter, out int pfDontShowAgain) {
            return AddProjectItemDlgTitledEx(itemidLoc, ref rguidProject, pProject, grfAddFlags, null!, null!, null!, lpszExpand, lpszSelect, ref pbstrLocation, ref pbstrFilter, out pfDontShowAgain);
        }

        int IVsAddProjectItemDlg2.AddProjectItemDlg(uint itemidLoc, ref Guid rguidProject, IVsProject pProject, uint grfAddFlags, string lpszExpand, string lpszSelect, ref string pbstrLocation, ref string pbstrFilter, out int pfDontShowAgain) {
            return AddProjectItemDlgTitledEx(itemidLoc, ref rguidProject, pProject, grfAddFlags, null!, null!, null!, lpszExpand, lpszSelect, ref pbstrLocation, ref pbstrFilter, out pfDontShowAgain);
        }

        public int AddProjectItemDlgTitled(uint itemidLoc, ref Guid rguidProject, IVsProject pProject, uint grfAddFlags, string lpszDlgTitle, string lpszExpand, string lpszSelect, ref string pbstrLocation, ref string pbstrFilter, out int pfDontShowAgain) {
            return AddProjectItemDlgTitledEx(itemidLoc, ref rguidProject, pProject, grfAddFlags, lpszDlgTitle, null!, null!, lpszExpand, lpszSelect, ref pbstrLocation, ref pbstrFilter, out pfDontShowAgain);
        }

        /// <summary>
        /// Shows the Add Item window for <paramref name="pProject"/>.
        /// </summary>
        /// <param name="itemidLoc">The folder of the project the items go to.</param>
        /// <param name="rguidProject">The project type, for the templates shown.</param>
        /// <param name="pProject">The project.</param>
        /// <param name="grfAddFlags">__VSADDITEMFLAGS.</param>
        /// <param name="lpszDlgTitle">The window title, or null.</param>
        /// <param name="lpszTreeViewTitle">The title of the template tree, or null.</param>
        /// <param name="lpszHelpTopic">Not used.</param>
        /// <param name="lpszExpand">The template tree node to expand, or null.</param>
        /// <param name="lpszSelect">The template to select, or null.</param>
        /// <param name="pbstrLocation">The folder to start in, for existing items; left unchanged.</param>
        /// <param name="pbstrFilter">The file filter, for existing items; left unchanged.</param>
        /// <param name="pfDontShowAgain">Always 0.</param>
        /// <returns>S_OK, or E_INVALIDARG for a null project.</returns>
        public int AddProjectItemDlgTitledEx(uint itemidLoc, ref Guid rguidProject, IVsProject pProject, uint grfAddFlags, string lpszDlgTitle, string lpszTreeViewTitle, string lpszHelpTopic, string lpszExpand, string lpszSelect, ref string pbstrLocation, ref string pbstrFilter, out int pfDontShowAgain) {
            pfDontShowAgain = 0;
            if (pProject is null) {
                return HResult.E_INVALIDARG;
            }
            Show(pProject, itemidLoc, rguidProject, grfAddFlags, lpszDlgTitle, lpszTreeViewTitle, lpszHelpTopic, lpszExpand, lpszSelect, pbstrLocation, pbstrFilter, null);
            return HResult.S_OK;
        }

        /// <summary>
        /// Shows the Add Item window for the project with ID <paramref name="rguidProjectId"/>.
        /// </summary>
        /// <exception cref="ArgumentException">No project of the solution has this ID.</exception>
        public void AddProjectItemDlgRemotable(uint itemidLoc, ref Guid rguidProjectId, uint grfAddFlags, string lpszDlgTitle, string lpszTreeViewTitle, string lpszHelpTopic, string lpszExpand, string lpszSelect, ref string pbstrLocation, ref string pbstrFilter, out int pfDontShowAgain) {
            pfDontShowAgain = 0;
            (IVsProject project, Guid projectType) = FindProject(rguidProjectId);
            Show(project, itemidLoc, projectType, grfAddFlags, lpszDlgTitle, lpszTreeViewTitle, lpszHelpTopic, lpszExpand, lpszSelect, pbstrLocation, pbstrFilter, null);
        }

        /// <summary>
        /// Shows the Add New Item window for web items of a language, for the project with ID <paramref name="rguidProjectId"/>.
        /// </summary>
        /// <exception cref="ArgumentException">No project of the solution has this ID.</exception>
        public void AddNewWebProjectItemDlgRemotable(uint itemidLoc, ref Guid rguidProjectId, string pszDlgTitle, string lpszHelpTopic, string lpszLanguage, string lpszSelect, uint options) {
            (IVsProject project, Guid projectType) = FindProject(rguidProjectId);
            uint flags = options | (uint)__VSADDITEMFLAGS.VSADDITEM_AddNewItems;
            Show(project, itemidLoc, projectType, flags, pszDlgTitle, null, lpszHelpTopic, null, lpszSelect, null, null, lpszLanguage);
        }

        void Show(IVsProject project, uint itemID, Guid projectType, uint flags, string? title, string? treeViewTitle, string? helpTopic, string? expand, string? select, string? location, string? filter, string? language) {
            AddProjectItemDialogOptions options = new(project, itemID) {
                ProjectType = projectType,
                Flags = flags,
                Title = title,
                TreeViewTitle = treeViewTitle,
                HelpTopic = helpTopic,
                Expand = expand,
                Select = select,
                Location = location,
                FileFilter = filter,
                Language = language,
                ItemFilter = project as IVsFilterAddProjectItemDlg ?? this,
            };
            utilityService.ShowAddProjectItemDialog(options, result => Marshal.ThrowExceptionForHR(AddToProject(project, itemID, result)));
        }

        (IVsProject Project, Guid ProjectType) FindProject(Guid projectID) {
            SolutionItemNode? node = solution?.FindProjectNode(projectID);
            IVsProject? project = node?.NestedHierarchy as IVsProject ?? node?.ExternalObject as IVsProject;
            if (node is null || project is null) {
                throw new ArgumentException($"No loaded project has the ID {projectID:B}", nameof(projectID));
            }
            return (project, node.TypeGuid);
        }

        /// <summary>
        /// Adds what the user chose to the project: a new item is created from its template (the project runs
        /// the template wizard for .vstemplate, .vsz and .zip templates, and copies any other file), existing
        /// files are copied in or linked.
        /// </summary>
        /// <param name="project">The project.</param>
        /// <param name="itemID">The folder the items go to.</param>
        /// <param name="result">The choice of the user.</param>
        /// <returns>The HRESULT of IVsProject.AddItem.</returns>
        protected virtual int AddToProject(IVsProject project, uint itemID, AddProjectItemDialogResult result) {
            VSADDRESULT[] addResult = new VSADDRESULT[1];
            if (result.IsNewItem) {
                VSADDITEMOPERATION operation = IsWizardTemplate(result.TemplateFile!) ? VSADDITEMOPERATION.VSADDITEMOP_RUNWIZARD : VSADDITEMOPERATION.VSADDITEMOP_CLONEFILE;
                return project.AddItem(itemID, operation, result.ItemName, 1, new[] { result.TemplateFile! }, 0, addResult);
            }
            if (result.Files.Count == 0) {
                return HResult.S_OK;
            }
            VSADDITEMOPERATION existing = result.LinkToFiles ? VSADDITEMOPERATION.VSADDITEMOP_LINKTOFILE : VSADDITEMOPERATION.VSADDITEMOP_OPENFILE;
            return project.AddItem(itemID, existing, null, (uint)result.Files.Count, result.Files.ToArray(), 0, addResult);
        }

        static bool IsWizardTemplate(string templateFile) {
            return templateFile.EndsWith(".vstemplate", StringComparison.OrdinalIgnoreCase)
                || templateFile.EndsWith(".vsz", StringComparison.OrdinalIgnoreCase)
                || templateFile.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
        }

        #endregion

        #region Adding without the window

        /// <summary>
        /// Adds a new item made from a template, without showing the window.
        /// </summary>
        /// <param name="itemidLoc">The folder the item goes to.</param>
        /// <param name="rguidProject">The project type.</param>
        /// <param name="pProject">The project.</param>
        /// <param name="grfEditorFlags">__VSSPECIFICEDITORFLAGS, for opening the new item.</param>
        /// <param name="rguidEditorType">The editor to open it with.</param>
        /// <param name="pszPhysicalView">The physical view to open.</param>
        /// <param name="rguidLogicalView">The logical view to open.</param>
        /// <param name="pszItemName">The name of the new item.</param>
        /// <param name="pbstrFileToAdd">The template file the item is made from.</param>
        /// <returns>S_OK, E_INVALIDARG, or the HRESULT of the project.</returns>
        public int AddNewProjectItem(uint itemidLoc, ref Guid rguidProject, IVsProject pProject, uint grfEditorFlags, ref Guid rguidEditorType, string pszPhysicalView, ref Guid rguidLogicalView, string pszItemName, ref string pbstrFileToAdd) {
            if (pProject is null || string.IsNullOrEmpty(pbstrFileToAdd)) {
                return HResult.E_INVALIDARG;
            }
            VSADDITEMOPERATION operation = IsWizardTemplate(pbstrFileToAdd) ? VSADDITEMOPERATION.VSADDITEMOP_RUNWIZARD : VSADDITEMOPERATION.VSADDITEMOP_CLONEFILE;
            return AddWithEditor(pProject, itemidLoc, operation, pszItemName, new[] { pbstrFileToAdd }, grfEditorFlags, ref rguidEditorType, pszPhysicalView, ref rguidLogicalView);
        }

        /// <summary>
        /// Adds existing files, without showing the window.
        /// </summary>
        /// <param name="itemidLoc">The folder the items go to.</param>
        /// <param name="rguidProject">The project type.</param>
        /// <param name="pProject">The project.</param>
        /// <param name="grfEditorFlags">__VSSPECIFICEDITORFLAGS, for opening the items.</param>
        /// <param name="rguidEditorType">The editor to open them with.</param>
        /// <param name="pszPhysicalView">The physical view to open.</param>
        /// <param name="rguidLogicalView">The logical view to open.</param>
        /// <param name="cFilesToAdd">The number of files.</param>
        /// <param name="rgpszFilesToAdd">The files.</param>
        /// <returns>S_OK, E_INVALIDARG, or the HRESULT of the project.</returns>
        public int AddExistingProjectItems(uint itemidLoc, ref Guid rguidProject, IVsProject pProject, uint grfEditorFlags, ref Guid rguidEditorType, string pszPhysicalView, ref Guid rguidLogicalView, uint cFilesToAdd, string[] rgpszFilesToAdd) {
            if (pProject is null || rgpszFilesToAdd is null) {
                return HResult.E_INVALIDARG;
            }
            string[] files = rgpszFilesToAdd.Take((int)Math.Min(cFilesToAdd, (uint)rgpszFilesToAdd.Length)).ToArray();
            return AddWithEditor(pProject, itemidLoc, VSADDITEMOPERATION.VSADDITEMOP_OPENFILE, null, files, grfEditorFlags, ref rguidEditorType, pszPhysicalView, ref rguidLogicalView);
        }

        static int AddWithEditor(IVsProject project, uint itemID, VSADDITEMOPERATION operation, string? itemName, string[] files, uint editorFlags, ref Guid editorType, string physicalView, ref Guid logicalView) {
            VSADDRESULT[] result = new VSADDRESULT[1];
            if (project is IVsProject3 withEditor) {
                return withEditor.AddItemWithSpecific(itemID, operation, itemName, (uint)files.Length, files, 0, editorFlags, ref editorType, physicalView, ref logicalView, result);
            }
            return project.AddItem(itemID, operation, itemName, (uint)files.Length, files, 0, result);
        }

        #endregion

        #region Web references

        /// <summary>
        /// Not supported: web references are discovered over the network, and RuntimeSpy works offline.
        /// </summary>
        /// <param name="pbstrWebReferenceUrl">Always empty.</param>
        /// <param name="pfCancelled">Always 1.</param>
        /// <returns>E_NOTIMPL</returns>
        public int AddWebReferenceDlg(out string pbstrWebReferenceUrl, out int pfCancelled) {
            pbstrWebReferenceUrl = string.Empty;
            pfCancelled = 1;
            return HResult.E_NOTIMPL;
        }

        /// <summary>
        /// Not supported: web references are discovered over the network, and RuntimeSpy works offline.
        /// </summary>
        /// <returns>E_NOTIMPL</returns>
        public int AddWebReferenceDlg(IDiscoverySession pDiscoverySession, out string pbstrWebReferenceUrl, out string pbstrWebReferenceName, out IDiscoveryResult ppIDiscoveryResult, out int pfCancelled) {
            pbstrWebReferenceUrl = string.Empty;
            pbstrWebReferenceName = string.Empty;
            ppIDiscoveryResult = null!;
            pfCancelled = 1;
            return HResult.E_NOTIMPL;
        }

        #endregion

        #region Default filter: hides nothing

        public virtual int FilterTreeItemByLocalizedName(ref Guid rguidProjectItemTemplates, string pszLocalizedName, out int pfFilter) => NoFilter(out pfFilter);
        public virtual int FilterTreeItemByTemplateDir(ref Guid rguidProjectItemTemplates, string pszTemplateDir, out int pfFilter) => NoFilter(out pfFilter);
        public virtual int FilterListItemByLocalizedName(ref Guid rguidProjectItemTemplates, string pszLocalizedName, out int pfFilter) => NoFilter(out pfFilter);
        public virtual int FilterListItemByTemplateFile(ref Guid rguidProjectItemTemplates, string pszTemplateFile, out int pfFilter) => NoFilter(out pfFilter);
        public virtual int FilterTreeItemByCategory(ref Guid rguidProjectItemTemplates, string pszCategoryName, out int pfFilter) => NoFilter(out pfFilter);
        public virtual int FilterListItemByCategory(ref Guid rguidProjectItemTemplates, string pszCategoryName, out int pfFilter) => NoFilter(out pfFilter);

        static int NoFilter(out int pfFilter) {
            pfFilter = 0;
            return HResult.S_OK;
        }

        #endregion
    }
}
