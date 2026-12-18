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
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Runtime.InteropServices;
using VSLangProj;
using VSLangProj140;
using VSLangProj150;
using VSLangProj80;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   A project: IVsProject for the shell, EnvDTE.Project and VSLangProj.VSProject for automation, over a
    ///   <see cref="VSHierarchy"/> of its files and folders that the solution nests under the project's node.
    /// </para>
    /// <para>
    ///   The project works on a <see cref="ProjectModel"/> (items, properties, configurations). A subclass
    ///   reads and writes it in some file format through <see cref="LoadModel"/> and <see cref="SaveModel"/>,
    ///   and names the project type through <see cref="Kind"/>; <see cref="MSBuildProject"/> does this for
    ///   .csproj-style files. Everything else has a working default, and building and launching are virtual
    ///   hooks (<see cref="BuildAsync"/>, <see cref="Launch"/>).
    /// </para>
    /// <para>
    ///   A factory creates the project and calls <see cref="Load"/> before handing it to the solution:
    ///   <code>
    ///   CSharpProject project = new(projectFile, fileSystem, utilityService);
    ///   project.Load();
    ///   return project;
    ///   </code>
    /// </para>
    /// <para>
    ///   The class is split over several files: Project.Items.cs (the hierarchy and IVsProject),
    ///   Project.VSLangProj.cs (references, packages, analyzers, events) and Project.Configurations.cs
    ///   (configurations, building, launching).
    /// </para>
    /// </summary>
    public abstract partial class Project :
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
        readonly IProjectSystemUtilityService utilityService;
        readonly ProjectHierarchy hierarchy;
        UPath projectFile;
        ProjectModel model = new();
        ProjectGlobals? globals;
        EnvDTE.Properties? properties;
        CodeModel? codeModel;
        BuildManagerBase? buildManager;
        Solution? ownerSolution;
        SolutionItemNode? solutionNode;

        /// <summary>
        /// Creates the project. Call <see cref="Load"/> to read the project file.
        /// </summary>
        /// <param name="projectFile">The project file.</param>
        /// <param name="fileSystem">The file system the project lives in.</param>
        /// <param name="utilityService">The UI the project needs from the host (opening documents).</param>
        /// <param name="templatePath">The template the project was created from, if any.</param>
        protected Project(UPath projectFile, IFileSystem fileSystem, IProjectSystemUtilityService utilityService, string? templatePath = null) {
            this.projectFile = projectFile.ToAbsolute();
            this.fileSystem = Requires.NotNull(fileSystem, nameof(fileSystem));
            this.utilityService = Requires.NotNull(utilityService, nameof(utilityService));
            this.templatePath = templatePath;
            projectName = this.projectFile.GetNameWithoutExtension() ?? string.Empty;
            CheckProjectName(projectName);
            projectImports = new(this);
            hierarchy = new ProjectHierarchy(this, projectName);
            hierarchy.Root.ExternalObject = this;
            rootItems = new ProjectFileItems(this, hierarchy.Root);
        }

        #region Loading and saving

        /// <summary>
        /// Reads the project file into a model.
        /// </summary>
        /// <returns>The model.</returns>
        protected abstract ProjectModel LoadModel();

        /// <summary>
        /// Writes the model to the project file (<see cref="ProjectFile"/>).
        /// </summary>
        /// <param name="model">The model.</param>
        protected abstract void SaveModel(ProjectModel model);

        /// <summary>
        /// Reads the project file and builds the hierarchy of the project's files and folders.
        /// </summary>
        public void Load() {
            model = LoadModel() ?? new ProjectModel();
            foreach (ProjectModelItem item in model.Items) {
                item.IsChanged = false;
            }
            if (Guid.TryParse(Kind, out Guid kind)) {
                hierarchy.Root.TypeGuid = kind;
            }
            hierarchy.Root.SetProperty((int)__VSHPROPID.VSHPROPID_ProjectDir, ProjectDirectory.ToString());
            hierarchy.Root.SetProperty((int)__VSHPROPID.VSHPROPID_SaveName, projectFile.GetName());
            RebuildHierarchy();
            isDirty = false;
        }

        /// <summary>
        /// The model the project works on.
        /// </summary>
        public ProjectModel Model => model;

        /// <summary>
        /// Saves the project file. Open documents are saved by their editors.
        /// </summary>
        /// <param name="FileName">Empty to save in place, or a new project file name (see <see cref="SaveAs(string)"/>).</param>
        public virtual void Save(string FileName = "") {
            EnsurePresent();
            if (!string.IsNullOrEmpty(FileName) && !SolutionPaths.AreSame(FileName, projectFile.ToString())) {
                SaveAs(FileName);
                return;
            }
            SaveModel(model);
            foreach (ProjectModelItem item in model.Items) {
                item.IsChanged = false;
            }
            IsDirty = false;
        }

        /// <summary>
        /// Saves the project under a new project file, which becomes the project's file. Items keep pointing
        /// at the same files; if the folder changes, their paths are rewritten relative to it.
        /// </summary>
        /// <param name="NewFileName">The new project file.</param>
        public virtual void SaveAs(string NewFileName) {
            EnsurePresent();
            UPath newFile = SolutionPaths.ToUPath(NewFileName);
            UPath oldFile = projectFile;
            if (newFile.GetDirectory() != oldFile.GetDirectory()) {
                RebaseItems(oldFile.GetDirectory(), newFile.GetDirectory());
            }
            projectFile = newFile;
            fileSystem.CreateDirectory(newFile.GetDirectory());
            Save();
            ProjectFileChanged(oldFile);
        }

        /// <summary>
        /// The project file moved: tell the hierarchy and the solution.
        /// </summary>
        void ProjectFileChanged(UPath oldFile) {
            hierarchy.Root.SetProperty((int)__VSHPROPID.VSHPROPID_ProjectDir, ProjectDirectory.ToString());
            hierarchy.Root.SetProperty((int)__VSHPROPID.VSHPROPID_SaveName, projectFile.GetName());
            string newName = projectFile.GetNameWithoutExtension() ?? projectName;
            if (newName != projectName) {
                RaisePropertyChanging(nameof(Name));
                projectName = newName;
                hierarchy.Root.Name = newName;
                RaisePropertyChanged(nameof(Name));
            }
            ownerSolution?.OnAfterRenameProject(this, oldFile.ToString(), projectFile.ToString(), 0);
        }

        #endregion

        #region Identity

        [Import]
        public DTE DTE { get; set; } = null!;

        /// <summary>
        /// The project file.
        /// </summary>
        public UPath ProjectFile => projectFile;

        /// <summary>
        /// The folder of the project file. Item paths are relative to it.
        /// </summary>
        public UPath ProjectDirectory => projectFile.GetDirectory();

        public IFileSystem FileSystem => fileSystem;

        protected IProjectSystemUtilityService UtilityService => utilityService;

        /// <summary>
        /// The hierarchy of this project: the files and folders it holds. The solution nests it under
        /// the project's node in the solution hierarchy.
        /// </summary>
        public VSHierarchy Hierarchy => hierarchy;

        /// <summary>
        /// The root node of <see cref="Hierarchy"/>, which stands for the project.
        /// </summary>
        public VSHierarchyNode HierarchyNode => hierarchy.Root;

        /// <summary>
        /// The solution the project belongs to, or null while it is not part of one.
        /// </summary>
        public Solution? OwnerSolution => ownerSolution;

        /// <summary>
        /// Called by the solution when the project is nested in it.
        /// </summary>
        internal void AttachToSolution(Solution solution, SolutionItemNode node) {
            ownerSolution = solution;
            solutionNode = node;
            DTE ??= solution.DTE;
        }

        internal void DetachFromSolution() {
            ownerSolution = null;
            solutionNode = null;
        }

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

        public bool Saved {
            get => !IsDirty;
            set => IsDirty = !value;
        }

        // NOTE: I've tested this, and Visual Studio doesn't like empty project names.
        // I've created a blank class library named ClassLibrary1.csproj, then renamed
        // it in File Explorer to just .csproj, and when I started Visual Studio
        // and opened the solution, the project failed to load with error:
        //      "parameter cannot start with null or be empty"
        // So, we know that we have to reject empty/wspace project names.
        /// <summary>
        /// The name of the project. Renaming the project renames its project file, as in Visual Studio.
        /// </summary>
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
                if (projectName == value) {
                    return;
                }
                UPath oldFile = projectFile;
                UPath newFile = UPath.Combine(ProjectDirectory, value + projectFile.GetExtensionWithDot());
                if (fileSystem.FileExists(oldFile)) {
                    fileSystem.MoveFile(oldFile, newFile);
                }
                projectFile = newFile;
                ProjectFileChanged(oldFile);
            }
        }

        /// <summary>
        /// The full path of the project file.
        /// </summary>
        public string FileName => projectFile.ToString();

        /// <summary>
        /// The full path of the project file.
        /// </summary>
        public string FullName => projectFile.ToString();

        /// <summary>
        /// The project file relative to the solution folder (with backslashes), as Visual Studio names
        /// projects; the full path while the project is not part of a solution.
        /// </summary>
        public string UniqueName => ownerSolution is null ? FullName : SolutionPaths.MakeRelative(ownerSolution.SolutionDirectoryPath, projectFile);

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

        public string TemplatePath {
            get {
                if (ProjectCreatedFromTemplate)
                    return templatePath!;
                throw new InvalidOperationException("This project does not have a template path associated with it");
            }
        }

        #endregion

        #region EnvDTE.Project

        /// <summary>
        /// The Projects collection of the solution, or null while the project is not part of one.
        /// </summary>
        public Projects Collection => ownerSolution?.Projects!;

        /// <summary>
        /// The items at the top of the project.
        /// </summary>
        public ProjectItems ProjectItems => rootItems;

        /// <summary>
        /// The project properties. Created on first use by <see cref="CreateProperties"/>.
        /// </summary>
        public EnvDTE.Properties Properties => properties ??= CreateProperties();

        /// <summary>
        /// Creates the object behind <see cref="Properties"/>. The default is a <see cref="ProjectProperties"/>.
        /// </summary>
        /// <returns>The properties.</returns>
        protected virtual EnvDTE.Properties CreateProperties() => new ProjectProperties();

        /// <summary>
        /// The VSLangProj.VSProject of the project: the project itself.
        /// </summary>
        public object Object => this;

        public override object get_Extender(string ExtenderName) => null!;
        public override object ExtenderNames => Array.Empty<object>();
        public override string ExtenderCATID => string.Empty;

        /// <summary>
        /// The globals of the project. Persisted ones are kept in <see cref="ProjectModel.Globals"/>.
        /// </summary>
        public Globals Globals => globals ??= new ProjectGlobals(this);

        /// <summary>
        /// The item that stands for the project inside its solution folder, or null at the top of the solution.
        /// </summary>
        public EnvDTE.ProjectItem ParentProjectItem => solutionNode?.Parent is SolutionItemNode && ownerSolution is not null ? ownerSolution.GetParentProjectItem(solutionNode) : null!;

        /// <summary>
        /// The code model of the project. Created on first use by <see cref="CreateCodeModel"/>.
        /// </summary>
        public CodeModel CodeModel => codeModel ??= CreateCodeModel();

        /// <summary>
        /// Creates the code model. The default has no code (<see cref="NullCodeModel"/>).
        /// </summary>
        /// <returns>The code model.</returns>
        protected virtual CodeModel CreateCodeModel() => new NullCodeModel(DTE, this, string.Empty);

        /// <summary>
        /// Removes the project from its solution. The files stay on disk.
        /// </summary>
        /// <exception cref="InvalidOperationException">The project was deleted already.</exception>
        public virtual void Delete() {
            if (gone) {
                throw new InvalidOperationException("This project was already deleted, or is no longer part of the current solution.");
            }

            ownerSolution?.Remove(this);
            gone = true;
            DeleteCore();
        }

        /// <summary>
        /// Called by <see cref="Delete"/> after the project left the solution.
        /// </summary>
        protected virtual void DeleteCore() {
        }

        #endregion

        #region Build manager

        /// <summary>
        /// The design-time build manager. The default builds temporary outputs in the obj folder.
        /// </summary>
        public virtual BuildManagerBase BuildManager => buildManager ??= new BuildManagerObjFolder(this, Array.Empty<string>(), ProjectDirectory.ToString(), true);

        BuildManager VSProject4.BuildManager => BuildManager;

        BuildManager VSProject3.BuildManager => BuildManager;

        BuildManager VSProject2.BuildManager => BuildManager;

        BuildManager VSProject.BuildManager => BuildManager;

        #endregion

        #region VSLangProj duplicate properties

        EnvDTE.Project VSProject.Project => this;

        EnvDTE.Project VSProject2.Project => this;

        EnvDTE.Project VSProject3.Project => this;

        EnvDTE.Project VSProject4.Project => this;

        #endregion

        /// <summary>
        /// The hierarchy of a project. It tells the project when the solution closes it.
        /// </summary>
        sealed class ProjectHierarchy : VSHierarchy {
            readonly Project owner;

            public ProjectHierarchy(Project owner, string name) : base(name) => this.owner = owner;

            protected override void OnClosing() => owner.DetachFromSolution();
        }

        static void ThrowIfFailed(int hr) => Marshal.ThrowExceptionForHR(hr);
    }
}
