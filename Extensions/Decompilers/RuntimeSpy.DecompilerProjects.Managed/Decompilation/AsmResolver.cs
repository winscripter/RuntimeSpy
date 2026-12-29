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

using ICSharpCode.Decompiler.DebugInfo;
using ICSharpCode.Decompiler.Documentation;
using ICSharpCode.Decompiler.Metadata;
using ICSharpCode.ILSpyX.PdbProvider;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// The files a decompilation works with, all in memory: the decompiler does not touch any file system.
    /// Assemblies are found by their file name.
    /// </summary>
    sealed class AsmResolver : IAssemblyResolver {
        readonly Dictionary<string, byte[]> contents = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, PEFile?> assemblies = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, IDocumentationProvider?> documentation = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Changes when files are added or replaced.
        /// </summary>
        public int Version { get; private set; }

        /// <summary>
        /// Adds a file, or replaces it.
        /// </summary>
        public void Add(string path, byte[] content) {
            Version++;
            contents[path] = content;
            assemblies.Remove(path);
            documentation.Remove(path);
        }

        /// <summary>
        /// Gets an assembly by its path.
        /// </summary>
        /// <exception cref="FileNotFoundException">The file was not added.</exception>
        /// <exception cref="BadImageFormatException">The file is not an executable file.</exception>
        /// <exception cref="MetadataFileNotSupportedException">The file is not a .NET assembly.</exception>
        public PEFile Open(string path) {
            if (assemblies.TryGetValue(path, out PEFile? open) && open is not null) {
                return open;
            }
            if (!contents.TryGetValue(path, out byte[]? content)) {
                throw new FileNotFoundException($"'{path}' was not found.", path);
            }
            PEFile file = new(path, new MemoryStream(content, false), PEStreamOptions.PrefetchEntireImage);
            assemblies[path] = file;
            contents[path] = [];        // the PEFile has its own copy
            return file;
        }

        public MetadataFile? Resolve(IAssemblyReference reference) => Find(reference.Name);

        public MetadataFile? ResolveModule(MetadataFile mainModule, string moduleName) => Find(Path.GetFileNameWithoutExtension(moduleName));

        public Task<MetadataFile?> ResolveAsync(IAssemblyReference reference) => Task.FromResult(Resolve(reference));
        public Task<MetadataFile?> ResolveModuleAsync(MetadataFile mainModule, string moduleName) => Task.FromResult(ResolveModule(mainModule, moduleName));
        public IDisposable? BeginSnapshot() => null;

        /// <summary>
        /// Gets the symbols of an assembly: those inside it, or those of the PDB next to it if they belong to this
        /// build. Only portable PDBs are supported.
        /// </summary>
        /// <returns>The symbols, or null if there are none.</returns>
        public IDebugInfoProvider? GetSymbols(PEFile file) {
            try {
                foreach (DebugDirectoryEntry entry in file.Reader.ReadDebugDirectory()) {
                    if (entry.Type == DebugDirectoryEntryType.EmbeddedPortablePdb && !DebugInfoUtils.IsEmbeddedPortablePdbTooLarge(file.Reader, entry)) {
                        return new PortableDebugInfoProvider(file.FileName, file.Reader.ReadEmbeddedPortablePdbDebugDirectoryData(entry));
                    }
                }

                string path = Path.ChangeExtension(file.FileName, ".pdb");
                if (contents.TryGetValue(path, out byte[]? pdb) && pdb.AsSpan().StartsWith("BSJB"u8)) {
                    MetadataReaderProvider provider = MetadataReaderProvider.FromPortablePdbStream(new MemoryStream(pdb, false));
                    if (IsMatch(file, provider.GetMetadataReader())) {
                        return new PortableDebugInfoProvider(file.FileName, provider, MetadataReaderOptions.Default, path);
                    }
                }
            } catch (Exception ex) when (ex is BadImageFormatException or IOException or InvalidDataException) {
                // Broken symbols are no reason not to decompile.
            }
            return null;
        }

        /// <summary>
        /// Gets the XML documentation next to an assembly. It is kept, as opening a large file takes a while.
        /// </summary>
        /// <returns>The documentation, or null if there is none.</returns>
        public IDocumentationProvider? GetDocumentation(PEFile file) => GetDocumentation(file.FileName);

        /// <param name="assemblyPath">The path of the assembly.</param>
        /// <inheritdoc cref="GetDocumentation(PEFile)"/>
        public IDocumentationProvider? GetDocumentation(string assemblyPath) {
            string path = Path.ChangeExtension(assemblyPath, ".xml");
            if (documentation.TryGetValue(path, out IDocumentationProvider? known)) {
                return known;
            }
            if (!contents.TryGetValue(path, out byte[]? xml)) {
                return null;
            }
            IDocumentationProvider? provider = XmlDocs.TryOpen(xml);
            try {
                provider ??= new XmlDocumentationProvider(path, _ => new MemoryStream(xml, false));
            } catch (Exception ex) when (ex is XmlException or IOException or InvalidDataException) {
                // some other XML file
            }
            documentation[path] = provider;
            return provider;
        }

        // The symbols of another build would give locals the wrong names.
        static bool IsMatch(PEFile file, MetadataReader pdb) {
            if (pdb.DebugMetadataHeader is not DebugMetadataHeader header) {
                return false;
            }
            BlobContentId id = new(header.Id);
            return file.Reader.ReadDebugDirectory().Any(x => x.Type == DebugDirectoryEntryType.CodeView
                && x.Stamp == id.Stamp
                && file.Reader.ReadCodeViewDebugDirectoryData(x).Guid == id.Guid);
        }

        MetadataFile? Find(string name) {
            foreach (string path in contents.Keys) {
                if (Path.GetExtension(path).ToLowerInvariant() is not (".dll" or ".exe")
                    || !string.Equals(Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase)) {
                    continue;
                }
                if (assemblies.TryGetValue(path, out PEFile? known)) {
                    return known;
                }
                try {
                    return Open(path);
                } catch (Exception ex) when (ex is BadImageFormatException or MetadataFileNotSupportedException) {
                    assemblies[path] = null;
                    return null;
                }
            }
            return null;
        }
    }
}
