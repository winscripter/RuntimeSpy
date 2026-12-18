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
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using Zio;
using OLEServiceProvider = Microsoft.VisualStudio.OLE.Interop.IServiceProvider;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   Base class for project factories. It implements the <see cref="IVsProjectFactory"/> protocol:
    ///   opening an existing project file (CPF_OPENFILE), or cloning a template into a new folder first
    ///   (CPF_CLONEFILE), honouring CPF_OVERWRITE, and handing the new project back as an
    ///   <see cref="ObjectHandleTable"/> handle, since there is no COM in the browser.
    /// </para>
    /// <para>
    ///   A subclass implements <see cref="OpenProject(UPath, string, uint)"/>, which returns the project:
    ///   a <see cref="Project"/>, or any object implementing <see cref="IVsHierarchy"/>. Export it with
    ///   <see cref="ExportProjectFactoryAttribute"/> so the solution can find it.
    /// </para>
    /// </summary>
    public abstract class VSProjectFactory : IVsProjectFactory, IVsProjectFactory2, IVsProjectFactory3 {
        static readonly Guid IID_IUnknown = new("00000000-0000-0000-C000-000000000046");

        readonly IFileSystem fileSystem;
        readonly string[] projectFileExtensions;
        OLEServiceProvider? site;

        /// <summary>
        /// Creates the factory.
        /// </summary>
        /// <param name="fileSystem">The file system the projects live in.</param>
        /// <param name="projectFileExtensions">The project file extensions this factory opens, without the dot (for example, csproj).</param>
        /// <exception cref="ArgumentNullException"><paramref name="fileSystem"/> is null.</exception>
        protected VSProjectFactory(IFileSystem fileSystem, params string[] projectFileExtensions) {
            this.fileSystem = Requires.NotNull(fileSystem, nameof(fileSystem));
            this.projectFileExtensions = projectFileExtensions.Select(x => x.TrimStart('.')).ToArray();
        }

        protected IFileSystem FileSystem => fileSystem;

        /// <summary>
        /// The service provider given through <see cref="SetSite(OLEServiceProvider)"/>, or null.
        /// </summary>
        protected OLEServiceProvider? Site => site;

        /// <summary>
        /// Opens a project file.
        /// </summary>
        /// <param name="projectFile">The project file. It exists.</param>
        /// <param name="projectName">The project name.</param>
        /// <param name="createFlags">The __VSCREATEPROJFLAGS the project is created with.</param>
        /// <returns>The project: a <see cref="Project"/>, or an object implementing <see cref="IVsHierarchy"/>.</returns>
        protected abstract object OpenProject(UPath projectFile, string projectName, uint createFlags);

        /// <summary>
        /// <para>
        ///   Creates a project from a template, for CPF_CLONEFILE. The default copies the template file to
        ///   <paramref name="destinationDirectory"/>, named after the project, and returns the copy.
        /// </para>
        /// <para>
        ///   Override it for templates that are more than one file (for example, a .vstemplate whose
        ///   content must be expanded).
        /// </para>
        /// </summary>
        /// <param name="template">The template file.</param>
        /// <param name="destinationDirectory">The folder of the new project.</param>
        /// <param name="projectName">The name of the new project.</param>
        /// <returns>The new project file.</returns>
        protected virtual UPath CloneProject(UPath template, UPath destinationDirectory, string projectName) {
            UPath destination = GetClonedProjectPath(template, destinationDirectory, projectName);
            fileSystem.CreateDirectory(destinationDirectory);
            fileSystem.CopyFile(template, destination, overwrite: true);
            return destination;
        }

        /// <summary>
        /// The path <see cref="CloneProject(UPath, UPath, string)"/> creates. Used to refuse overwriting an
        /// existing project when CPF_OVERWRITE is not given.
        /// </summary>
        /// <param name="template">The template file.</param>
        /// <param name="destinationDirectory">The folder of the new project.</param>
        /// <param name="projectName">The name of the new project.</param>
        /// <returns>The new project file.</returns>
        protected virtual UPath GetClonedProjectPath(UPath template, UPath destinationDirectory, string projectName) {
            string extension = projectFileExtensions.Length > 0 ? "." + projectFileExtensions[0] : template.GetExtensionWithDot() ?? string.Empty;
            return UPath.Combine(destinationDirectory, projectName + extension);
        }

        #region IVsProjectFactory

        public virtual int CanCreateProject(string pszFilename, uint grfCreateFlags, out int pfCanCreate) {
            pfCanCreate = 0;
            if (string.IsNullOrEmpty(pszFilename)) {
                return HResult.E_INVALIDARG;
            }
            UPath path = SolutionPaths.ToUPath(pszFilename);
            bool cloning = (grfCreateFlags & (uint)__VSCREATEPROJFLAGS.CPF_CLONEFILE) != 0;
            if (!cloning && projectFileExtensions.Length > 0) {
                string extension = path.GetExtensionWithDot()?.TrimStart('.') ?? string.Empty;
                if (!projectFileExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase)) {
                    return HResult.S_OK;
                }
            }
            pfCanCreate = fileSystem.FileExists(path) ? 1 : 0;
            return HResult.S_OK;
        }

        /// <summary>
        /// Opens or clones a project.
        /// </summary>
        /// <param name="pszFilename">The project file (CPF_OPENFILE) or the template (CPF_CLONEFILE).</param>
        /// <param name="pszLocation">The folder of the new project, for CPF_CLONEFILE.</param>
        /// <param name="pszName">The project name; when empty, the file name is used.</param>
        /// <param name="grfCreateFlags">__VSCREATEPROJFLAGS.</param>
        /// <param name="iidProject">The interface wanted for the project.</param>
        /// <param name="ppvProject">An <see cref="ObjectHandleTable"/> handle to the project.</param>
        /// <param name="pfCanceled">Always 0; there are no prompts.</param>
        /// <returns>S_OK, E_INVALIDARG, E_NOINTERFACE, a file-not-found or file-exists HRESULT, or the failure of <see cref="OpenProject(UPath, string, uint)"/>.</returns>
        public int CreateProject(string pszFilename, string pszLocation, string pszName, uint grfCreateFlags, ref Guid iidProject, out nint ppvProject, out int pfCanceled) {
            ppvProject = 0;
            pfCanceled = 0;
            if (string.IsNullOrEmpty(pszFilename)) {
                return HResult.E_INVALIDARG;
            }

            try {
                UPath file = SolutionPaths.ToUPath(pszFilename);
                if (!fileSystem.FileExists(file)) {
                    return HResult.HRESULT_FILE_NOT_FOUND;
                }

                string name;
                if ((grfCreateFlags & (uint)__VSCREATEPROJFLAGS.CPF_CLONEFILE) != 0) {
                    if (string.IsNullOrEmpty(pszLocation)) {
                        return HResult.E_INVALIDARG;
                    }
                    name = string.IsNullOrEmpty(pszName) ? file.GetNameWithoutExtension()! : pszName;
                    UPath location = SolutionPaths.ToUPath(pszLocation);
                    if ((grfCreateFlags & (uint)__VSCREATEPROJFLAGS.CPF_OVERWRITE) == 0
                        && fileSystem.FileExists(GetClonedProjectPath(file, location, name))) {
                        return HResult.HRESULT_FILE_EXISTS;
                    }
                    file = CloneProject(file, location, name);
                } else if ((grfCreateFlags & (uint)__VSCREATEPROJFLAGS.CPF_OPENFILE) != 0) {
                    name = string.IsNullOrEmpty(pszName) ? file.GetNameWithoutExtension()! : pszName;
                } else {
                    return HResult.E_INVALIDARG;
                }

                object project = OpenProject(file, name, grfCreateFlags);
                object? result = QueryInterface(project, iidProject);
                if (result is null) {
                    return HResult.E_NOINTERFACE;
                }
                ppvProject = ObjectHandleTable.GetHandle(result);
                return HResult.S_OK;
            } catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException) {
                return ex.HResult < 0 ? ex.HResult : HResult.E_FAIL;
            }
        }

        public virtual int SetSite(OLEServiceProvider psp) {
            site = psp;
            return HResult.S_OK;
        }

        public virtual int Close() {
            site = null;
            return HResult.S_OK;
        }

        #endregion

        #region IVsProjectFactory2 and IVsProjectFactory3

        /// <summary>
        /// Projects are always opened synchronously.
        /// </summary>
        /// <param name="pType">AOPT_SYNCHRONOUS.</param>
        /// <returns>S_OK</returns>
        public int GetAsynchOpenProjectType(out uint pType) {
            pType = (uint)__VSASYNCHOPENPROJECTTYPE.AOPT_SYNCHRONOUS;
            return HResult.S_OK;
        }

        /// <summary>
        /// Suggests the solution name for a project opened on its own: the project file name.
        /// </summary>
        /// <param name="projectMoniker">The project file.</param>
        /// <param name="preferredSolutionBaseName">The file name without extension.</param>
        /// <returns>True unless the moniker is empty.</returns>
        public virtual bool TryGetPreferredSolutionBaseName(string projectMoniker, [NotNullWhen(true)] out string? preferredSolutionBaseName) {
            return TryGetProjectName(projectMoniker, out preferredSolutionBaseName);
        }

        /// <summary>
        /// Gets the project name from the project file name.
        /// </summary>
        /// <param name="projectMoniker">The project file.</param>
        /// <param name="projectName">The file name without extension.</param>
        /// <returns>True unless the moniker is empty.</returns>
        public virtual bool TryGetProjectName(string projectMoniker, [NotNullWhen(true)] out string? projectName) {
            projectName = null;
            if (string.IsNullOrEmpty(projectMoniker)) {
                return false;
            }
            projectName = SolutionPaths.ToUPath(projectMoniker).GetNameWithoutExtension();
            return !string.IsNullOrEmpty(projectName);
        }

        #endregion

        static object? QueryInterface(object project, Guid iid) {
            if (Implements(project, iid)) {
                return project;
            }
            if (project is Project concrete && concrete.Hierarchy is { } hierarchy && Implements(hierarchy, iid)) {
                return hierarchy;
            }
            return null;
        }

        static bool Implements(object obj, Guid iid) {
            return iid == IID_IUnknown || obj.GetType().GetInterfaces().Any(x => x.GUID == iid);
        }
    }
}
