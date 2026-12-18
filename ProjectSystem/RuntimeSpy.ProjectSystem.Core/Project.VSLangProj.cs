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
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VSLangProj;
using VSLangProj140;
using VSLangProj150;
using VSLangProj80;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    // VSLangProj: references, analyzers, packages, events, and the rest of VSProject.
    partial class Project {
        ProjectReferences? references;
        ProjectAnalyzerReferences? analyzerReferences;
        ProjectPackageReferences? packageReferences;
        ProjectEvents? events;
        bool workOffline = true;

        public References References => references ??= new ProjectReferences(this);

        public AnalyzerReferences AnalyzerReferences => analyzerReferences ??= new ProjectAnalyzerReferences(this);

        public PackageReferences PackageReferences => packageReferences ??= new ProjectPackageReferences(this);

        public VSProjectEvents Events => ProjectEventsObject;

        public virtual VSProjectEvents2 Events2 => ProjectEventsObject;

        internal ProjectEvents ProjectEventsObject => events ??= new ProjectEvents(projectImports.ImportsEvents);

        /// <summary>
        /// Called when a reference, analyzer or package changes, after the model changed.
        /// </summary>
        internal void OnReferencesChanged() => IsDirty = true;

        #region Web references and other VSProject members

        /// <summary>
        /// The "Web References" folder, or null if the project has none.
        /// </summary>
        public EnvDTE.ProjectItem WebReferencesFolder => hierarchy.Root.Children.OfType<ProjectItemNode>().FirstOrDefault(x => x.IsFolder && x.Name == "Web References")?.Automation!;

        /// <summary>
        /// Creates the "Web References" folder if it is missing.
        /// </summary>
        /// <returns>The folder.</returns>
        public EnvDTE.ProjectItem CreateWebReferencesFolder() => WebReferencesFolder ?? AddFolder(hierarchy.Root, "Web References").Automation;

        /// <summary>
        /// Not supported: web references are discovered over the network, and RuntimeSpy works offline.
        /// </summary>
        /// <param name="bstrUrl">The URL.</param>
        /// <returns>Never returns.</returns>
        /// <exception cref="NotSupportedException">Always.</exception>
        public EnvDTE.ProjectItem AddWebReference(string bstrUrl) => throw new NotSupportedException("Web references need the network, and RuntimeSpy works offline");

        /// <summary>
        /// Whether the project works without a server. Projects here always do; the value is kept for callers.
        /// </summary>
        public bool WorkOffline {
            get => workOffline;
            set => workOffline = value;
        }

        /// <summary>
        /// ClickOnce publishing does not exist here.
        /// </summary>
        public object PublishManager => null!;

        /// <summary>
        /// Reads the project file again. With unsaved changes, only the hierarchy is rebuilt from the model,
        /// so nothing is lost.
        /// </summary>
        public void Refresh() {
            EnsurePresent();
            if (isDirty) {
                RebuildHierarchy();
            } else {
                Load();
            }
        }

        /// <summary>
        /// Copies the project to another folder.
        /// </summary>
        /// <param name="bstrDestFolder">The folder to copy to.</param>
        /// <param name="bstrDestUNCPath">Not used.</param>
        /// <param name="copyProjectOption">
        /// prjRunFiles copies the Content files, prjProjectFiles the project file and every file of the
        /// project, prjAllFiles everything in the project folder.
        /// </param>
        /// <param name="bstrUsername">Not used.</param>
        /// <param name="bstrPassword">Not used.</param>
        public void CopyProject(string bstrDestFolder, string bstrDestUNCPath, prjCopyProjectOption copyProjectOption, string bstrUsername, string bstrPassword) {
            UPath destination = SolutionPaths.ToUPath(bstrDestFolder);
            if (copyProjectOption == prjCopyProjectOption.prjAllFiles) {
                CopyDirectory(ProjectDirectory, destination);
                return;
            }
            fileSystem.CreateDirectory(destination);
            if (copyProjectOption == prjCopyProjectOption.prjProjectFiles && fileSystem.FileExists(projectFile)) {
                fileSystem.CopyFile(projectFile, UPath.Combine(destination, projectFile.GetName()), overwrite: true);
            }
            foreach (ProjectItemNode node in FileNodes) {
                bool wanted = copyProjectOption == prjCopyProjectOption.prjProjectFiles
                    || string.Equals(node.Item?.ItemType, ProjectItemTypes.Content, StringComparison.OrdinalIgnoreCase);
                if (!wanted || !fileSystem.FileExists(node.FullPath)) {
                    continue;
                }
                UPath target = UPath.Combine(destination, node.DisplayPath.Replace('\\', '/'));
                fileSystem.CreateDirectory(target.GetDirectory());
                fileSystem.CopyFile(node.FullPath, target, overwrite: true);
            }
        }

        /// <summary>
        /// Runs a project command. The only command (prjExecCommandHandleInvalidStartupObject) asks the user to
        /// pick a startup object, which this project leaves to its properties; nothing happens.
        /// </summary>
        public void Exec(prjExecCommand command, int bSuppressUI, object varIn, out object pVarOut) {
            pVarOut = null!;
        }

        /// <summary>
        /// Creates a strong-name key pair (.snk) and, optionally, a public-key-only file.
        /// </summary>
        /// <param name="strPublicPrivateFile">The key pair file.</param>
        /// <param name="strPublicOnlyFile">The public key file, or empty (or "0") for none.</param>
        public void GenerateKeyPairFiles(string strPublicPrivateFile, string strPublicOnlyFile = "0") {
            (byte[] keyPair, byte[] publicKey) = StrongNameKeys.Generate();
            fileSystem.WriteAllBytes(ResolveProjectPath(strPublicPrivateFile), keyPair);
            if (!string.IsNullOrEmpty(strPublicOnlyFile) && strPublicOnlyFile != "0") {
                fileSystem.WriteAllBytes(ResolveProjectPath(strPublicOnlyFile), publicKey);
            }
        }

        UPath ResolveProjectPath(string path) => SolutionPaths.Resolve(ProjectDirectory, path);

        /// <summary>
        /// A file name that does not exist yet in a folder of the project.
        /// </summary>
        /// <param name="pDispatch">The folder (a ProjectItem) or the project.</param>
        /// <param name="bstrRoot">The name to start from.</param>
        /// <param name="bstrDesiredExt">The extension, with or without the dot.</param>
        /// <returns>The file name.</returns>
        public string GetUniqueFilename(object pDispatch, string bstrRoot, string bstrDesiredExt) {
            uint itemid = pDispatch is ProjectFileItem item ? item.ItemID : VSItemID.Root;
            string extension = string.IsNullOrEmpty(bstrDesiredExt) || bstrDesiredExt.StartsWith(".", StringComparison.Ordinal) ? bstrDesiredExt ?? string.Empty : "." + bstrDesiredExt;
            ThrowIfFailed(GenerateUniqueItemName(itemid, extension, bstrRoot, out string name));
            return name;
        }

        #endregion
    }

    /// <summary>
    /// The references of a project: assemblies (Reference items), projects (ProjectReference items) and COM
    /// libraries (COMReference items, which can be listed but not added).
    /// </summary>
    sealed class ProjectReferences : References {
        readonly Project project;

        public ProjectReferences(Project project) => this.project = project;

        IEnumerable<ProjectReference> All => project.Model.Items
            .Where(x => x.ItemType is ProjectItemTypes.Reference or ProjectItemTypes.ProjectReference or ProjectItemTypes.COMReference)
            .Select(x => new ProjectReference(project, this, x));

        /// <summary>
        /// Gets a reference by its 1-based index or by its name or identity.
        /// </summary>
        /// <exception cref="ArgumentException">No reference matches.</exception>
        public Reference Item(object index) {
            ProjectReference[] all = All.ToArray();
            Reference? found = index switch {
                int i when i >= 1 && i <= all.Length => all[i - 1],
                string name => Find(name),
                _ => null,
            };
            return found ?? throw new ArgumentException($"There is no reference '{index}'", nameof(index));
        }

        public System.Collections.IEnumerator GetEnumerator() => All.ToList().GetEnumerator();

        /// <summary>
        /// Finds a reference by identity (the Include) or by name.
        /// </summary>
        /// <returns>The reference, or null.</returns>
        public Reference Find(string bstrIdentity) {
            return All.FirstOrDefault(x => string.Equals(x.Identity, bstrIdentity, StringComparison.OrdinalIgnoreCase))
                ?? All.FirstOrDefault(x => string.Equals(x.Name, bstrIdentity, StringComparison.OrdinalIgnoreCase))!;
        }

        /// <summary>
        /// Adds an assembly reference: a path to an assembly file (its identity is read from the file, and a
        /// HintPath keeps the path), or an assembly name such as System.Xml.
        /// </summary>
        /// <param name="bstrPath">The path or assembly name.</param>
        /// <returns>The reference (the existing one if the project already has it).</returns>
        public Reference Add(string bstrPath) {
            string identity = bstrPath;
            string? hintPath = null;
            bool looksLikeFile = bstrPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || bstrPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
            if (looksLikeFile) {
                UPath file = SolutionPaths.Resolve(project.ProjectDirectory, bstrPath);
                identity = AssemblyIdentityReader.TryRead(project.FileSystem, file) ?? file.GetNameWithoutExtension()!;
                hintPath = SolutionPaths.MakeRelative(project.ProjectDirectory, file);
            }

            string simpleName = identity.Split(',')[0].Trim();
            if (Find(simpleName) is ProjectReference existing && existing.Type == prjReferenceType.prjReferenceTypeAssembly) {
                return existing;
            }
            ProjectModelItem item = new(ProjectItemTypes.Reference, identity);
            if (hintPath is not null) {
                item.Metadata["HintPath"] = hintPath;
            }
            return Added(item);
        }

        /// <summary>
        /// Adds a reference to another project of the solution.
        /// </summary>
        /// <param name="pProject">The project.</param>
        /// <returns>The reference (the existing one if the project already has it).</returns>
        /// <exception cref="ArgumentException">The project has no file, or is this project.</exception>
        public Reference AddProject(EnvDTE.Project pProject) {
            if (pProject is null || string.IsNullOrEmpty(pProject.FullName) || ReferenceEquals(pProject, project)) {
                throw new ArgumentException("The project cannot be referenced", nameof(pProject));
            }
            string relative = SolutionPaths.MakeRelative(project.ProjectDirectory, SolutionPaths.ToUPath(pProject.FullName));
            if (project.Model.FindByInclude(relative, x => x.ItemType == ProjectItemTypes.ProjectReference) is { } existing) {
                return new ProjectReference(project, this, existing);
            }
            ProjectModelItem item = new(ProjectItemTypes.ProjectReference, relative);
            item.Metadata["Name"] = pProject.Name;
            return Added(item);
        }

        /// <summary>
        /// Not supported: there is no COM in the sandbox.
        /// </summary>
        /// <exception cref="NotSupportedException">Always.</exception>
        public Reference AddActiveX(string bstrTypeLibGuid, int lMajorVer = 0, int lMinorVer = 0, int lLocaleId = 0, string bstrWrapperTool = "") {
            throw new NotSupportedException("COM references need COM, which does not exist in RuntimeSpy");
        }

        Reference Added(ProjectModelItem item) {
            project.Model.Items.Add(item);
            project.OnReferencesChanged();
            ProjectReference reference = new(project, this, item);
            project.ProjectEventsObject.References.RaiseAdded(reference);
            return reference;
        }

        internal void Remove(ProjectReference reference, ProjectModelItem item) {
            if (project.Model.Items.Remove(item)) {
                project.OnReferencesChanged();
                project.ProjectEventsObject.References.RaiseRemoved(reference);
            }
        }

        public DTE DTE => project.DTE;
        public object Parent => project;
        public EnvDTE.Project ContainingProject => project;
        public int Count => All.Count();
    }

    /// <summary>
    /// A reference: an assembly, a project or a COM library.
    /// </summary>
    sealed class ProjectReference : Reference3 {
        readonly Project project;
        readonly ProjectReferences collection;
        readonly ProjectModelItem item;

        public ProjectReference(Project project, ProjectReferences collection, ProjectModelItem item) {
            this.project = project;
            this.collection = collection;
            this.item = item;
        }

        bool IsProject => item.ItemType == ProjectItemTypes.ProjectReference;

        string[] IdentityParts => item.Include.Split(',').Select(x => x.Trim()).ToArray();

        string? IdentityPart(string key) {
            foreach (string part in IdentityParts.Skip(1)) {
                int equals = part.IndexOf('=');
                if (equals > 0 && string.Equals(part.Substring(0, equals).Trim(), key, StringComparison.OrdinalIgnoreCase)) {
                    return part.Substring(equals + 1).Trim();
                }
            }
            return null;
        }

        Version ParsedVersion => System.Version.TryParse(Version, out Version? version) ? version : new Version(0, 0, 0, 0);

        public void Remove() => collection.Remove(this, item);

        public DTE DTE => project.DTE;
        public References Collection => collection;
        public EnvDTE.Project ContainingProject => project;

        public string Name => IsProject
            ? item.GetMetadata("Name") ?? System.IO.Path.GetFileNameWithoutExtension(ProjectModel.NormalizePath(item.Include).Split('\\').Last())
            : IdentityParts[0];

        public prjReferenceType Type => item.ItemType == ProjectItemTypes.COMReference ? prjReferenceType.prjReferenceTypeActiveX : prjReferenceType.prjReferenceTypeAssembly;
        public string Identity => item.Include;

        /// <summary>
        /// The file: the resolved HintPath of an assembly, or the project file of a project reference.
        /// </summary>
        public string Path {
            get {
                if (IsProject) {
                    return SolutionPaths.Resolve(project.ProjectDirectory, item.Include).ToString();
                }
                return item.GetMetadata("HintPath") is { } hintPath ? SolutionPaths.Resolve(project.ProjectDirectory, hintPath).ToString() : string.Empty;
            }
        }

        public string Description => string.Empty;
        public string Culture => IdentityPart("Culture") ?? string.Empty;
        public int MajorVersion => ParsedVersion.Major;
        public int MinorVersion => ParsedVersion.Minor;
        public int RevisionNumber => Math.Max(0, ParsedVersion.Revision);
        public int BuildNumber => Math.Max(0, ParsedVersion.Build);
        public bool StrongName => !string.IsNullOrEmpty(PublicKeyToken) && !string.Equals(PublicKeyToken, "null", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The referenced project, found in the solution, or null.
        /// </summary>
        public EnvDTE.Project SourceProject {
            get {
                if (!IsProject || project.OwnerSolution is not { } solution) {
                    return null!;
                }
                return solution.FindProjectNodeByFile(Path)?.ExternalObject as EnvDTE.Project ?? null!;
            }
        }

        /// <summary>
        /// Whether the reference is copied to the output folder (Private metadata; true by default).
        /// </summary>
        public bool CopyLocal {
            get => !string.Equals(item.GetMetadata("Private"), "false", StringComparison.OrdinalIgnoreCase);
            set => Change("Private", value ? null : "false");
        }

        public object get_Extender(string extenderName) => null!;
        public object ExtenderNames => Array.Empty<object>();
        public string ExtenderCATID => string.Empty;
        public string PublicKeyToken => IdentityPart("PublicKeyToken") ?? string.Empty;
        public string Version => IdentityPart("Version") ?? string.Empty;
        public string RuntimeVersion => string.Empty;

        public bool SpecificVersion {
            get => string.Equals(item.GetMetadata("SpecificVersion"), "true", StringComparison.OrdinalIgnoreCase);
            set => Change("SpecificVersion", value ? "true" : null);
        }

        public string SubType {
            get => item.GetMetadata("SubType") ?? string.Empty;
            set => Change("SubType", string.IsNullOrEmpty(value) ? null : value);
        }

        public bool Isolated {
            get => string.Equals(item.GetMetadata("Isolated"), "true", StringComparison.OrdinalIgnoreCase);
            set => Change("Isolated", value ? "true" : null);
        }

        public string Aliases {
            get => item.GetMetadata("Aliases") ?? "global";
            set => Change("Aliases", string.IsNullOrEmpty(value) || value == "global" ? null : value);
        }

        /// <summary>
        /// 1 for an assembly, 2 for a COM library, 3 for a project.
        /// </summary>
        public uint RefType => IsProject ? 3u : Type == prjReferenceType.prjReferenceTypeActiveX ? 2u : 1u;

        public bool AutoReferenced => false;

        /// <summary>
        /// Whether the file can be found: the project file, or the HintPath (references by name are assumed
        /// to come from the framework).
        /// </summary>
        public bool Resolved => IsProject || item.GetMetadata("HintPath") is null || project.FileSystem.FileExists(SolutionPaths.ToUPath(Path));

        void Change(string metadata, string? value) {
            if (item.GetMetadata(metadata) == value) {
                return;
            }
            item.SetMetadata(metadata, value);
            project.OnReferencesChanged();
            project.ProjectEventsObject.References.RaiseChanged(this);
        }

        public override string ToString() => Name;
    }

    /// <summary>
    /// The analyzers of a project (Analyzer items): paths of analyzer assemblies.
    /// </summary>
    sealed class ProjectAnalyzerReferences : AnalyzerReferences {
        readonly Project project;

        public ProjectAnalyzerReferences(Project project) => this.project = project;

        IEnumerable<string> Paths => project.Model.ItemsOfType(ProjectItemTypes.Analyzer)
            .Select(x => SolutionPaths.Resolve(project.ProjectDirectory, x.Include).ToString());

        public void Add(string bstrPath) {
            string relative = SolutionPaths.MakeRelative(project.ProjectDirectory, SolutionPaths.Resolve(project.ProjectDirectory, bstrPath));
            if (project.Model.FindByInclude(relative, x => x.ItemType == ProjectItemTypes.Analyzer) is null) {
                project.Model.Items.Add(new ProjectModelItem(ProjectItemTypes.Analyzer, relative));
                project.OnReferencesChanged();
            }
        }

        public void Remove(string bstrPath) {
            string relative = SolutionPaths.MakeRelative(project.ProjectDirectory, SolutionPaths.Resolve(project.ProjectDirectory, bstrPath));
            if (project.Model.FindByInclude(relative, x => x.ItemType == ProjectItemTypes.Analyzer) is { } item) {
                project.Model.Items.Remove(item);
                project.OnReferencesChanged();
            }
        }

        /// <summary>
        /// Gets an analyzer path by its 1-based index.
        /// </summary>
        /// <exception cref="ArgumentException">The index is not valid.</exception>
        public string Item(object index) {
            string[] paths = Paths.ToArray();
            if (index is int i && i >= 1 && i <= paths.Length) {
                return paths[i - 1];
            }
            throw new ArgumentException($"There is no analyzer '{index}'", nameof(index));
        }

        public System.Collections.IEnumerator GetEnumerator() => Paths.ToList().GetEnumerator();

        public DTE DTE => project.DTE;
        public object Parent => project;
        public EnvDTE.Project ContainingProject => project;
        public int Count => Paths.Count();
    }

    /// <summary>
    /// The NuGet packages of a project (PackageReference items). They are recorded only: there is no network
    /// to restore them from.
    /// </summary>
    sealed class ProjectPackageReferences : PackageReferences {
        readonly Project project;

        public ProjectPackageReferences(Project project) => this.project = project;

        ProjectModelItem? Find(string name) => project.Model.FindByInclude(name, x => x.ItemType == ProjectItemTypes.PackageReference);

        /// <summary>
        /// Adds a package, or changes its version and metadata.
        /// </summary>
        public void AddOrUpdate(string bstrName, string bstrVersion, Array pbstrMetadataElements, Array pbstrMetadataValues) {
            ProjectModelItem? item = Find(bstrName);
            if (item is null) {
                item = new ProjectModelItem(ProjectItemTypes.PackageReference, bstrName);
                project.Model.Items.Add(item);
            }
            item.SetMetadata("Version", string.IsNullOrEmpty(bstrVersion) ? null : bstrVersion);
            if (pbstrMetadataElements is not null && pbstrMetadataValues is not null) {
                for (int i = 0; i < pbstrMetadataElements.Length && i < pbstrMetadataValues.Length; i++) {
                    if (pbstrMetadataElements.GetValue(i) is string name) {
                        item.SetMetadata(name, pbstrMetadataValues.GetValue(i) as string);
                    }
                }
            }
            project.OnReferencesChanged();
        }

        public void Remove(string bstrName) {
            if (Find(bstrName) is { } item) {
                project.Model.Items.Remove(item);
                project.OnReferencesChanged();
            }
        }

        /// <summary>
        /// Gets the version of a package and the metadata asked for (all of it when <paramref name="parrbstrDesiredMetadata"/> is empty).
        /// </summary>
        /// <returns>True if the project has the package.</returns>
        public bool TryGetReference(string bstrName, Array parrbstrDesiredMetadata, out string pbstrVersion, out Array pbstrMetadataElements, out Array pbstrMetadataValues) {
            ProjectModelItem? item = Find(bstrName);
            pbstrVersion = item?.GetMetadata("Version") ?? string.Empty;
            if (item is null) {
                pbstrMetadataElements = Array.Empty<string>();
                pbstrMetadataValues = Array.Empty<string>();
                return false;
            }
            string[] wanted = parrbstrDesiredMetadata is { Length: > 0 }
                ? parrbstrDesiredMetadata.Cast<object>().OfType<string>().ToArray()
                : item.Metadata.Keys.Where(x => !string.Equals(x, "Version", StringComparison.OrdinalIgnoreCase)).ToArray();
            string[] names = wanted.Where(x => item.GetMetadata(x) is not null).ToArray();
            pbstrMetadataElements = names;
            pbstrMetadataValues = names.Select(x => item.GetMetadata(x)!).ToArray();
            return true;
        }

        public DTE DTE => project.DTE;
        public object Parent => project;
        public EnvDTE.Project ContainingProject => project;

        /// <summary>
        /// The names of the packages.
        /// </summary>
        public Array InstalledPackages => project.Model.ItemsOfType(ProjectItemTypes.PackageReference).Select(x => x.Include).ToArray();
    }

    /// <summary>
    /// The events of a project (VSProject.Events).
    /// </summary>
    sealed class ProjectEvents : VSProjectEvents2 {
        public ProjectEvents(ImportsEvents importsEvents) => ImportsEvents = importsEvents;

        public ProjectReferencesEvents References { get; } = new();
        public ReferencesEvents ReferencesEvents => References;
        public BuildManagerEvents BuildManagerEvents { get; } = new BuildManagerEventsImpl();
        public ImportsEvents ImportsEvents { get; }
        public VSLangProjWebReferencesEvents VSLangProjWebReferencesEvents { get; } = new ProjectWebReferencesEvents();
    }

    sealed class ProjectReferencesEvents : ReferencesEvents {
        public event _dispReferencesEvents_ReferenceAddedEventHandler? ReferenceAdded;
        public event _dispReferencesEvents_ReferenceRemovedEventHandler? ReferenceRemoved;
        public event _dispReferencesEvents_ReferenceChangedEventHandler? ReferenceChanged;

        internal void RaiseAdded(Reference reference) => ReferenceAdded?.Invoke(reference);
        internal void RaiseRemoved(Reference reference) => ReferenceRemoved?.Invoke(reference);
        internal void RaiseChanged(Reference reference) => ReferenceChanged?.Invoke(reference);
    }

    /// <summary>
    /// Web reference events never fire: web references cannot be added offline.
    /// </summary>
    sealed class ProjectWebReferencesEvents : VSLangProjWebReferencesEvents {
#pragma warning disable CS0067
        public event _dispVSLangProjWebReferencesEvents_OnAfterWebReferenceAddedEventHandler? OnAfterWebReferenceAdded;
        public event _dispVSLangProjWebReferencesEvents_OnBeforeWebReferenceRemovedEventHandler? OnBeforeWebReferenceRemoved;
        public event _dispVSLangProjWebReferencesEvents_OnWebReferenceChangedEventHandler? OnWebReferenceChanged;
#pragma warning restore CS0067
    }

    /// <summary>
    /// The globals of a project. A variable lives in memory until it is marked as persisting; then it is kept
    /// in <see cref="ProjectModel.Globals"/> and saved with the project file.
    /// </summary>
    sealed class ProjectGlobals : Globals {
        readonly Project project;
        readonly Dictionary<string, object?> transient = new(StringComparer.OrdinalIgnoreCase);

        public ProjectGlobals(Project project) => this.project = project;

        public object this[string VariableName] {
            get {
                if (transient.TryGetValue(VariableName, out object? value)) {
                    return value!;
                }
                return project.Model.Globals.TryGetValue(VariableName, out string? persisted) ? persisted : null!;
            }
            set {
                if (project.Model.Globals.ContainsKey(VariableName)) {
                    project.Model.Globals[VariableName] = Convert.ToString(value) ?? string.Empty;
                    project.IsDirty = true;
                } else {
                    transient[VariableName] = value;
                }
            }
        }

        public bool get_VariablePersists(string VariableName) => project.Model.Globals.ContainsKey(VariableName);

        /// <summary>
        /// Moves a variable into or out of the project file.
        /// </summary>
        /// <exception cref="ArgumentException">The variable does not exist.</exception>
        public void set_VariablePersists(string VariableName, bool pVal) {
            if (pVal == get_VariablePersists(VariableName)) {
                return;
            }
            if (pVal) {
                if (!transient.TryGetValue(VariableName, out object? value)) {
                    throw new ArgumentException($"The variable '{VariableName}' does not exist", nameof(VariableName));
                }
                transient.Remove(VariableName);
                project.Model.Globals[VariableName] = Convert.ToString(value) ?? string.Empty;
            } else {
                transient[VariableName] = project.Model.Globals[VariableName];
                project.Model.Globals.Remove(VariableName);
            }
            project.IsDirty = true;
        }

        public bool get_VariableExists(string Name) => transient.ContainsKey(Name) || project.Model.Globals.ContainsKey(Name);
        public DTE DTE => project.DTE;
        public object Parent => project;
        public object VariableNames => transient.Keys.Concat(project.Model.Globals.Keys).Distinct(StringComparer.OrdinalIgnoreCase).Cast<object>().ToArray();
    }
}
