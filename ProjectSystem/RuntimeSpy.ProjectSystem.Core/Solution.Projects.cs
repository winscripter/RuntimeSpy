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
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    // Projects, solution folders and solution items.
    //
    // Each project has its own hierarchy, made by the IVsProjectFactory of its project type. The solution
    // hierarchy has one SolutionItemNode per project, whose NestedHierarchy is that project hierarchy and
    // whose ExternalObject is the EnvDTE.Project. An unloaded project keeps its node; its nested hierarchy
    // is then a small stub hierarchy, as in Visual Studio.
    partial class Solution {
        static readonly Guid IID_IUnknown = new("00000000-0000-0000-C000-000000000046");

        #region Lookup

        /// <summary>
        /// Every project node, loaded or not, virtual projects included, depth first.
        /// </summary>
        public IEnumerable<SolutionItemNode> ProjectNodes => vsHierarchy.Items.OfType<SolutionItemNode>().Where(x => x.IsProject);

        /// <summary>
        /// Finds the node of a project from its hierarchy, its IVsProject or its automation object.
        /// </summary>
        /// <param name="project">An IVsHierarchy, IVsProject, EnvDTE.Project or <see cref="Project"/>.</param>
        /// <returns>The node, or null.</returns>
        public SolutionItemNode? FindProjectNode(object? project) {
            if (project is null) {
                return null;
            }
            IVsHierarchy? ownHierarchy = (project as Project)?.Hierarchy;
            return ProjectNodes.FirstOrDefault(x =>
                x.NestedHierarchy == project
                || x.ExternalObject == project
                || (ownHierarchy is not null && x.NestedHierarchy == ownHierarchy));
        }

        /// <summary>
        /// Finds the node of a project from its project ID.
        /// </summary>
        /// <param name="projectID">The VSHPROPID_ProjectIDGuid of the project.</param>
        /// <returns>The node, or null.</returns>
        public SolutionItemNode? FindProjectNode(Guid projectID) {
            return projectID == Guid.Empty ? null : ProjectNodes.FirstOrDefault(x => x.ProjectID == projectID);
        }

        /// <summary>
        /// Finds the node of a project from the path of its project file.
        /// </summary>
        /// <param name="projectFile">The full path of the project file.</param>
        /// <returns>The node, or null.</returns>
        public SolutionItemNode? FindProjectNodeByFile(string projectFile) {
            return ProjectNodes.FirstOrDefault(x => SolutionPaths.AreSame(x.FilePath, projectFile));
        }

        /// <summary>
        /// The parent a project or folder goes under: the solution node, or a solution folder.
        /// </summary>
        VSHierarchyNode ResolveParent(IVsHierarchy? parent) {
            if (parent is null || parent == (IVsHierarchy)vsHierarchy) {
                return vsHierarchy.Root;
            }
            SolutionItemNode? node = vsHierarchy.Items.OfType<SolutionItemNode>().FirstOrDefault(x => x.NestedHierarchy == parent);
            return node is { IsFolder: true } ? node : vsHierarchy.Root;
        }

        internal SolutionFolderItem GetParentProjectItem(SolutionItemNode node) => node.ParentProjectItem ??= new SolutionFolderItem(this, node);

        string GetStoredPath(UPath fullPath) => SolutionPaths.MakeRelative(SolutionDirectoryPath, fullPath);

        #endregion

        #region Loading

        /// <summary>
        /// Calls a project factory, catching the exceptions it throws.
        /// </summary>
        static int InvokeFactory(IVsProjectFactory factory, string moniker, string location, string name, uint flags, out object? project) {
            project = null;
            Guid iid = IID_IUnknown;
            int hr;
            nint handle;
            int canceled;
            try {
                hr = factory.CreateProject(moniker, location, name, flags, ref iid, out handle, out canceled);
            } catch (Exception ex) {
                return ex.HResult < 0 ? ex.HResult : HResult.E_FAIL;
            }
            if (canceled != 0) {
                return HResult.OLE_E_PROMPTSAVECANCELLED;
            }
            if (hr < 0) {
                return hr;
            }
            project = ObjectHandleTable.GetObject(handle);
            return project is null ? HResult.E_FAIL : HResult.S_OK;
        }

        /// <summary>
        /// <para>
        ///   Loads the project of a node through the factory of its project type. On failure the node stays
        ///   in the solution, unloaded.
        /// </para>
        /// <para>
        ///   When no factory is registered for the type written in the solution file, the type is worked out
        ///   from the project file instead. Solution files often name an older type for the same kind of
        ///   project (for example the legacy C# GUID for an SDK-style .csproj, which is also what the .slnx
        ///   reader assumes for .csproj files).
        /// </para>
        /// </summary>
        int LoadProject(SolutionItemNode node, bool added) {
            string? path = node.FilePath;
            if (path is null || !FileSystem.FileExists(SolutionPaths.ToUPath(path))) {
                SetUnloaded(node, _VSProjectUnloadStatus.UNLOADSTATUS_StorageNotAvailable);
                return HResult.HRESULT_FILE_NOT_FOUND;
            }
            if (!projectFactories.TryGetRegistration(node.TypeGuid, out _) && projectFactories.TryFindProjectType(path, out Guid foundType)) {
                node.TypeGuid = foundType;
            }
            if (!projectFactories.TryGetFactory(node.TypeGuid, out IVsProjectFactory? factory)) {
                SetUnloaded(node, _VSProjectUnloadStatus.UNLOADSTATUS_StorageNotLoadable);
                return HResult.REGDB_E_CLASSNOTREG;
            }

            uint flags = (uint)(__VSCREATEPROJFLAGS.CPF_OPENFILE | __VSCREATEPROJFLAGS.CPF_SILENT);
            int hr = InvokeFactory(factory, path, SolutionPaths.ToUPath(path).GetDirectory().ToString(), node.Name, flags, out object? project);
            if (hr < 0 || project is null) {
                SetUnloaded(node, _VSProjectUnloadStatus.UNLOADSTATUS_StorageNotLoadable);
                return hr < 0 ? hr : HResult.E_FAIL;
            }
            AttachProject(node, project);
            RaiseAfterOpenProject(node.NestedHierarchy!, added);
            return HResult.S_OK;
        }

        /// <summary>
        /// Nests a project made by a factory (a <see cref="Project"/> or an IVsHierarchy) under its node.
        /// </summary>
        /// <exception cref="InvalidOperationException">The object is neither a <see cref="Project"/> with a hierarchy nor an IVsHierarchy.</exception>
        void AttachProject(SolutionItemNode node, object project) {
            IVsHierarchy hierarchy = project as IVsHierarchy
                ?? (project as Project)?.Hierarchy
                ?? throw new InvalidOperationException("A project factory must return an IVsHierarchy, or a Project that belongs to a VSHierarchy");

            object? automationObject = project as EnvDTE.Project;
            if (automationObject is null && hierarchy.GetProperty(VSItemID.Root, (int)__VSHPROPID.VSHPROPID_ExtObject, out object extObject) >= 0) {
                automationObject = extObject;
            }

            if (node.ProjectID == Guid.Empty) {
                node.ProjectID = Guid.NewGuid();
            }
            Guid projectID = node.ProjectID;
            hierarchy.SetGuidProperty(VSItemID.Root, (int)__VSHPROPID.VSHPROPID_ProjectIDGuid, ref projectID);
            hierarchy.SetProperty(VSItemID.Root, (int)__VSHPROPID.VSHPROPID_ParentHierarchy, vsHierarchy);
            hierarchy.SetProperty(VSItemID.Root, (int)__VSHPROPID.VSHPROPID_ParentHierarchyItemid, unchecked((int)node.ItemID));

            node.ProjectUnloadStatus = null;
            node.NestedItemID = VSItemID.Root;
            node.NestedHierarchy = hierarchy;
            node.ExternalObject = automationObject;
            (automationObject as Project ?? project as Project)?.AttachToSolution(this, node);
        }

        /// <summary>
        /// Marks a project as unloaded and nests a stub hierarchy under its node, so IVsSolution can still
        /// hand out a hierarchy for it.
        /// </summary>
        void SetUnloaded(SolutionItemNode node, _VSProjectUnloadStatus status) {
            if (node.ProjectID == Guid.Empty) {
                node.ProjectID = Guid.NewGuid();
            }
            VSHierarchy stub = new(node.Name);
            stub.Root.TypeGuid = node.TypeGuid;
            stub.Root.ProjectUnloadStatus = status;
            stub.Root.SetProperty((int)__VSHPROPID.VSHPROPID_ProjectIDGuid, node.ProjectID);

            node.ExternalObject = null;
            node.NestedHierarchy = stub;
            node.ProjectUnloadStatus = status;
        }

        /// <summary>
        /// Unloads a loaded project. Unsaved changes of the project are saved first: there are no
        /// prompts to ask whether to keep them.
        /// </summary>
        int UnloadProjectNode(SolutionItemNode node, _VSProjectUnloadStatus status) {
            if (node.ProjectUnloadStatus is not null) {
                node.ProjectUnloadStatus = status;
                return HResult.S_OK;
            }
            IVsHierarchy real = node.NestedHierarchy!;
            if (!QueryUnloadProject(real)) {
                return HResult.OLE_E_PROMPTSAVECANCELLED;
            }
            if (node.ExternalObject is EnvDTE.Project project && project.IsDirty) {
                project.Save();
            }
            SetUnloaded(node, status);
            RaiseBeforeUnloadProject(real, node.NestedHierarchy!);
            real.Close();
            return HResult.S_OK;
        }

        /// <summary>
        /// Reloads a project: unloads it if it is loaded, then loads it again.
        /// </summary>
        int ReloadProjectNode(SolutionItemNode node) {
            if (node.IsVirtualProject) {
                return HResult.E_INVALIDARG;
            }
            if (node.ProjectUnloadStatus is null) {
                int hrUnload = UnloadProjectNode(node, _VSProjectUnloadStatus.UNLOADSTATUS_UnloadedByUser);
                if (hrUnload < 0) {
                    return hrUnload;
                }
            }
            IVsHierarchy stub = node.NestedHierarchy!;
            int hr = LoadProject(node, added: false);
            if (hr >= 0) {
                RaiseAfterLoadProject(stub, node.NestedHierarchy!);
            }
            return hr;
        }

        public int ReloadProject(ref Guid guidProjectID) {
            SolutionItemNode? node = FindProjectNode(guidProjectID);
            return node is null ? HResult.E_INVALIDARG : ReloadProjectNode(node);
        }

        public int UnloadProject(ref Guid guidProjectID, uint dwUnloadStatus) {
            SolutionItemNode? node = FindProjectNode(guidProjectID);
            return node is null ? HResult.E_INVALIDARG : UnloadProjectNode(node, (_VSProjectUnloadStatus)dwUnloadStatus);
        }

        /// <summary>
        /// Loads the given projects if they were left unloaded with UNLOADSTATUS_LoadPendingIfNeeded.
        /// Projects the user unloaded, or that failed to load, stay unloaded.
        /// </summary>
        /// <param name="cProjects">The number of projects.</param>
        /// <param name="guidProjects">The project IDs.</param>
        /// <param name="grfFlags">__VSBSLFLAGS; not used.</param>
        /// <returns>S_OK if all are loaded afterwards, S_FALSE if some are not, E_INVALIDARG for an unknown ID.</returns>
        public int EnsureProjectsAreLoaded(uint cProjects, Guid[] guidProjects, uint grfFlags) {
            bool allLoaded = true;
            for (int i = 0; i < cProjects && i < guidProjects.Length; i++) {
                SolutionItemNode? node = FindProjectNode(guidProjects[i]);
                if (node is null) {
                    return HResult.E_INVALIDARG;
                }
                if (node.ProjectUnloadStatus == _VSProjectUnloadStatus.UNLOADSTATUS_LoadPendingIfNeeded) {
                    ReloadProjectNode(node);
                }
                allLoaded &= node.ProjectUnloadStatus is null;
            }
            return allLoaded ? HResult.S_OK : HResult.S_FALSE;
        }

        public int EnsureProjectIsLoaded(ref Guid guidProject, uint grfFlags) {
            return EnsureProjectsAreLoaded(1, new[] { guidProject }, grfFlags);
        }

        /// <summary>
        /// Tries to reload faulted projects.
        /// </summary>
        /// <param name="cHierarchies">The number of hierarchies.</param>
        /// <param name="rgHierarchies">The faulted projects.</param>
        /// <param name="pProjectFaultResolutionContext">Not used.</param>
        /// <param name="pcResolved">The number of projects that reloaded without faults.</param>
        /// <param name="pcFailed">The number that did not.</param>
        public void ResolveFaultedProjects(uint cHierarchies, IVsHierarchy[] rgHierarchies, IVsPropertyBag pProjectFaultResolutionContext, out uint pcResolved, out uint pcFailed) {
            pcResolved = 0;
            pcFailed = 0;
            for (int i = 0; i < cHierarchies && i < rgHierarchies.Length; i++) {
                SolutionItemNode? node = FindProjectNode(rgHierarchies[i]);
                if (node is null || !node.IsFaulted) {
                    continue;
                }
                if (ReloadProjectNode(node) >= 0) {
                    node.IsFaulted = false;
                    pcResolved++;
                } else {
                    pcFailed++;
                }
            }
        }

        #endregion

        #region Adding projects

        /// <summary>
        /// Adds a project the factory just made (opened or cloned) to the solution file and the hierarchy.
        /// </summary>
        SolutionItemNode RegisterProject(VSHierarchyNode parent, object project, string projectFile, Guid projectType, bool hidden) {
            SolutionModel solutionModel = EnsureModel();
            UPath path = SolutionPaths.ToUPath(projectFile);
            SolutionFolderModel? folder = (parent as SolutionItemNode)?.Model as SolutionFolderModel;
            SolutionProjectModel projectModel = solutionModel.AddProject(GetStoredPath(path), projectType.ToString("B").ToUpperInvariant(), folder);

            SolutionItemNode node = new(this, SolutionItemKind.Project, path.GetNameWithoutExtension()!) {
                Model = projectModel,
                FilePath = path.ToString(),
                TypeGuid = projectType,
                IsHidden = hidden,
            };
            node.ProjectID = projectModel.Id;
            vsHierarchy.AddItem(parent, node);
            AttachProject(node, project);
            IsDirty = true;
            RaiseAfterOpenProject(node.NestedHierarchy!, added: true);
            return node;
        }

        /// <summary>
        /// Gets the path of the project file of a project made by a factory.
        /// </summary>
        static string? GetProjectFile(object project) {
            if (project is IVsProject vsProject && vsProject.GetMkDocument(VSItemID.Root, out string document) >= 0 && !string.IsNullOrEmpty(document)) {
                return document;
            }
            if (project is EnvDTE.Project dteProject && !string.IsNullOrEmpty(dteProject.FullName)) {
                return dteProject.FullName;
            }
            return null;
        }

        /// <summary>
        /// Creates or opens a project through its factory and adds it to the solution.
        /// </summary>
        int CreateProjectCore(Guid projectType, string moniker, string location, string name, uint flags, VSHierarchyNode parent, out SolutionItemNode? node) {
            node = null;
            if (string.IsNullOrEmpty(moniker)) {
                return HResult.E_INVALIDARG;
            }
            if (projectType == Guid.Empty && !projectFactories.TryFindProjectType(moniker, out projectType)) {
                return HResult.REGDB_E_CLASSNOTREG;
            }
            if (!projectFactories.TryGetFactory(projectType, out IVsProjectFactory? factory)) {
                return HResult.REGDB_E_CLASSNOTREG;
            }
            if ((flags & (uint)__VSCREATEPROJFLAGS.CPF_OPENFILE) != 0 && FindProjectNodeByFile(moniker) is not null) {
                return HResult.E_INVALIDARG;
            }

            EnsureSolutionOpen();
            int hr = InvokeFactory(factory, moniker, location, name, flags, out object? project);
            if (hr < 0) {
                return hr;
            }
            string? projectFile = GetProjectFile(project!) ?? ((flags & (uint)__VSCREATEPROJFLAGS.CPF_OPENFILE) != 0 ? moniker : null);
            if (projectFile is null) {
                return HResult.E_FAIL;
            }
            bool hidden = (flags & (uint)__VSCREATEPROJFLAGS.CPF_NOTINSLNEXPLR) != 0;
            node = RegisterProject(parent, project!, projectFile, projectType, hidden);
            return HResult.S_OK;
        }

        /// <summary>
        /// Creates or opens a project and adds it to the solution.
        /// </summary>
        /// <param name="rguidProjectType">The project type, or <see cref="Guid.Empty"/> to work it out from the file.</param>
        /// <param name="lpszMoniker">The project file (CPF_OPENFILE) or the template (CPF_CLONEFILE).</param>
        /// <param name="lpszLocation">The folder of the new project, for CPF_CLONEFILE.</param>
        /// <param name="lpszName">The project name.</param>
        /// <param name="grfCreateFlags">__VSCREATEPROJFLAGS. With CPF_NOTINSLNEXPLR the project is hidden in Solution Explorer.</param>
        /// <param name="iidProject">The interface wanted for the project.</param>
        /// <param name="ppProject">An <see cref="ObjectHandleTable"/> handle to the project.</param>
        /// <returns>S_OK, or the failure.</returns>
        public int CreateProject(ref Guid rguidProjectType, string lpszMoniker, string lpszLocation, string lpszName, uint grfCreateFlags, ref Guid iidProject, out nint ppProject) {
            ppProject = 0;
            int hr = CreateProjectCore(rguidProjectType, lpszMoniker, lpszLocation, lpszName, grfCreateFlags, vsHierarchy.Root, out SolutionItemNode? node);
            if (hr < 0) {
                return hr;
            }
            object? result = Implements(node!.NestedHierarchy!, iidProject) ? node.NestedHierarchy
                : node.ExternalObject is { } ext && Implements(ext, iidProject) ? ext
                : null;
            if (result is null) {
                return HResult.E_NOINTERFACE;
            }
            ppProject = ObjectHandleTable.GetHandle(result);
            return HResult.S_OK;
        }

        static bool Implements(object obj, Guid iid) => iid == IID_IUnknown || obj.GetType().GetInterfaces().Any(x => x.GUID == iid);

        public int AddExistingProject(string szFullPath, IVsHierarchy pParent, out IVsHierarchy ppNewProj) {
            ppNewProj = null!;
            int hr = CreateProjectCore(Guid.Empty, szFullPath, string.Empty, string.Empty, (uint)(__VSCREATEPROJFLAGS.CPF_OPENFILE | __VSCREATEPROJFLAGS.CPF_SILENT), ResolveParent(pParent), out SolutionItemNode? node);
            if (hr >= 0) {
                ppNewProj = node!.NestedHierarchy!;
            }
            return hr;
        }

        /// <summary>
        /// <para>
        ///   Creates a project from a template and adds it to the solution. The factory of the template's
        ///   project type clones the template (CPF_CLONEFILE).
        /// </para>
        /// <para>
        ///   <paramref name="rgCustomParams"/> and <paramref name="szTargetFramework"/> are not passed on yet:
        ///   template parameters are the job of the template wizard, which is not part of this pass.
        /// </para>
        /// </summary>
        /// <param name="szTemplatePath">The template file.</param>
        /// <param name="rgCustomParams">Template parameters; not used yet.</param>
        /// <param name="szTargetFramework">The target framework; not used yet.</param>
        /// <param name="szDestinationFolder">The folder of the new project.</param>
        /// <param name="szProjectName">The project name.</param>
        /// <param name="pParent">The solution folder to add to, or null for the solution node.</param>
        /// <param name="ppNewProj">The hierarchy of the new project.</param>
        /// <returns>S_OK, or the failure.</returns>
        public int AddNewProjectFromTemplate(string szTemplatePath, Array rgCustomParams, string szTargetFramework, string szDestinationFolder, string szProjectName, IVsHierarchy pParent, out IVsHierarchy ppNewProj) {
            ppNewProj = null!;
            Guid projectType = FindTemplateProjectType(szTemplatePath);
            uint flags = (uint)(__VSCREATEPROJFLAGS.CPF_CLONEFILE | __VSCREATEPROJFLAGS.CPF_SILENT);
            int hr = CreateProjectCore(projectType, szTemplatePath, szDestinationFolder, szProjectName, flags, ResolveParent(pParent), out SolutionItemNode? node);
            if (hr >= 0) {
                ppNewProj = node!.NestedHierarchy!;
            }
            return hr;
        }

        /// <summary>
        /// The project type of a template: from the language of a .vstemplate, otherwise from the file itself.
        /// </summary>
        Guid FindTemplateProjectType(string templatePath) {
            UPath path = SolutionPaths.ToUPath(templatePath);
            if (TemplateLocator.TryRead(FileSystem, path, out TemplateSummary? template) && template.ProjectType is { } language) {
                ProjectFactoryMetadata? registration = projectFactories.GetRegistrationsForLanguage(language).FirstOrDefault();
                if (registration is not null) {
                    return registration.ProjectType;
                }
            }
            return projectFactories.TryFindProjectType(templatePath, out Guid projectType) ? projectType : Guid.Empty;
        }

        /// <summary>
        /// Adds an existing project. With <paramref name="Exclusive"/>, the open solution is closed first and
        /// a new one is created next to the project.
        /// </summary>
        /// <param name="FileName">The project file.</param>
        /// <param name="Exclusive">Whether to start a new solution.</param>
        /// <returns>The project, or null if its factory gave it no EnvDTE.Project automation object.</returns>
        /// <exception cref="InvalidOperationException">The project is already part of the solution.</exception>
        public EnvDTE.Project AddFromFile(string FileName, bool Exclusive = false) => AddFromFile(FileName, Exclusive, null);

        internal EnvDTE.Project AddFromFile(string fileName, bool exclusive, SolutionItemNode? folder) {
            UPath path = SolutionPaths.ToUPath(fileName);
            if (!exclusive && IsOpen && FindProjectNodeByFile(path.ToString()) is not null) {
                throw new InvalidOperationException($"The project '{path}' is already part of the solution");
            }
            if (exclusive) {
                StartNewSolution(path.GetDirectory(), path.GetNameWithoutExtension()!);
            }
            uint flags = (uint)(__VSCREATEPROJFLAGS.CPF_OPENFILE | __VSCREATEPROJFLAGS.CPF_SILENT);
            Marshal.ThrowExceptionForHR(CreateProjectCore(Guid.Empty, path.ToString(), string.Empty, string.Empty, flags, folder ?? vsHierarchy.Root, out SolutionItemNode? node));
            return GetAutomationObject(node!);
        }

        /// <summary>
        /// Creates a project from a template. With <paramref name="Exclusive"/>, the open solution is closed
        /// first and a new one is created in <paramref name="Destination"/>.
        /// </summary>
        /// <param name="FileName">The template file.</param>
        /// <param name="Destination">The folder of the new project.</param>
        /// <param name="ProjectName">The project name.</param>
        /// <param name="Exclusive">Whether to start a new solution.</param>
        /// <returns>The project, or null if its factory gave it no EnvDTE.Project automation object.</returns>
        public EnvDTE.Project AddFromTemplate(string FileName, string Destination, string ProjectName, bool Exclusive = false) => AddFromTemplate(FileName, Destination, ProjectName, Exclusive, null);

        internal EnvDTE.Project AddFromTemplate(string fileName, string destination, string projectName, bool exclusive, SolutionItemNode? folder) {
            if (exclusive) {
                StartNewSolution(SolutionPaths.ToUPath(destination), projectName);
            }
            Guid projectType = FindTemplateProjectType(fileName);
            uint flags = (uint)(__VSCREATEPROJFLAGS.CPF_CLONEFILE | __VSCREATEPROJFLAGS.CPF_SILENT);
            Marshal.ThrowExceptionForHR(CreateProjectCore(projectType, fileName, destination, projectName, flags, folder ?? vsHierarchy.Root, out SolutionItemNode? node));
            return GetAutomationObject(node!);
        }

        /// <summary>
        /// Like <see cref="AddFromTemplate(string, string, string, bool)"/>, naming the new solution.
        /// </summary>
        /// <param name="FileName">The template file.</param>
        /// <param name="Destination">The folder of the new project.</param>
        /// <param name="ProjectName">The project name.</param>
        /// <param name="SolutionName">The name of the new solution, when <paramref name="Exclusive"/> is true.</param>
        /// <param name="Exclusive">Whether to start a new solution.</param>
        /// <param name="Options">Not used.</param>
        /// <returns>The project, or null if its factory gave it no EnvDTE.Project automation object.</returns>
        public EnvDTE.Project AddFromTemplateEx(string FileName, string Destination, string ProjectName, string SolutionName, bool Exclusive = true, uint Options = 0) {
            if (Exclusive) {
                StartNewSolution(SolutionPaths.ToUPath(Destination), string.IsNullOrEmpty(SolutionName) ? ProjectName : SolutionName);
            }
            return AddFromTemplate(FileName, Destination, ProjectName, false, null);
        }

        void StartNewSolution(UPath directory, string name) {
            Marshal.ThrowExceptionForHR(CreateSolution(directory.ToString(), name, (uint)__VSCREATESOLUTIONFLAGS.CSF_OVERWRITE));
        }

        /// <summary>
        /// The automation object of a project. A project whose factory gives it none is still part of the
        /// solution; the EnvDTE methods return null for it, as Visual Studio does.
        /// </summary>
        static EnvDTE.Project GetAutomationObject(SolutionItemNode node) => (node.ExternalObject as EnvDTE.Project)!;

        #endregion

        #region Removing

        /// <summary>
        /// Removes a project, folder or solution item from the solution.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <param name="deleteOperation">A __VSDELETEITEMOPERATION value. DELITEMOP_DeleteFromStorage also deletes the file of a solution item.</param>
        /// <exception cref="InvalidOperationException">The operation is not allowed, or a listener cancelled it.</exception>
        public void RemoveNode(SolutionItemNode node, uint deleteOperation = (uint)__VSDELETEITEMOPERATION.DELITEMOP_RemoveFromProject) {
            if (!node.CanDelete(deleteOperation)) {
                throw new InvalidOperationException($"'{node.Name}' cannot be removed this way");
            }
            if (!BeforeRemoveNode(node, deleteOperation)) {
                throw new InvalidOperationException($"Removing '{node.Name}' was cancelled");
            }
            vsHierarchy.RemoveItem(node);
        }

        public void Remove(EnvDTE.Project proj) {
            SolutionItemNode node = FindProjectNode(proj)
                ?? vsHierarchy.Items.OfType<SolutionItemNode>().FirstOrDefault(x => x.ExternalObject == proj)
                ?? throw new ArgumentException("The project is not part of this solution", nameof(proj));
            RemoveNode(node);
        }

        /// <summary>
        /// <para>
        ///   Called before a project, folder or solution item is removed from the solution, whether through
        ///   <see cref="RemoveNode(SolutionItemNode, uint)"/> or the delete handler of the hierarchy. For a
        ///   folder it is called for everything inside first. Return false to keep the item.
        /// </para>
        /// </summary>
        /// <param name="node">The node about to be removed.</param>
        /// <param name="deleteOperation">A __VSDELETEITEMOPERATION value.</param>
        /// <returns>True to go ahead.</returns>
        protected virtual bool OnRemovingItem(SolutionItemNode node, uint deleteOperation) => true;

        /// <summary>
        /// Asks everyone involved, then updates the solution file and closes the projects. The caller
        /// removes the node from the hierarchy afterwards.
        /// </summary>
        internal bool BeforeRemoveNode(SolutionItemNode node, uint deleteOperation) {
            if (!CanRemove(node)) {
                return false;
            }
            CommitRemove(node, deleteOperation);
            return true;

            bool CanRemove(SolutionItemNode current) {
                foreach (SolutionItemNode child in current.Children.OfType<SolutionItemNode>()) {
                    if (!CanRemove(child)) {
                        return false;
                    }
                }
                if (!OnRemovingItem(current, deleteOperation)) {
                    return false;
                }
                return !current.IsProject || current.NestedHierarchy is null || QueryCloseProject(current.NestedHierarchy, removing: true);
            }
        }

        void CommitRemove(SolutionItemNode node, uint deleteOperation) {
            foreach (SolutionItemNode child in node.Children.OfType<SolutionItemNode>().ToArray()) {
                // Inside a folder, only the solution items themselves follow a delete-from-storage.
                CommitRemove(child, child.IsFile ? deleteOperation : (uint)__VSDELETEITEMOPERATION.DELITEMOP_RemoveFromProject);
            }

            switch (node.Kind) {
                case SolutionItemKind.Project:
                    if (node.NestedHierarchy is { } hierarchy) {
                        RaiseBeforeCloseProject(hierarchy, removed: true);
                        hierarchy.Close();
                    }
                    if (node.Model is SolutionProjectModel project) {
                        model?.RemoveProject(project);
                    }
                    break;

                case SolutionItemKind.Folder:
                    node.NestedHierarchy?.Close();
                    if (node.Model is SolutionFolderModel folder) {
                        model?.RemoveFolder(folder);
                    }
                    break;

                case SolutionItemKind.File:
                    if (node.Parent is SolutionItemNode { Model: SolutionFolderModel parentFolder } && node.ModelFilePath is not null) {
                        parentFolder.RemoveFile(node.ModelFilePath);
                    }
                    if (deleteOperation == (uint)__VSDELETEITEMOPERATION.DELITEMOP_DeleteFromStorage && node.FilePath is not null) {
                        UPath path = SolutionPaths.ToUPath(node.FilePath);
                        if (FileSystem.FileExists(path)) {
                            FileSystem.DeleteFile(path);
                        }
                    }
                    break;
            }

            if (!node.IsVirtualProject) {
                IsDirty = true;
            }
        }

        #endregion

        #region Solution folders and solution items

        /// <summary>
        /// Adds a solution folder.
        /// </summary>
        /// <param name="Name">The folder name.</param>
        /// <returns>The folder, as an EnvDTE.Project whose Object is an EnvDTE80.SolutionFolder.</returns>
        public EnvDTE.Project AddSolutionFolder(string Name) => AddSolutionFolder(null, Name);

        internal EnvDTE.Project AddSolutionFolder(SolutionItemNode? parent, string name) {
            if (string.IsNullOrWhiteSpace(name)) {
                throw new ArgumentException("The folder name is empty", nameof(name));
            }
            EnsureSolutionOpen();
            string parentPath = parent?.Model is SolutionFolderModel parentFolder ? parentFolder.Path : "/";
            SolutionFolderModel folder = EnsureModel().AddFolder(parentPath + name + "/");
            SolutionItemNode node = CreateFolderNode(folder);
            vsHierarchy.AddItem(parent ?? vsHierarchy.Root, node);
            IsDirty = true;
            return (EnvDTE.Project)node.ExternalObject!;
        }

        internal void RenameFolder(SolutionItemNode node, string newName) {
            if (string.IsNullOrWhiteSpace(newName)) {
                throw new ArgumentException("The folder name is empty", nameof(newName));
            }
            if (node.Model is SolutionFolderModel folder) {
                if (folder.Name != newName && string.Equals(folder.Name, newName, StringComparison.OrdinalIgnoreCase)) {
                    // The model ignores case, so it takes a change of casing for a duplicate of the folder itself.
                    folder.Name = newName + Guid.NewGuid().ToString("N");
                }
                folder.Name = newName;
            }
            node.Name = newName;
            if (node.NestedHierarchy is VSHierarchy folderHierarchy) {
                folderHierarchy.Root.Name = newName;
            }
            IsDirty = true;
        }

        internal EnvDTE.ProjectItem AddSolutionItem(SolutionItemNode folderNode, string fileName, bool copy) {
            if (folderNode.Model is not SolutionFolderModel folder) {
                throw new InvalidOperationException("Solution items can only be added to a solution folder");
            }
            UPath source = SolutionPaths.ToUPath(fileName);
            if (!FileSystem.FileExists(source)) {
                throw new FileNotFoundException("The file does not exist", source.ToString());
            }
            UPath target = source;
            if (copy) {
                target = UPath.Combine(SolutionDirectoryPath, source.GetName());
                if (target != source) {
                    FileSystem.CopyFile(source, target, overwrite: false);
                }
            }

            string stored = GetStoredPath(target);
            folder.AddFile(stored);
            SolutionItemNode node = CreateFileNode(stored);
            vsHierarchy.AddItem(folderNode, node);
            IsDirty = true;
            return GetParentProjectItem(node);
        }

        internal void RenameSolutionItem(SolutionItemNode node, string newName) {
            if (string.IsNullOrWhiteSpace(newName) || newName.IndexOfAny(new[] { '/', '\\' }) >= 0) {
                throw new ArgumentException("The file name is not valid", nameof(newName));
            }
            UPath oldPath = SolutionPaths.ToUPath(node.FilePath!);
            UPath newPath = UPath.Combine(oldPath.GetDirectory(), newName);
            FileSystem.MoveFile(oldPath, newPath);
            // The same file may be listed in several solution folders.
            string oldFile = node.FilePath!;
            foreach (SolutionItemNode item in vsHierarchy.Items.OfType<SolutionItemNode>().Where(x => x.IsFile && SolutionPaths.AreSame(x.FilePath, oldFile)).ToArray()) {
                RepointSolutionItem(item, newPath);
            }
        }

        internal void SaveSolutionItemAs(SolutionItemNode node, string newFileName) {
            UPath oldPath = SolutionPaths.ToUPath(node.FilePath!);
            UPath newPath = SolutionPaths.ToUPath(newFileName);
            if (oldPath != newPath) {
                FileSystem.CreateDirectory(newPath.GetDirectory());
                FileSystem.CopyFile(oldPath, newPath, overwrite: true);
            }
            RepointSolutionItem(node, newPath);
        }

        void RepointSolutionItem(SolutionItemNode node, UPath newPath) {
            string stored = GetStoredPath(newPath);
            if (node.Parent is SolutionItemNode { Model: SolutionFolderModel folder }) {
                if (node.ModelFilePath is not null) {
                    folder.RemoveFile(node.ModelFilePath);
                }
                folder.AddFile(stored);
            }
            node.ModelFilePath = stored;
            node.FilePath = newPath.ToString();
            node.Name = newPath.GetName();
            IsDirty = true;
        }

        #endregion

        #region Renaming projects

        /// <summary>
        /// Says whether a project may be renamed to <paramref name="pszMkNewName"/>: not if another project
        /// of the solution already uses that file.
        /// </summary>
        /// <param name="pProject">The project.</param>
        /// <param name="pszMkOldName">The current project file.</param>
        /// <param name="pszMkNewName">The new project file.</param>
        /// <param name="dwReserved">Reserved.</param>
        /// <param name="pfRenameCanContinue">1 if the rename may go ahead.</param>
        /// <returns>S_OK, or E_INVALIDARG for a project that is not in the solution.</returns>
        public int QueryRenameProject(IVsProject pProject, string pszMkOldName, string pszMkNewName, uint dwReserved, out int pfRenameCanContinue) {
            pfRenameCanContinue = 0;
            SolutionItemNode? node = FindProjectNode(pProject);
            if (node is null) {
                return HResult.E_INVALIDARG;
            }
            SolutionItemNode? existing = FindProjectNodeByFile(pszMkNewName);
            pfRenameCanContinue = existing is null || existing == node ? 1 : 0;
            return HResult.S_OK;
        }

        /// <summary>
        /// Records the new project file of a renamed project in the solution.
        /// </summary>
        /// <param name="pProject">The project.</param>
        /// <param name="pszMkOldName">The old project file.</param>
        /// <param name="pszMkNewName">The new project file.</param>
        /// <param name="dwReserved">Reserved.</param>
        /// <returns>S_OK, or E_INVALIDARG for a project that is not in the solution.</returns>
        public int OnAfterRenameProject(IVsProject pProject, string pszMkOldName, string pszMkNewName, uint dwReserved) {
            SolutionItemNode? node = FindProjectNode(pProject);
            if (node is null) {
                return HResult.E_INVALIDARG;
            }
            if (!SolutionPaths.AreSame(pszMkOldName, pszMkNewName)) {
                MoveProjectFile(node, SolutionPaths.ToUPath(pszMkNewName));
            }
            return HResult.S_OK;
        }

        public int UpdateProjectFileLocationForUpgrade(string pszCurrentLocation, string pszUpgradedLocation) {
            SolutionItemNode? node = FindProjectNodeByFile(pszCurrentLocation);
            if (node is null) {
                return HResult.E_INVALIDARG;
            }
            MoveProjectFile(node, SolutionPaths.ToUPath(pszUpgradedLocation));
            return HResult.S_OK;
        }

        void MoveProjectFile(SolutionItemNode node, UPath newPath) {
            node.FilePath = newPath.ToString();
            node.Name = newPath.GetNameWithoutExtension()!;
            if (node.Model is SolutionProjectModel project) {
                project.FilePath = GetStoredPath(newPath);
            }
            IsDirty = true;
        }

        #endregion

        #region Virtual projects

        public int AddVirtualProject(IVsHierarchy pHierarchy, uint grfAddVPFlags) {
            Guid projectID = Guid.NewGuid();
            return AddVirtualProjectEx(pHierarchy, grfAddVPFlags, ref projectID);
        }

        /// <summary>
        /// <para>
        ///   Adds a project that has no project file and is not written to the solution file, such as a
        ///   project made on the fly by a package.
        /// </para>
        /// </summary>
        /// <param name="pHierarchy">The hierarchy of the project.</param>
        /// <param name="grfAddVPFlags">__VSADDVPFLAGS. Without ADDVP_AddToProjectWindow the project is hidden in Solution Explorer.</param>
        /// <param name="rguidProjectID">The project ID.</param>
        /// <returns>S_OK, E_INVALIDARG for a null hierarchy, or E_FAIL if the hierarchy is already in the solution.</returns>
        public int AddVirtualProjectEx(IVsHierarchy pHierarchy, uint grfAddVPFlags, ref Guid rguidProjectID) {
            if (pHierarchy is null) {
                return HResult.E_INVALIDARG;
            }
            if (FindProjectNode(pHierarchy) is not null) {
                return HResult.E_FAIL;
            }
            EnsureSolutionOpen();

            string name = pHierarchy.GetProperty(VSItemID.Root, (int)__VSHPROPID.VSHPROPID_Name, out object nameObject) >= 0 && nameObject is string s ? s : "Virtual project";
            Guid projectType = pHierarchy.GetGuidProperty(VSItemID.Root, (int)__VSHPROPID.VSHPROPID_TypeGuid, out Guid typeGuid) >= 0 ? typeGuid : Guid.Empty;

            SolutionItemNode node = new(this, SolutionItemKind.Project, name) {
                VirtualProjectFlags = grfAddVPFlags,
                TypeGuid = projectType,
                IsHidden = (grfAddVPFlags & (uint)__VSADDVPFLAGS.ADDVP_AddToProjectWindow) == 0,
            };
            node.ProjectID = rguidProjectID == Guid.Empty ? Guid.NewGuid() : rguidProjectID;
            vsHierarchy.AddItem(vsHierarchy.Root, node);
            AttachProject(node, pHierarchy);
            RaiseAfterOpenProject(pHierarchy, added: true);
            return HResult.S_OK;
        }

        /// <summary>
        /// Removes a virtual project.
        /// </summary>
        /// <param name="pHierarchy">The hierarchy of the project.</param>
        /// <param name="grfRemoveVPFlags">__VSREMOVEVPFLAGS: REMOVEVP_DontSaveHierarchy and REMOVEVP_DontCloseHierarchy.</param>
        /// <returns>S_OK, or E_INVALIDARG if it is not a virtual project of this solution.</returns>
        public int RemoveVirtualProject(IVsHierarchy pHierarchy, uint grfRemoveVPFlags) {
            SolutionItemNode? node = FindProjectNode(pHierarchy);
            if (node is null || !node.IsVirtualProject) {
                return HResult.E_INVALIDARG;
            }
            if ((grfRemoveVPFlags & (uint)__VSREMOVEVPFLAGS.REMOVEVP_DontSaveHierarchy) == 0
                && node.ExternalObject is EnvDTE.Project project && project.IsDirty) {
                project.Save();
            }
            RaiseBeforeCloseProject(pHierarchy, removed: true);
            if ((grfRemoveVPFlags & (uint)__VSREMOVEVPFLAGS.REMOVEVP_DontCloseHierarchy) == 0) {
                pHierarchy.Close();
            }
            vsHierarchy.RemoveItem(node);
            return HResult.S_OK;
        }

        public int GetVirtualProjectFlags(IVsHierarchy pHierarchy, out uint pgrfAddVPFlags) {
            SolutionItemNode? node = FindProjectNode(pHierarchy);
            pgrfAddVPFlags = node?.VirtualProjectFlags ?? 0;
            return node is { IsVirtualProject: true } ? HResult.S_OK : HResult.E_INVALIDARG;
        }

        #endregion

        #region Project references (projrefs)

        // A projref is "{ProjectGuid}|relative\path\Project.csproj", and an item projref appends
        // "|canonical name of the item", the same format Visual Studio uses.

        string MakeProjref(SolutionItemNode node) {
            string location = node.FilePath is null ? node.Name : GetStoredPath(SolutionPaths.ToUPath(node.FilePath));
            return node.ProjectID.ToString("B").ToUpperInvariant() + "|" + location;
        }

        SolutionItemNode? ResolveProjref(string projref, out string updatedProjref, VSUPDATEPROJREFREASON[]? reasons, out string? itemPart) {
            updatedProjref = projref;
            itemPart = null;
            if (string.IsNullOrEmpty(projref)) {
                return null;
            }
            string[] parts = projref.Split(new[] { '|' }, 3);
            itemPart = parts.Length == 3 ? parts[2] : null;

            VSUPDATEPROJREFREASON reason = VSUPDATEPROJREFREASON.UPR_NoUpdate;
            SolutionItemNode? node = Guid.TryParse(parts[0], out Guid projectID) ? FindProjectNode(projectID) : null;
            if (node is not null) {
                if (parts.Length > 1 && MakeProjref(node) != parts[0] + "|" + parts[1]) {
                    reason = VSUPDATEPROJREFREASON.UPR_ProjectRenamed;
                }
            } else if (parts.Length > 1) {
                UPath path = SolutionPaths.Resolve(SolutionDirectoryPath, parts[1]);
                node = FindProjectNodeByFile(path.ToString());
                reason = VSUPDATEPROJREFREASON.UPR_ProjectUsedInNewSolution;
            }
            if (node is null) {
                return null;
            }

            updatedProjref = MakeProjref(node) + (itemPart is null ? string.Empty : "|" + itemPart);
            if (reasons is { Length: > 0 }) {
                reasons[0] = reason;
            }
            return node;
        }

        public int GetProjrefOfProject(IVsHierarchy pHierarchy, out string pbstrProjref) {
            SolutionItemNode? node = FindProjectNode(pHierarchy);
            pbstrProjref = node is null ? string.Empty : MakeProjref(node);
            return node is null ? HResult.E_INVALIDARG : HResult.S_OK;
        }

        public int GetProjectOfProjref(string pszProjref, out IVsHierarchy ppHierarchy, out string pbstrUpdatedProjref, VSUPDATEPROJREFREASON[] puprUpdateReason) {
            SolutionItemNode? node = ResolveProjref(pszProjref, out pbstrUpdatedProjref, puprUpdateReason, out _);
            ppHierarchy = node?.NestedHierarchy!;
            return ppHierarchy is null ? HResult.E_FAIL : HResult.S_OK;
        }

        public int GetProjrefOfItem(IVsHierarchy pHierarchy, uint itemid, out string pbstrProjref) {
            pbstrProjref = string.Empty;
            SolutionItemNode? node = FindProjectNode(pHierarchy);
            if (node is null) {
                return HResult.E_INVALIDARG;
            }
            int hr = pHierarchy.GetCanonicalName(itemid, out string canonicalName);
            if (hr < 0) {
                return hr;
            }
            pbstrProjref = MakeProjref(node) + "|" + canonicalName;
            return HResult.S_OK;
        }

        public int GetItemOfProjref(string pszProjref, out IVsHierarchy ppHierarchy, out uint pitemid, out string pbstrUpdatedProjref, VSUPDATEPROJREFREASON[] puprUpdateReason) {
            pitemid = VSItemID.Nil;
            SolutionItemNode? node = ResolveProjref(pszProjref, out pbstrUpdatedProjref, puprUpdateReason, out string? itemPart);
            ppHierarchy = node?.NestedHierarchy!;
            if (ppHierarchy is null || itemPart is null) {
                return HResult.E_FAIL;
            }
            return ppHierarchy.ParseCanonicalName(itemPart, out pitemid);
        }

        public int GetItemInfoOfProjref(string pszProjref, int propid, out object pvar) {
            pvar = null!;
            int hr = GetItemOfProjref(pszProjref, out IVsHierarchy hierarchy, out uint itemid, out _, null!);
            return hr < 0 ? hr : hierarchy.GetProperty(itemid, propid, out pvar);
        }

        public int GetProjectInfoOfProjref(string pszProjref, int propid, out object pvar) {
            pvar = null!;
            int hr = GetProjectOfProjref(pszProjref, out IVsHierarchy hierarchy, out _, null!);
            return hr < 0 ? hr : hierarchy.GetProperty(VSItemID.Root, propid, out pvar);
        }

        #endregion
    }
}
