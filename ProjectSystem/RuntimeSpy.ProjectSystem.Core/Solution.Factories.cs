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
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    // Project factories, templates, the New Project and Add Existing Project windows, and questions
    // about the projects of the solution.
    partial class Solution {
        readonly ProjectFactoryCatalog projectFactories;

        /// <summary>
        /// The project factories the solution opens projects with.
        /// </summary>
        public ProjectFactoryCatalog ProjectFactories => projectFactories;

        #region Factories

        /// <summary>
        /// Gets the factory of a project type. When the type is <see cref="Guid.Empty"/>, it is worked out
        /// from <paramref name="pszMkProject"/> and written back into <paramref name="pguidProjectType"/>.
        /// </summary>
        /// <param name="dwReserved">Reserved.</param>
        /// <param name="pguidProjectType">One element: the project type, in and out.</param>
        /// <param name="pszMkProject">The project file, used when the type is not known.</param>
        /// <param name="ppProjectFactory">The factory.</param>
        /// <returns>S_OK, E_INVALIDARG, or REGDB_E_CLASSNOTREG when no factory handles the type.</returns>
        public int GetProjectFactory(uint dwReserved, Guid[] pguidProjectType, string pszMkProject, out IVsProjectFactory ppProjectFactory) {
            ppProjectFactory = null!;
            if (pguidProjectType is not { Length: > 0 }) {
                return HResult.E_INVALIDARG;
            }
            int hr = GetProjectFactory(dwReserved, ref pguidProjectType[0], pszMkProject, out ppProjectFactory);
            return hr;
        }

        public int GetProjectFactory(uint dwReserved, ref Guid pguidProjectType, string pszMkProject, out IVsProjectFactory ppProjectFactory) {
            ppProjectFactory = null!;
            if (pguidProjectType == Guid.Empty) {
                if (string.IsNullOrEmpty(pszMkProject) || !projectFactories.TryFindProjectType(pszMkProject, out pguidProjectType)) {
                    return HResult.REGDB_E_CLASSNOTREG;
                }
            }
            if (!projectFactories.TryGetFactory(pguidProjectType, out IVsProjectFactory? factory)) {
                return HResult.REGDB_E_CLASSNOTREG;
            }
            ppProjectFactory = factory;
            return HResult.S_OK;
        }

        /// <summary>
        /// Gets the project type of a project, either one of the solution (by unique name or file) or any
        /// project file a factory recognizes.
        /// </summary>
        /// <param name="dwReserved">Reserved.</param>
        /// <param name="pszMkProject">A unique name or a project file.</param>
        /// <param name="pguidProjectType">The project type.</param>
        /// <returns>S_OK, or DISP_E_MEMBERNOTFOUND.</returns>
        public int GetProjectTypeGuid(uint dwReserved, string pszMkProject, out Guid pguidProjectType) {
            SolutionItemNode? node = ProjectNodes.FirstOrDefault(x =>
                (x.ExternalObject is EnvDTE.Project project && string.Equals(project.UniqueName, pszMkProject, StringComparison.OrdinalIgnoreCase))
                || SolutionPaths.AreSame(x.FilePath, pszMkProject));
            if (node is not null) {
                pguidProjectType = node.TypeGuid;
                return HResult.S_OK;
            }
            return projectFactories.TryFindProjectType(pszMkProject, out pguidProjectType) ? HResult.S_OK : HResult.DISP_E_MEMBERNOTFOUND;
        }

        /// <summary>
        /// Gets the project ID of a project of the solution from its project file.
        /// </summary>
        /// <param name="pszProjectFile">The project file.</param>
        /// <returns>The project ID, or <see cref="Guid.Empty"/> if the file is not part of the solution.</returns>
        public Guid GetGuidOfProjectFile(string pszProjectFile) => FindProjectNodeByFile(pszProjectFile)?.ProjectID ?? Guid.Empty;

        /// <summary>
        /// Says whether a new project file can be created at a path: the file must not exist yet, and,
        /// unless a new solution is being created, must not belong to the open solution.
        /// </summary>
        /// <param name="fCreateNewSolution">Non-zero if a new solution will be created.</param>
        /// <param name="pszFullProjectFilePath">The project file to create.</param>
        /// <param name="pfCanCreate">1 if it can be created.</param>
        /// <returns>S_OK, or E_INVALIDARG for an empty path.</returns>
        public int CanCreateNewProjectAtLocation(int fCreateNewSolution, string pszFullProjectFilePath, out int pfCanCreate) {
            pfCanCreate = 0;
            if (string.IsNullOrEmpty(pszFullProjectFilePath)) {
                return HResult.E_INVALIDARG;
            }
            UPath path = SolutionPaths.ToUPath(pszFullProjectFilePath);
            bool inSolution = fCreateNewSolution == 0 && FindProjectNodeByFile(path.ToString()) is not null;
            pfCanCreate = !FileSystem.FileExists(path) && !inSolution ? 1 : 0;
            return HResult.S_OK;
        }

        /// <summary>
        /// Lists the project files of the solution. Call it with <paramref name="cProjects"/> 0 to get the count.
        /// </summary>
        /// <param name="grfGetOpts">__VSGETPROJFILESFLAGS: GPFF_SKIPUNLOADEDPROJECTS leaves out unloaded projects.</param>
        /// <param name="cProjects">The size of <paramref name="rgbstrProjectNames"/>.</param>
        /// <param name="rgbstrProjectNames">Receives the full paths.</param>
        /// <param name="pcProjectsFetched">The number written, or the total when <paramref name="cProjects"/> is 0.</param>
        /// <returns>S_OK</returns>
        public int GetProjectFilesInSolution(uint grfGetOpts, uint cProjects, string[] rgbstrProjectNames, out uint pcProjectsFetched) {
            bool skipUnloaded = (grfGetOpts & (uint)__VSGETPROJFILESFLAGS.GPFF_SKIPUNLOADEDPROJECTS) != 0;
            string[] files = ProjectNodes
                .Where(x => x.FilePath is not null && !x.IsVirtualProject && !(skipUnloaded && x.ProjectUnloadStatus is not null))
                .Select(x => x.FilePath!)
                .ToArray();

            if (cProjects == 0 || rgbstrProjectNames is null) {
                pcProjectsFetched = (uint)files.Length;
                return HResult.S_OK;
            }
            uint count = Math.Min(cProjects, (uint)Math.Min(files.Length, rgbstrProjectNames.Length));
            for (int i = 0; i < count; i++) {
                rgbstrProjectNames[i] = files[i];
            }
            pcProjectsFetched = count;
            return HResult.S_OK;
        }

        /// <summary>
        /// The name of a project as shown to the user. When two projects share a name, the solution folder
        /// path is put in front, so the names tell them apart.
        /// </summary>
        /// <param name="pHierarchy">The project.</param>
        /// <param name="pbstrUniqueName">The name.</param>
        /// <returns>S_OK, or E_INVALIDARG for a project that is not in the solution.</returns>
        public int GetUniqueUINameOfProject(IVsHierarchy pHierarchy, out string pbstrUniqueName) {
            pbstrUniqueName = string.Empty;
            SolutionItemNode? node = FindProjectNode(pHierarchy);
            if (node is null) {
                return HResult.E_INVALIDARG;
            }
            bool shared = ProjectNodes.Count(x => string.Equals(x.Name, node.Name, StringComparison.OrdinalIgnoreCase)) > 1;
            if (!shared) {
                pbstrUniqueName = node.Name;
                return HResult.S_OK;
            }

            List<string> path = new() { node.Name };
            for (VSHierarchyNode? parent = node.Parent; parent is SolutionItemNode folder; parent = parent.Parent) {
                path.Insert(0, folder.Name);
            }
            pbstrUniqueName = path.Count > 1 ? string.Join("\\", path) : node.FilePath is null ? node.Name : GetStoredPath(SolutionPaths.ToUPath(node.FilePath));
            return HResult.S_OK;
        }

        #endregion

        #region New Project and Add Existing Project windows

        /// <summary>
        /// Shows the New Project window; the project is created when the user confirms.
        /// </summary>
        /// <param name="pszExpand">The template tree node to expand, or null.</param>
        /// <param name="pszSelect">The template tree node to select, or null.</param>
        /// <param name="dwReserved">Reserved.</param>
        /// <returns>S_OK; the window is not modal.</returns>
        public int CreateNewProjectViaDlg(string pszExpand, string pszSelect, uint dwReserved) {
            return CreateNewProjectViaDlgEx(null!, null!, pszExpand, pszSelect, null!, 0, null!);
        }

        /// <summary>
        /// Shows the New Project window; the project is created when the user confirms.
        /// </summary>
        /// <param name="pszDlgTitle">The window title, or null.</param>
        /// <param name="pszTemplateDir">The template folder to show first, or null.</param>
        /// <param name="pszExpand">The template tree node to expand, or null.</param>
        /// <param name="pszSelect">The template tree node to select, or null.</param>
        /// <param name="pszHelpTopic">Not used.</param>
        /// <param name="cnpvdeFlags">__VSCREATENEWPROJVIADLGEXFLAGS, passed to the window.</param>
        /// <param name="pBrowse">Not used; the window has its own location browser.</param>
        /// <returns>S_OK; the window is not modal.</returns>
        public int CreateNewProjectViaDlgEx(string pszDlgTitle, string pszTemplateDir, string pszExpand, string pszSelect, string pszHelpTopic, uint cnpvdeFlags, IVsBrowseProjectLocation pBrowse) {
            utilityService.ShowNewProjectDialog(pszDlgTitle, pszTemplateDir, pszExpand, pszSelect, cnpvdeFlags,
                (template, location, name) => AddFromTemplate(template, location, name, false, null));
            return HResult.S_OK;
        }

        /// <summary>
        /// Not available: there are no modal windows, so the chosen file cannot be returned here. Use
        /// <see cref="BrowseForExistingProject(string, string, Guid, Action{string})"/>.
        /// </summary>
        /// <param name="szDialogTitle">The window title.</param>
        /// <param name="szStartupLocation">The folder to start in.</param>
        /// <param name="preferedProjectType">The project type to filter on first.</param>
        /// <param name="pbstrSelected">Always empty.</param>
        /// <returns>E_NOTIMPL</returns>
        public int BrowseForExistingProject(string szDialogTitle, string szStartupLocation, Guid preferedProjectType, out string pbstrSelected) {
            pbstrSelected = string.Empty;
            return HResult.E_NOTIMPL;
        }

        /// <summary>
        /// Shows the window for picking an existing project file.
        /// </summary>
        /// <param name="dialogTitle">The window title, or null.</param>
        /// <param name="startupLocation">The folder to start in, or null for the solution folder.</param>
        /// <param name="preferredProjectType">The project type to filter on first, or <see cref="Guid.Empty"/>.</param>
        /// <param name="onSelected">Called with the chosen project file.</param>
        public void BrowseForExistingProject(string? dialogTitle, string? startupLocation, Guid preferredProjectType, Action<string> onSelected) {
            utilityService.ShowBrowseForProject(dialogTitle, string.IsNullOrEmpty(startupLocation) ? SolutionRootDirectory : startupLocation, preferredProjectType, onSelected);
        }

        #endregion

        #region Templates

        /// <summary>
        /// The project template folder of a project type, from its factory registration.
        /// </summary>
        /// <param name="ProjectType">The project type GUID.</param>
        /// <returns>The folder.</returns>
        /// <exception cref="ArgumentException">The project type has no registered template folder.</exception>
        public string get_TemplatePath(string ProjectType) {
            return GetRegistration(ProjectType).ProjectTemplatesDir
                ?? throw new ArgumentException($"The project type {ProjectType} has no project template folder", nameof(ProjectType));
        }

        /// <summary>
        /// The item template folder of a project type, from its factory registration.
        /// </summary>
        /// <param name="ProjectKind">The project type GUID.</param>
        /// <returns>The folder.</returns>
        /// <exception cref="ArgumentException">The project type has no registered item template folder.</exception>
        public string ProjectItemsTemplatePath(string ProjectKind) {
            return GetRegistration(ProjectKind).ItemTemplatesDir
                ?? throw new ArgumentException($"The project type {ProjectKind} has no item template folder", nameof(ProjectKind));
        }

        ProjectFactoryMetadata GetRegistration(string projectType) {
            if (!Guid.TryParse(projectType, out Guid type) || !projectFactories.TryGetRegistration(type, out ProjectFactoryMetadata? registration)) {
                throw new ArgumentException($"No project factory is registered for {projectType}", nameof(projectType));
            }
            return registration;
        }

        /// <summary>
        /// Finds a project template by file name or display name, among the project types of a language.
        /// </summary>
        /// <param name="TemplateName">The template file name (such as ConsoleApplication.zip) or display name.</param>
        /// <param name="Language">The language, such as CSharp.</param>
        /// <returns>The full path of the template.</returns>
        /// <exception cref="FileNotFoundException">No template matches.</exception>
        public string GetProjectTemplate(string TemplateName, string Language) {
            return FindTemplate(TemplateName, Language, x => x.ProjectTemplatesDir);
        }

        /// <summary>
        /// Finds an item template by file name or display name, among the project types of a language.
        /// </summary>
        /// <param name="TemplateName">The template file name or display name.</param>
        /// <param name="Language">The language, such as CSharp.</param>
        /// <returns>The full path of the template.</returns>
        /// <exception cref="FileNotFoundException">No template matches.</exception>
        public string GetProjectItemTemplate(string TemplateName, string Language) {
            return FindTemplate(TemplateName, Language, x => x.ItemTemplatesDir);
        }

        string FindTemplate(string templateName, string language, Func<ProjectFactoryMetadata, string?> directory) {
            UPath? found = TemplateLocator.Find(FileSystem, GetTemplateDirectories(language, directory), templateName);
            return found?.ToString() ?? throw new FileNotFoundException($"There is no {language} template named '{templateName}'", templateName);
        }

        IEnumerable<UPath> GetTemplateDirectories(string language, Func<ProjectFactoryMetadata, string?> directory) {
            return projectFactories.GetRegistrationsForLanguage(language)
                .Select(directory)
                .Where(x => !string.IsNullOrEmpty(x))
                .Select(x => SolutionPaths.ToUPath(x!))
                .Distinct();
        }

        /// <summary>
        /// The item templates of a language, optionally only those with a given CustomDataSignature.
        /// </summary>
        /// <param name="Language">The language, such as CSharp.</param>
        /// <param name="CustomDataSignature">The signature to match, or empty for all.</param>
        /// <returns>The templates.</returns>
        public EnvDTE90.Templates GetProjectItemTemplates(string Language, string CustomDataSignature) {
            List<EnvDTE90.Template> templates = new();
            foreach (UPath directory in GetTemplateDirectories(Language, x => x.ItemTemplatesDir)) {
                foreach (UPath file in TemplateLocator.EnumerateTemplateFiles(FileSystem, directory)) {
                    if (!TemplateLocator.TryRead(FileSystem, file, out TemplateSummary? template)) {
                        continue;
                    }
                    if (!string.IsNullOrEmpty(CustomDataSignature) && !string.Equals(template.CustomDataSignature, CustomDataSignature, StringComparison.Ordinal)) {
                        continue;
                    }
                    templates.Add(new TemplateInfo(file.ToString(), template));
                }
            }
            return new TemplateCollection(templates);
        }

        #endregion
    }
}
