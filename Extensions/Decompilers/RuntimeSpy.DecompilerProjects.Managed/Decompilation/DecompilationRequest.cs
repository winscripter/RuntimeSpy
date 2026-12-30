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

using RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis;
using RuntimeSpy.ProjectSystem.Core;
using System.Reflection.Metadata;
using Zio;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    public enum DecompilationLanguage {
        CSharp,
        IL
    }

    /// <summary>
    /// A file of the VM disk that a decompilation may need. It is read only when it is asked for.
    /// </summary>
    public sealed class DecompilerFile {
        readonly IFileSystem fileSystem;

        public DecompilerFile(IFileSystem fileSystem, UPath path) {
            this.fileSystem = fileSystem;
            Path = path.FullName;
            Version = $"{Path}|{fileSystem.GetFileLength(path)}|{fileSystem.GetLastWriteTime(path).Ticks}";
        }

        public string Path { get; }

        /// <summary>
        /// Differs when the file has changed.
        /// </summary>
        public string Version { get; }

        public byte[] Read() => fileSystem.ReadAllBytes(Path);
    }

    /// <summary>
    /// An assembly that is referred to, but was not found.
    /// </summary>
    /// <param name="Name">Its name, without the extension.</param>
    /// <param name="Version">The version that was asked for, or null if it is not known.</param>
    /// <param name="RequiredBy">The name of the assembly that refers to it, the first one if there are several.</param>
    public sealed record MissingAssembly(string Name, Version? Version, string RequiredBy);

    /// <summary>
    /// What to decompile, and how.
    /// </summary>
    /// <param name="AssemblyPath">The path of the assembly, which is one of <paramref name="Files"/>.</param>
    /// <param name="Token">The metadata token of the type or member, or of the assembly for its attributes.</param>
    /// <param name="Language">The language to write.</param>
    /// <param name="Settings">The XML of <see cref="DecompilerSettings2.SaveToXml2"/>.</param>
    /// <param name="Files">The assembly, its symbols and documentation, and the assemblies it refers to.</param>
    /// <param name="Missing">The assemblies it refers to that were not found.</param>
    public sealed record DecompilationRequest(string AssemblyPath, int Token, DecompilationLanguage Language, string Settings, IReadOnlyList<DecompilerFile> Files, IReadOnlyList<MissingAssembly> Missing);

    /// <summary>
    /// Where decompilations run.
    /// </summary>
    public interface IDecompilerEngine {
        /// <summary>
        /// Decompiles something.
        /// </summary>
        /// <param name="request">What to decompile.</param>
        /// <param name="reportStep">Called with a short text for the user when a new step begins.</param>
        /// <param name="cancellationToken">Stops the work.</param>
        /// <returns>The code.</returns>
        Task<DecompiledCode> DecompileAsync(DecompilationRequest request, Action<string> reportStep, CancellationToken cancellationToken);

        /// <summary>
        /// Finds out something about a type or member.
        /// </summary>
        /// <param name="request">What to find out.</param>
        /// <param name="reportStep">Called with a short text for the user when a new step begins.</param>
        /// <param name="cancellationToken">Stops the work.</param>
        /// <returns>What was found.</returns>
        Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, Action<string> reportStep, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Decompiles a type or member, or the attributes of an assembly.
    /// </summary>
    /// <param name="handle">What to decompile.</param>
    /// <param name="title">Its name, for the tab.</param>
    /// <param name="language">The language to write.</param>
    /// <param name="newTab">Whether to use a new tab, instead of the one all decompilations share.</param>
    delegate Task DecompileAction(EntityHandle handle, string title, DecompilationLanguage language, bool newTab);

    /// <summary>
    /// Shows a type or member in the Analyzer window.
    /// </summary>
    /// <param name="handle">The type or member.</param>
    /// <param name="title">Its name.</param>
    delegate Task AnalyzeAction(EntityHandle handle, string title);

    /// <summary>
    /// An assembly the tree shows, and what its nodes call to decompile or analyze themselves.
    /// </summary>
    sealed class AsmSource {
        public AsmSource(ICSharpCode.Decompiler.Metadata.MetadataFile file, DecompileAction decompile, AnalyzeAction analyze) {
            File = file;
            Decompile = decompile;
            Analyze = analyze;
        }

        public ICSharpCode.Decompiler.Metadata.MetadataFile File { get; }
        public DecompileAction Decompile { get; }
        public AnalyzeAction Analyze { get; }

        /// <summary>
        /// Gets the context menu commands of a type or member.
        /// </summary>
        public IEnumerable<HierarchyNodeCommand> GetCommands(EntityHandle handle, string title) {
            return GetCommands(Decompile, handle, title).Append(new HierarchyNodeCommand("Analyze", () => Analyze(handle, title)));
        }

        /// <summary>
        /// Gets the context menu commands of something that can be decompiled.
        /// </summary>
        public static IEnumerable<HierarchyNodeCommand> GetCommands(DecompileAction decompile, EntityHandle handle, string title) {
            yield return new HierarchyNodeCommand("Decompile to C#", () => decompile(handle, title, DecompilationLanguage.CSharp, newTab: false));
            yield return new HierarchyNodeCommand("Decompile to IL", () => decompile(handle, title, DecompilationLanguage.IL, newTab: false));
            yield return new HierarchyNodeCommand("Decompile in New Tab", () => decompile(handle, title, DecompilationLanguage.CSharp, newTab: true));
            yield return new HierarchyNodeCommand("Decompile to IL in New Tab", () => decompile(handle, title, DecompilationLanguage.IL, newTab: true));
        }
    }
}
