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

using RuntimeSpy.ProjectSystem.Core;
using Zio;

namespace RuntimeSpy.DecompilerProjects.Managed {
    // Files that are dropped on "Assemblies" in Solution Explorer.
    public sealed partial class ManagedDecompilerProject {
        /// <summary>
        /// The folder, next to the project file, for the assemblies that come from the user's computer.
        /// </summary>
        public const string AssembliesFolderName = "Assemblies";

        /// <summary>
        /// Adds assemblies that are on the VM disk. They stay where they are.
        /// </summary>
        /// <param name="paths">The paths of the assemblies.</param>
        /// <exception cref="InvalidOperationException">Some of them are not .NET assemblies. The others were added.</exception>
        public void AddAssemblies(IReadOnlyList<UPath> paths) {
            List<string> rejected = [];
            HashSet<string> added = new(StringComparer.OrdinalIgnoreCase);
            foreach (UPath path in paths.OrderBy(x => IsCompanion(x.GetName()))) {
                string name = path.GetName();
                if (FileSystem.FileExists(path) && ContainsPEManagedMetadata(path.FullName)) {
                    AddAssembly(path.FullName);
                    added.Add(Path.GetFileNameWithoutExtension(name));
                } else if (!IsCompanion(name) || !added.Contains(Path.GetFileNameWithoutExtension(name))) {
                    rejected.Add(name);
                }
            }
            ThrowIfAny(rejected);
        }

        /// <summary>
        /// Copies assemblies into the project, with the PDB and XML files that belong to them, and adds them.
        /// </summary>
        /// <param name="files">The files.</param>
        /// <exception cref="InvalidOperationException">Some of them are not .NET assemblies. The others were added.</exception>
        public void CopyAssemblies(IReadOnlyList<DroppedFile> files) {
            List<string> rejected = [];
            Dictionary<string, UPath> added = new(StringComparer.OrdinalIgnoreCase);     // by name, without the extension
            UPath folder = StoragePaths.FindChild(FileSystem, ProjectDirectory, AssembliesFolderName) ?? ProjectDirectory / AssembliesFolderName;
            foreach (DroppedFile file in files.OrderBy(x => IsCompanion(x.Name))) {
                string name = Path.GetFileNameWithoutExtension(file.Name);
                if (StoragePaths.ValidateName(file.Name) is not null) {
                    rejected.Add(file.Name);
                } else if (IsCompanion(file.Name)) {
                    if ((added.TryGetValue(name, out UPath assembly) ? assembly : FindAssembly(folder, name)) is UPath owner && !owner.IsNull) {
                        string companion = owner.GetNameWithoutExtension() + Path.GetExtension(file.Name);
                        FileSystem.WriteAllBytes(StoragePaths.FindChild(FileSystem, folder, companion) ?? folder / companion, file.Contents);
                    } else {
                        rejected.Add(file.Name);
                    }
                } else if (ContainsPEManagedMetadata(new MemoryStream(file.Contents, false))) {
                    FileSystem.CreateDirectory(folder);
                    UPath path = CopyAssembly(folder, file);
                    AddAssembly(path.FullName);
                    added[name] = path;
                } else {
                    rejected.Add(file.Name);
                }
            }
            ThrowIfAny(rejected);
        }

        // The same file is not copied twice; another one with the same name gets a number.
        UPath CopyAssembly(UPath folder, DroppedFile file) {
            string name = file.Name;
            for (int i = 2; StoragePaths.FindChild(FileSystem, folder, name) is UPath existing; i++) {
                if (FileSystem.FileExists(existing) && FileSystem.ReadAllBytes(existing).AsSpan().SequenceEqual(file.Contents)) {
                    return existing;
                }
                name = $"{Path.GetFileNameWithoutExtension(file.Name)} ({i}){Path.GetExtension(file.Name)}";
            }
            UPath path = folder / name;
            FileSystem.WriteAllBytes(path, file.Contents);
            return path;
        }

        UPath FindAssembly(UPath folder, string name) {
            if (!FileSystem.DirectoryExists(folder)) {
                return default;
            }
            return StoragePaths.FindChild(FileSystem, folder, name + ".dll") ?? StoragePaths.FindChild(FileSystem, folder, name + ".exe") ?? default;
        }

        // The debug symbols and documentation of an assembly, which the decompiler finds next to it.
        static bool IsCompanion(string name) => Path.GetExtension(name).ToLowerInvariant() is ".pdb" or ".xml";

        static void ThrowIfAny(List<string> rejected) {
            if (rejected.Count > 0) {
                throw new InvalidOperationException("These are not .NET assemblies, so they were not added:\n\n    " + string.Join("\n    ", rejected));
            }
        }
    }
}
