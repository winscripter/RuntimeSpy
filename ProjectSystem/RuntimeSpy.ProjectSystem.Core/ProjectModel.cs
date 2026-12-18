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
using System;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Well-known item types (the element names of MSBuild items).
    /// </summary>
    public static class ProjectItemTypes {
        public const string Compile = "Compile";
        public const string None = "None";
        public const string Content = "Content";
        public const string EmbeddedResource = "EmbeddedResource";
        public const string Folder = "Folder";
        public const string Reference = "Reference";
        public const string ProjectReference = "ProjectReference";
        public const string PackageReference = "PackageReference";
        public const string COMReference = "COMReference";
        public const string Analyzer = "Analyzer";
        public const string Using = "Using";

        /// <summary>
        /// Item types that are not files of the project (references, imports...). They are not shown in
        /// the project's hierarchy.
        /// </summary>
        public static bool IsNonFileItem(string itemType) {
            return itemType is Reference or ProjectReference or PackageReference or COMReference or Analyzer or Using
                || string.Equals(itemType, "Import", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// <para>
    ///   An item of a project: a file, a folder, a reference... It has an item type (Compile, None,
    ///   Reference...), an Include (a path relative to the project folder, or a name for references), and
    ///   metadata (Link, DependentUpon, Version, HintPath...).
    /// </para>
    /// </summary>
    public sealed class ProjectModelItem {
        string itemType;
        string include;

        /// <summary>
        /// Creates an item.
        /// </summary>
        /// <param name="itemType">The item type, such as <see cref="ProjectItemTypes.Compile"/>.</param>
        /// <param name="include">The path (relative to the project folder, with either kind of slash) or name.</param>
        /// <param name="isImplicit">True if the item is not written in the project file (SDK default items).</param>
        public ProjectModelItem(string itemType, string include, bool isImplicit = false) {
            Requires.NotNullOrEmpty(itemType, nameof(itemType));
            this.itemType = itemType;
            this.include = Requires.NotNull(include, nameof(include));
            IsImplicit = isImplicit;
        }

        public string ItemType {
            get => itemType;
            set {
                if (itemType != value) {
                    Requires.NotNullOrEmpty(value, nameof(value));
                    itemType = value;
                    IsChanged = true;
                }
            }
        }

        public string Include {
            get => include;
            set {
                if (include != value) {
                    include = Requires.NotNull(value, nameof(value));
                    IsChanged = true;
                }
            }
        }

        public Dictionary<string, string> Metadata { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Whether the item comes from default include rules rather than from the project file.
        /// </summary>
        public bool IsImplicit { get; set; }

        /// <summary>
        /// Set when the item type or Include changed since it was loaded. The format may use it on save.
        /// </summary>
        public bool IsChanged { get; set; }

        /// <summary>
        /// Free for the format that loaded the item, for example the XML element it came from.
        /// </summary>
        public object? Tag { get; set; }

        public string? GetMetadata(string name) => Metadata.TryGetValue(name, out string? value) ? value : null;

        /// <summary>
        /// Sets or (with null) removes a metadata value.
        /// </summary>
        public void SetMetadata(string name, string? value) {
            if (value is null) {
                IsChanged |= Metadata.Remove(name);
            } else if (GetMetadata(name) != value) {
                Metadata[name] = value;
                IsChanged = true;
            }
        }

        public override string ToString() => $"{itemType} {include}";
    }

    /// <summary>
    /// <para>
    ///   What a project file holds, independently of its format: items, properties, configurations and
    ///   platforms, and the automation globals. <see cref="Project"/> works on this model; a subclass reads
    ///   and writes it (see <see cref="MSBuildProject"/>).
    /// </para>
    /// </summary>
    public class ProjectModel {
        public List<ProjectModelItem> Items { get; } = new();

        /// <summary>
        /// Properties that apply to every configuration (RootNamespace, AssemblyName, TargetFramework...).
        /// </summary>
        public Dictionary<string, string> Properties { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The configuration names, such as Debug and Release. Empty means Debug and Release.
        /// </summary>
        public List<string> Configurations { get; } = new();

        /// <summary>
        /// The platform names, such as AnyCPU and x64. Empty means AnyCPU.
        /// </summary>
        public List<string> Platforms { get; } = new();

        /// <summary>
        /// The EnvDTE globals marked as persisting.
        /// </summary>
        public Dictionary<string, string> Globals { get; } = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<string> EffectiveConfigurations => Configurations.Count > 0 ? Configurations : new[] { "Debug", "Release" };

        public IReadOnlyList<string> EffectivePlatforms => Platforms.Count > 0 ? Platforms : new[] { "AnyCPU" };

        public string? GetProperty(string name) => Properties.TryGetValue(name, out string? value) ? value : null;

        public IEnumerable<ProjectModelItem> ItemsOfType(string itemType) => Items.Where(x => string.Equals(x.ItemType, itemType, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// The item with this Include (paths compared without case and with either kind of slash), or null.
        /// </summary>
        public ProjectModelItem? FindByInclude(string include, Func<ProjectModelItem, bool>? filter = null) {
            string wanted = NormalizePath(include);
            return Items.FirstOrDefault(x => string.Equals(NormalizePath(x.Include), wanted, StringComparison.OrdinalIgnoreCase) && (filter is null || filter(x)));
        }

        internal static string NormalizePath(string path) => path.Replace('/', '\\').Trim('\\');
    }
}
