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
using RuntimeSpy.ProjectSystem.Core;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Versioning;
using Zio;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// The module of an assembly in Solution Explorer, with its namespaces, types and members below it. Each level is
    /// created when it is first expanded.
    /// </summary>
    sealed class AsmTree : LazyHierarchyNode {
        readonly AsmSource source;

        public AsmTree(AsmSource source, AssemblyNameFormat format = AssemblyNameFormat.Full) : base(ModuleNameOf(source.File), AsmIcons.Module) {
            this.source = source;
            Caption = FormatModuleName(source.File, format);
            Classes.Add(AsmClasses.MODULE);
        }

        public MetadataFile File => source.File;
        public PEHeader? PEHeader => (File as PEFile)?.Reader.PEHeaders.PEHeader;

        /// <summary>
        /// Reads an assembly, without loading it into RuntimeSpy, so none of its code can run. Only its metadata
        /// is kept in memory: to decompile method bodies, open the file again with PrefetchEntireImage.
        /// </summary>
        /// <param name="fileSystem">The file system of the VM.</param>
        /// <param name="path">The path of the assembly.</param>
        /// <returns>The assembly.</returns>
        /// <exception cref="IOException">The file could not be read.</exception>
        /// <exception cref="BadImageFormatException">The file is not an executable file.</exception>
        /// <exception cref="MetadataFileNotSupportedException">The file is not a .NET assembly.</exception>
        public static MetadataFile ReadMetadata(IFileSystem fileSystem, UPath path) {
            using Stream stream = fileSystem.OpenFile(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return new PEFile(path.FullName, stream, PEStreamOptions.PrefetchMetadata);
        }

        protected override IEnumerable<VSHierarchyNode> CreateChildren() {
            MetadataReader metadata = File.Metadata;
            return metadata.GetTopLevelTypeDefinitions()
                .GroupBy(x => metadata.GetTypeDefinition(x).Namespace)
                .GroupBy(x => metadata.GetString(x.Key), x => x.AsEnumerable())
                .Select(x => new NamespaceNode(source, x.Key, x.SelectMany(types => types).ToArray()));
        }

        /// <summary>
        /// Returns the name of the module of an assembly, followed by the target framework if it is known: "App.dll (.NET 8)".
        /// </summary>
        /// <param name="file">The assembly.</param>
        /// <param name="format">How to format the target framework.</param>
        /// <returns>The display name.</returns>
        public static string FormatModuleName(MetadataFile file, AssemblyNameFormat format = AssemblyNameFormat.Full) {
            string? framework = FormatTargetFramework(file, format);
            string name = ModuleNameOf(file);
            return framework is null ? name : $"{name} ({framework})";
        }

        static string ModuleNameOf(MetadataFile file) => file.Metadata.GetString(file.Metadata.GetModuleDefinition().Name);

        /// <summary>
        /// Returns the target framework of an assembly.
        /// </summary>
        /// <param name="file">The assembly.</param>
        /// <param name="format">How do we want to format it.</param>
        /// <returns>
        /// Display name of the target framework, or null if it is unknown. When the format is full:
        /// <list type="bullet">
        ///   <item>.NET Framework 4.7.2</item>
        ///   <item>.NET Framework 3.5 Client Profile</item>
        ///   <item>.NET Standard 2.1</item>
        ///   <item>.NET 5</item>
        /// </list>
        /// When shortened:
        /// <list type="bullet">
        ///   <item>net472</item>
        ///   <item>net35cp</item>
        ///   <item>netstandard2.1</item>
        ///   <item>net5.0</item>
        /// </list>
        /// </returns>
        public static string? FormatTargetFramework(MetadataFile file, AssemblyNameFormat format = AssemblyNameFormat.Full) {
            string id = file.DetectTargetFrameworkId();
            return string.IsNullOrEmpty(id) ? null : FormatTargetFramework(id, format);
        }

        internal static string FormatTargetFramework(string id, AssemblyNameFormat format) {
            FrameworkName framework;
            try {
                framework = new FrameworkName(id);
            } catch (ArgumentException) {
                return id;      // the attribute can say anything
            }

            Version version = framework.Version;
            bool shortened = format == AssemblyNameFormat.Shortened;
            bool isClientProfile = framework.Profile == "Client";

            switch (framework.Identifier) {
                case ".NETFramework":
                    if (shortened) {
                        // Build is -1 for a version like 4.8.
                        string build = version.Build > 0 ? version.Build.ToString() : "";
                        return $"net{version.Major}{version.Minor}{build}{(isClientProfile ? "cp" : "")}";
                    }
                    return $".NET Framework {version}{(isClientProfile ? " Client Profile" : "")}";

                case ".NETStandard":
                    return shortened
                        ? $"netstandard{version.Major}.{version.Minor}"
                        : $".NET Standard {version.Major}.{version.Minor}";

                case ".NETCoreApp":
                    if (version.Major >= 5) {
                        return shortened
                            ? $"net{version.Major}.0"
                            : $".NET {version.Major}";
                    }

                    return shortened
                        ? $"netcoreapp{version.Major}.{version.Minor}"
                        : $".NET Core {version}";

                default:
                    return framework.FullName;
            }
        }
    }
}
