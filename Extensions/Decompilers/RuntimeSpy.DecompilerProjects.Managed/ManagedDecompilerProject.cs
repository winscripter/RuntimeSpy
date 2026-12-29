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

using ICSharpCode.Decompiler.Metadata;
using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.DecompilerProjects.Managed.Decompilation;
using RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis;
using RuntimeSpy.ProjectSystem.Core;
using RuntimeSpy.UI.Razor.Iron;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Zio;

namespace RuntimeSpy.DecompilerProjects.Managed {
    public sealed partial class ManagedDecompilerProject : Project, IAnalyzerSource {
        /// <summary>
        /// The extension of the project file, without the dot.
        /// </summary>
        public const string FileExtension = "rsdecomp";

        readonly DecompilerService decompiler;
        AssembliesNode? assembliesNode;

        public ManagedDecompilerProject(UPath projectFile, IFileSystem fileSystem, IProjectSystemUtilityService utilityService, DecompilerService decompiler, string? templatePath = null)
            : base(projectFile, fileSystem, utilityService, templatePath) {
            this.decompiler = decompiler;
        }

        protected override Task<bool> BuildAsync(ProjectBuildRequest request, CancellationToken cancellationToken) {
            IVsOutputWindowPane? pane = request.OutputPane;
            if (pane is not null) {
                if (pane.Activate() >= 0) {
                    pane.Clear();
                    pane.SetName("Decompilation Progress");
                    pane.OutputString("Initializing decompiler...");
                }
            }
            return Task.FromResult(false);
        }

        protected override void OnHierarchyBuilt() {
            Hierarchy.AddItem(HierarchyNode, new DecompilerSettingsNode(DecompilerModel.DecompilerSettings, ProjectFile, UtilityService, () => IsDirty = true));
            assembliesNode = Hierarchy.AddItem(HierarchyNode, new AssembliesNode(BrowseForAssembly, AddAssemblies, CopyAssemblies) { IsExpanded = true });
            
            foreach (string path in DecompilerModel.Assemblies) {
                AddAssemblyNode(path);
            }
        }

        /// <summary>
        /// Adds an assembly to the project, and the reference assemblies it needs. Does nothing if it is there already.
        /// </summary>
        /// <param name="path">The full path of the assembly on the VM disk.</param>
        public void AddAssembly(string path) {
            if (DecompilerModel.Assemblies.Contains(path, StringComparer.OrdinalIgnoreCase)) {
                return;
            }

            if (!ContainsPEManagedMetadata(path)) {
                // If the assembly isn't a .NET assembly (but rather a C/C++ exe/dll for example),
                // then we can't decompile it.
                _ = IronMessageBox.ShowAsync(
                    """
                    This PE file doesn't contain any managed metadata and thus cannot be decompiled.  Possible reasons:
                        - It may be targeting NativeAOT
                        - A different programming language that compiles directly to machine code was used to compile this program (such as C, C++, Rust, etc).
                    """,
                    "RuntimeSpy",
                    IronMessageBoxButtons.OK,
                    IronMessageBoxIcon.Error);
                return;
            }

            DecompilerModel.Assemblies.Add(path);
            IsDirty = true;
            AddAssemblyNode(path);

            try {
                foreach (UPath reference in AsmFiles.FindReferenceAssemblies(FileSystem, path, DecompilerModel.Assemblies.Select(x => new UPath(x)))) {
                    DecompilerModel.Assemblies.Add(reference.FullName);
                    AddAssemblyNode(reference.FullName);
                }
            } catch (Exception ex) when (ex is IOException or BadImageFormatException or MetadataFileNotSupportedException) {
                // A damaged assembly. Opening it shows the error.
            }
        }

        bool ContainsPEManagedMetadata(string filePath) {
            using var stream = FileSystem.OpenFile(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            return ContainsPEManagedMetadata(stream);
        }

        static bool ContainsPEManagedMetadata(Stream stream) {
            try {
                using var peReader = new PEReader(stream);

                if (!peReader.HasMetadata)
                    return false;

                return peReader.PEHeaders.CorHeader is not null;
            } catch (BadImageFormatException) {
                return false;       // not a PE file at all
            }
        }

        void RemoveAssembly(AssemblyNode node, string path) {
            DecompilerModel.Assemblies.Remove(path);
            IsDirty = true;
            Hierarchy.RemoveItem(node);
        }

        void AddAssemblyNode(string path) {
            Hierarchy.AddItem(assembliesNode!, new AssemblyNode(path, FileSystem, (handle, name, language, newTab) => DecompileAsync(path, handle, name, language, newTab), (handle, name) => decompiler.AnalyzeAsync(this, path, MetadataTokens.GetToken(handle), name), () => ViewMissingAssembliesAsync(path), x => RemoveAssembly(x, path)));
        }

        void BrowseForAssembly() => BrowseForAssembly(() => { });

        void BrowseForAssembly(Action added) {
            // Despite its name, this picks any file.
            UtilityService.ShowBrowseForProject("Add Assembly", ProjectDirectory.FullName, Guid.Empty, path => {
                AddAssembly(path);
                added();
            });
        }

        Task ViewMissingAssembliesAsync(string path) {
            return decompiler.ShowMissingAssembliesAsync(new UPath(path).GetName(), () => CollectFiles(path).Missing, BrowseForAssembly);
        }

        (IReadOnlyList<DecompilerFile> Files, IReadOnlyList<MissingAssembly> Missing) CollectFiles(string path) {
            return AsmFiles.Collect(FileSystem, path, DecompilerModel.Assemblies.Select(x => new UPath(x)).Where(FileSystem.FileExists));
        }

        Task DecompileAsync(string path, EntityHandle handle, string name, DecompilationLanguage language, bool newTab) {
            return decompiler.OpenAsync(CreateTarget(path, MetadataTokens.GetToken(handle), name, language), newTab);
        }

        DecompilationTarget CreateTarget(string path, int token, string name, DecompilationLanguage language, int revealToken = 0, (string Path, int Token)? revealUse = null) {
            string settings = DecompilerModel.DecompilerSettings.SaveToXml2().ToString();
            // With other settings or assemblies the code is different, so a tab that shows the old code does not count.
            int inputs = HashCode.Combine(settings, string.Join('|', DecompilerModel.Assemblies));
            return new DecompilationTarget {
                Id = $"decompiled:{ProjectFile}|{path}|{token:X8}|{language}|{inputs:X8}",
                Name = name,
                Language = language,
                CreateRequest = () => {
                    (IReadOnlyList<DecompilerFile> files, IReadOnlyList<MissingAssembly> missing) = CollectFiles(path);
                    return new DecompilationRequest(path, token, language, settings, files, missing);
                },
                Follow = (reference, tab, newTab) => {
                    string target = AsmSignatures.GetTitle(FileSystem, reference.Path, MetadataTokens.EntityHandle(reference.OpenToken));
                    return decompiler.OpenAsync(CreateTarget(reference.Path, reference.OpenToken, target, language, reference.Token), newTab, tab);
                },
                Analyze = reference => decompiler.AnalyzeAsync(this, reference.Path, reference.Token,
                    AsmSignatures.GetTitle(FileSystem, reference.Path, MetadataTokens.EntityHandle(reference.Token))),
                RevealToken = revealToken,
                RevealUse = revealUse
            };
        }

        async Task<AnalysisResult> IAnalyzerSource.AnalyzeAsync(string path, int token, AnalysisKind kind, Action<string> reportStep, CancellationToken cancellationToken) {
            reportStep("Finding referenced assemblies...");
            await Task.Delay(1, cancellationToken);     // lets the browser draw that
            // What the user added comes before the reference assemblies of the IDE.
            UPath[] scope = [.. DecompilerModel.Assemblies.Select(x => new UPath(x)).Where(FileSystem.FileExists)
                .OrderBy(x => x.GetDirectory() == ReferenceAssemblies.Folder)];
            IReadOnlyList<DecompilerFile> files = AsmFiles.CollectAssemblies(FileSystem, scope.Prepend(path));
            HashSet<string> found = [.. files.Select(x => x.Path)];
            return await decompiler.RunAsync(new AnalysisRequest(path, token, kind, [.. scope.Select(x => x.FullName).Where(found.Contains)], files), reportStep, cancellationToken);
        }

        Task IAnalyzerSource.OpenAsync(AnalyzedItem item, AnalyzedItem? use, bool newTab) {
            string title = AsmSignatures.GetTitle(FileSystem, item.Path, MetadataTokens.EntityHandle(item.OpenToken));
            return decompiler.OpenAsync(CreateTarget(item.Path, item.OpenToken, title, DecompilationLanguage.CSharp, item.Token, use is null ? null : (use.Path, use.Token)), newTab);
        }

        public override string Kind => Guids.PROJECT_GUID;

        ManagedDecompilerProjectModel DecompilerModel => (ManagedDecompilerProjectModel)Model;

        protected override ProjectModel LoadModel() => ManagedDecompilerProjectFile.Read(FileSystem, ProjectFile);
        protected override void SaveModel(ProjectModel model) => ManagedDecompilerProjectFile.Write(FileSystem, ProjectFile, (ManagedDecompilerProjectModel)model);
    }
}
