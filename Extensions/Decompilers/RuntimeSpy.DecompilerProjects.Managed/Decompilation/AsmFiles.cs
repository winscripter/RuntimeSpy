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
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Zio;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// Finds the files on the VM disk that decompiling an assembly needs.
    /// </summary>
    static class AsmFiles {
        /// <summary>
        /// What each file refers to, by its version, so that opening something else does not read everything again.
        /// </summary>
        static readonly ConditionalWeakTable<IFileSystem, ConcurrentDictionary<string, MissingAssembly[]>> known = [];

        /// <summary>
        /// Gets several assemblies, and all assemblies they refer to, directly or not, without symbols and documentation.
        /// Those that are missing or damaged are left out.
        /// </summary>
        /// <param name="fileSystem">The file system of the VM.</param>
        /// <param name="assemblies">The paths of the assemblies. References are looked for as <see cref="Collect"/> does.</param>
        /// <returns>The files.</returns>
        public static IReadOnlyList<DecompilerFile> CollectAssemblies(IFileSystem fileSystem, IEnumerable<UPath> assemblies) {
            UPath[] roots = [.. assemblies.Distinct()];
            List<DecompilerFile> files = [];
            HashSet<UPath> seen = [];
            Queue<UPath> pending = new(roots);
            while (pending.TryDequeue(out UPath path)) {
                if (!seen.Add(path) || !fileSystem.FileExists(path)) {
                    continue;
                }
                MissingAssembly[] references;
                try {
                    references = ReferencesOf(fileSystem, path);
                } catch (Exception ex) when (ex is IOException or BadImageFormatException or MetadataFileNotSupportedException) {
                    continue;
                }
                files.Add(new DecompilerFile(fileSystem, path));
                foreach (MissingAssembly reference in references) {
                    if (Find(fileSystem, reference.Name, roots) is UPath found) {
                        pending.Enqueue(found);
                    }
                }
            }
            return files;
        }

        /// <summary>
        /// Gets an assembly, the PDB and XML documentation next to it, and the assemblies it refers to, directly or
        /// not. The direct ones come with their documentation. References are looked for among the assemblies of the
        /// project, in the folders of all of them, and among the reference assemblies of the IDE.
        /// Without the missing ones, the code just gets less accurate.
        /// </summary>
        /// <param name="fileSystem">The file system of the VM.</param>
        /// <param name="assembly">The path of the assembly.</param>
        /// <param name="projectAssemblies">The paths of the assemblies of the project.</param>
        /// <returns>The files, and the assemblies that were not found.</returns>
        /// <exception cref="IOException">The assembly could not be read.</exception>
        public static (IReadOnlyList<DecompilerFile> Files, IReadOnlyList<MissingAssembly> Missing) Collect(IFileSystem fileSystem, UPath assembly, IEnumerable<UPath> projectAssemblies) {
            UPath[] assemblies = [assembly, .. projectAssemblies.Where(x => x != assembly)];
            List<DecompilerFile> files = [new DecompilerFile(fileSystem, assembly)];
            foreach (string extension in new[] { ".pdb", ".xml" }) {
                UPath file = assembly.ChangeExtension(extension);
                if (fileSystem.FileExists(file)) {
                    files.Add(new DecompilerFile(fileSystem, file));
                }
            }

            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase) { assembly.GetNameWithoutExtension()! };
            List<MissingAssembly> missing = [];
            Queue<MissingAssembly> pending = new(ReferencesOf(fileSystem, assembly));
            while (pending.TryDequeue(out MissingAssembly? wanted)) {
                if (!seen.Add(wanted.Name)) {
                    continue;
                }
                if (Find(fileSystem, wanted.Name, assemblies) is not UPath path) {
                    missing.Add(wanted);
                    continue;
                }
                MissingAssembly[] references;
                try {
                    references = ReferencesOf(fileSystem, path);
                } catch (Exception ex) when (ex is IOException or BadImageFormatException or MetadataFileNotSupportedException) {
                    missing.Add(wanted);    // the file is not an assembly after all
                    continue;
                }
                files.Add(new DecompilerFile(fileSystem, path));
                // The documentation of what the code uses, for the mouse. Indirect references are rarely in the code.
                UPath documentation = path.ChangeExtension(".xml");
                if (wanted.RequiredBy == assembly.GetName() && fileSystem.FileExists(documentation)) {
                    files.Add(new DecompilerFile(fileSystem, documentation));
                }
                foreach (MissingAssembly reference in references) {
                    pending.Enqueue(reference);
                }
            }
            return (files, missing);
        }

        /// <summary>
        /// Gets the reference assemblies of the IDE that an assembly refers to directly, and that are not in the project yet.
        /// </summary>
        /// <param name="fileSystem">The file system of the VM.</param>
        /// <param name="assembly">The path of the assembly.</param>
        /// <param name="projectAssemblies">The paths of the assemblies of the project.</param>
        /// <returns>Their paths.</returns>
        public static IReadOnlyList<UPath> FindReferenceAssemblies(IFileSystem fileSystem, UPath assembly, IEnumerable<UPath> projectAssemblies) {
            UPath[] assemblies = [assembly, .. projectAssemblies.Where(x => x != assembly)];
            return [.. ReferencesOf(fileSystem, assembly)
                .Select(x => Find(fileSystem, x.Name, assemblies))
                .OfType<UPath>()
                .Where(x => x.GetDirectory() == ReferenceAssemblies.Folder && !assemblies.Contains(x))
                .Distinct()];
        }

        static UPath? Find(IFileSystem fileSystem, string name, UPath[] assemblies) {
            // The name comes from the assembly, so it can be anything, such as a path.
            if (name.Length == 0 || name.AsSpan().IndexOfAny("/\\:*?\"<>|\0") >= 0) {
                return null;
            }
            foreach (UPath path in assemblies) {
                if (string.Equals(path.GetNameWithoutExtension(), name, StringComparison.OrdinalIgnoreCase)) {
                    return path;
                }
            }
            // The reference assemblies come last: what is next to the user's assemblies is what those were made for.
            foreach (UPath folder in assemblies.Select(x => x.GetDirectory()).Where(x => x != ReferenceAssemblies.Folder).Distinct().Append(ReferenceAssemblies.Folder)) {
                foreach (string extension in new[] { ".dll", ".exe" }) {
                    UPath path = folder / (name + extension);
                    if (fileSystem.FileExists(path)) {
                        return path;
                    }
                }
            }
            return null;
        }

        static MissingAssembly[] ReferencesOf(IFileSystem fileSystem, UPath path) {
            string version = new DecompilerFile(fileSystem, path).Version;
            ConcurrentDictionary<string, MissingAssembly[]> read = known.GetOrCreateValue(fileSystem);
            if (!read.TryGetValue(version, out MissingAssembly[]? references)) {
                using MetadataFile file = AsmTree.ReadMetadata(fileSystem, path);
                references = [.. file.AssemblyReferences.Select(x => new MissingAssembly(x.Name, x.Version, path.GetName()))];
                read[version] = references;
            }
            return references;
        }
    }
}
