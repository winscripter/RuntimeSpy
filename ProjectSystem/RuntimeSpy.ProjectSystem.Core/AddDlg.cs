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
using System;

namespace RuntimeSpy.ProjectSystem.Core {
    class AddProjectItemDlg : IVsAddProjectItemDlg, IVsAddProjectItemDlg2, IVsAddProjectItemDlg3, IVsAddWebReferenceDlg, IVsAddWebReferenceDlg2, IVsFilterAddProjectItemDlg, IVsFilterAddProjectItemDlg2 {
        int IVsAddProjectItemDlg.AddProjectItemDlg(
            uint itemidLoc,
            ref Guid rguidProject,
            IVsProject pProject,
            uint grfAddFlags,
            string lpszExpand,
            string lpszSelect,
            ref string pbstrLocation,
            ref string pbstrFilter,
            out int pfDontShowAgain)
            => throw new NotImplementedException();

        int IVsAddProjectItemDlg2.AddProjectItemDlg(
            uint itemidLoc,
            ref Guid rguidProject,
            IVsProject pProject,
            uint grfAddFlags,
            string lpszExpand,
            string lpszSelect,
            ref string pbstrLocation,
            ref string pbstrFilter,
            out int pfDontShowAgain)
            => throw new NotImplementedException();

        public int AddProjectItemDlgTitled(
            uint itemidLoc,
            ref Guid rguidProject,
            IVsProject pProject,
            uint grfAddFlags,
            string lpszDlgTitle,
            string lpszExpand,
            string lpszSelect,
            ref string pbstrLocation,
            ref string pbstrFilter,
            out int pfDontShowAgain)
            => throw new NotImplementedException();

        public int AddNewProjectItem(
            uint itemidLoc,
            ref Guid rguidProject,
            IVsProject pProject,
            uint grfEditorFlags,
            ref Guid rguidEditorType,
            string pszPhysicalView,
            ref Guid rguidLogicalView,
            string pszItemName,
            ref string pbstrFileToAdd)
            => throw new NotImplementedException();

        public int AddExistingProjectItems(
            uint itemidLoc,
            ref Guid rguidProject,
            IVsProject pProject,
            uint grfEditorFlags,
            ref Guid rguidEditorType,
            string pszPhysicalView,
            ref Guid rguidLogicalView,
            uint cFilesToAdd,
            string[] rgpszFilesToAdd) => throw new NotImplementedException();

        public int AddProjectItemDlgTitledEx(
            uint itemidLoc,
            ref Guid rguidProject,
            IVsProject pProject,
            uint grfAddFlags,
            string lpszDlgTitle,
            string lpszTreeViewTitle,
            string lpszHelpTopic,
            string lpszExpand,
            string lpszSelect,
            ref string pbstrLocation,
            ref string pbstrFilter,
            out int pfDontShowAgain) => throw new NotImplementedException();

        public void AddProjectItemDlgRemotable(
            uint itemidLoc,
            ref Guid rguidProjectId,
            uint grfAddFlags,
            string lpszDlgTitle,
            string lpszTreeViewTitle,
            string lpszHelpTopic,
            string lpszExpand,
            string lpszSelect,
            ref string pbstrLocation,
            ref string pbstrFilter,
            out int pfDontShowAgain) => throw new NotImplementedException();

        public void AddNewWebProjectItemDlgRemotable(uint itemidLoc, ref Guid rguidProjectId, string pszDlgTitle, string lpszHelpTopic, string lpszLanguage, string lpszSelect, uint options) => throw new NotImplementedException();
        public int AddWebReferenceDlg(out string pbstrWebReferenceUrl, out int pfCancelled) => throw new NotImplementedException();
        public int AddWebReferenceDlg(IDiscoverySession pDiscoverySession, out string pbstrWebReferenceUrl, out string pbstrWebReferenceName, out IDiscoveryResult ppIDiscoveryResult, out int pfCancelled) => throw new NotImplementedException();
        public int FilterTreeItemByLocalizedName(ref Guid rguidProjectItemTemplates, string pszLocalizedName, out int pfFilter) => throw new NotImplementedException();
        public int FilterTreeItemByTemplateDir(ref Guid rguidProjectItemTemplates, string pszTemplateDir, out int pfFilter) => throw new NotImplementedException();
        public int FilterListItemByLocalizedName(ref Guid rguidProjectItemTemplates, string pszLocalizedName, out int pfFilter) => throw new NotImplementedException();
        public int FilterListItemByTemplateFile(ref Guid rguidProjectItemTemplates, string pszTemplateFile, out int pfFilter) => throw new NotImplementedException();
        public int FilterTreeItemByCategory(ref Guid rguidProjectItemTemplates, string pszCategoryName, out int pfFilter) => throw new NotImplementedException();
        public int FilterListItemByCategory(ref Guid rguidProjectItemTemplates, string pszCategoryName, out int pfFilter) => throw new NotImplementedException();
    }
}
