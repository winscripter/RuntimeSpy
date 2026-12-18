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

using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   A project whose file is an MSBuild project (.csproj, .vbproj, .fsproj...). It reads the items,
    ///   properties, configurations and globals into the <see cref="ProjectModel"/>, and writes changes back
    ///   into the same XML, keeping everything it does not model (imports, targets, conditions, comments).
    /// </para>
    /// <para>
    ///   SDK-style projects (<c>&lt;Project Sdk="..."&gt;</c>) get the SDK's default items, like Visual Studio:
    ///   every file below the project folder is included (Compile for the language's source files,
    ///   EmbeddedResource for .resx, None for the rest; bin, obj, hidden folders, .user and project files
    ///   excluded), unless EnableDefaultItems (or EnableDefaultCompileItems...) is false. Remove and Update
    ///   elements apply to them. Default items are not written to the file; removing one, or changing its item
    ///   type, writes the Remove element Visual Studio would.
    /// </para>
    /// <para>
    ///   Conditions are not evaluated, except that conditioned property groups name the configurations and
    ///   platforms ('$(Configuration)|$(Platform)' == 'Debug|AnyCPU'). Only unconditioned properties are in
    ///   <see cref="ProjectModel.Properties"/>.
    /// </para>
    /// </summary>
    public abstract class MSBuildProject : Project {
        static readonly XNamespace LegacyNamespace = "http://schemas.microsoft.com/developer/msbuild/2003";
        static readonly Regex ConfigurationPlatformCondition = new(@"'\$\(Configuration\)\|\$\(Platform\)'\s*==\s*'([^|']*)\|([^']*)'", RegexOptions.IgnoreCase);
        static readonly Regex ConfigurationCondition = new(@"'\$\(Configuration\)'\s*==\s*'([^']*)'", RegexOptions.IgnoreCase);

        static readonly HashSet<string> ItemAttributes = new(StringComparer.OrdinalIgnoreCase) { "Include", "Exclude", "Remove", "Update", "Condition", "KeepMetadata", "RemoveMetadata", "KeepDuplicates", "MatchOnMetadata", "MatchOnMetadataOptions" };

        XDocument document = new();
        XNamespace ns = XNamespace.None;
        readonly List<(string ItemType, string Pattern, XElement? Element)> removes = new();
        readonly HashSet<XElement> itemElements = new();
        readonly HashSet<string> loadedProperties = new(StringComparer.OrdinalIgnoreCase);
        ProjectModel? loading;      // the model being read; Model is still the previous one then

        /// <summary>
        /// Creates the project. Call <see cref="Project.Load"/> to read the project file.
        /// </summary>
        /// <param name="projectFile">The project file.</param>
        /// <param name="fileSystem">The file system the project lives in.</param>
        /// <param name="utilityService">The UI the project needs from the host.</param>
        /// <param name="templatePath">The template the project was created from, if any.</param>
        protected MSBuildProject(UPath projectFile, IFileSystem fileSystem, IProjectSystemUtilityService utilityService, string? templatePath = null)
            : base(projectFile, fileSystem, utilityService, templatePath) {
        }

        /// <summary>
        /// Whether the project file is SDK-style.
        /// </summary>
        public bool IsSdkStyle { get; private set; }

        /// <summary>
        /// The extension of the language's source files (.cs for a .csproj), or null for an unknown language.
        /// </summary>
        protected virtual string? CompileExtension {
            get {
                string? extension = ProjectFile.GetExtensionWithDot()?.ToLowerInvariant();
                return extension switch {
                    ".csproj" => ".cs",
                    ".vbproj" => ".vb",
                    ".fsproj" => ".fs",
                    _ => null,
                };
            }
        }

        protected override string GetDefaultItemType(string fileName) {
            string extension = Path.GetExtension(fileName);
            if (CompileExtension is { } compile && string.Equals(extension, compile, StringComparison.OrdinalIgnoreCase)) {
                return ProjectItemTypes.Compile;
            }
            if (string.Equals(extension, ".resx", StringComparison.OrdinalIgnoreCase)) {
                return ProjectItemTypes.EmbeddedResource;
            }
            return ProjectItemTypes.None;
        }

        #region Loading

        protected override ProjectModel LoadModel() {
            removes.Clear();
            itemElements.Clear();
            loadedProperties.Clear();

            if (FileSystem.FileExists(ProjectFile)) {
                try {
                    using Stream stream = new MemoryStream(FileSystem.ReadAllBytes(ProjectFile));
                    document = XDocument.Load(stream);
                } catch (XmlException ex) {
                    throw new InvalidDataException($"The project file '{ProjectFile}' is not valid XML", ex);
                }
            } else {
                document = new XDocument(new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk")));
            }
            XElement root = document.Root ?? throw new InvalidDataException("The project file has no Project element");
            ns = root.Name.Namespace;
            IsSdkStyle = root.Attribute("Sdk") is not null || root.Elements(ns + "Sdk").Any();

            ProjectModel model = new();
            ReadProperties(root, model);
            List<(string ItemType, string Pattern, Dictionary<string, string> Metadata)> updates = new();
            ReadItems(root, model, updates);
            ReadGlobals(root, model);
            if (IsSdkStyle) {
                loading = model;
                try {
                    AddDefaultItems(model, updates);
                } finally {
                    loading = null;
                }
            }
            return model;
        }

        void ReadProperties(XElement root, ProjectModel model) {
            foreach (XElement group in root.Elements(ns + "PropertyGroup")) {
                string? condition = group.Attribute("Condition")?.Value;
                if (condition is null) {
                    foreach (XElement property in group.Elements()) {
                        model.Properties[property.Name.LocalName] = property.Value;
                        loadedProperties.Add(property.Name.LocalName);
                    }
                    continue;
                }
                Match both = ConfigurationPlatformCondition.Match(condition);
                if (both.Success) {
                    AddDistinct(model.Configurations, both.Groups[1].Value);
                    AddDistinct(model.Platforms, both.Groups[2].Value);
                } else if (ConfigurationCondition.Match(condition) is { Success: true } single) {
                    AddDistinct(model.Configurations, single.Groups[1].Value);
                }
            }
            // SDK-style projects may list them in properties instead.
            foreach (string name in Split(model.GetProperty("Configurations"))) {
                AddDistinct(model.Configurations, name);
            }
            foreach (string name in Split(model.GetProperty("Platforms"))) {
                AddDistinct(model.Platforms, name);
            }
        }

        static void AddDistinct(List<string> list, string value) {
            if (!string.IsNullOrWhiteSpace(value) && !list.Any(x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase))) {
                list.Add(value.Trim());
            }
        }

        static IEnumerable<string> Split(string? value) => (value ?? string.Empty).Split(';').Select(x => x.Trim()).Where(x => x.Length > 0);

        void ReadItems(XElement root, ProjectModel model, List<(string, string, Dictionary<string, string>)> updates) {
            foreach (XElement element in root.Elements(ns + "ItemGroup").Elements()) {
                string itemType = element.Name.LocalName;
                Dictionary<string, string> metadata = ReadMetadata(element);
                if (element.Attribute("Remove")?.Value is { } remove) {
                    foreach (string pattern in Split(remove)) {
                        removes.Add((itemType, pattern, element));
                    }
                    continue;
                }
                if (element.Attribute("Update")?.Value is { } update) {
                    foreach (string pattern in Split(update)) {
                        updates.Add((itemType, pattern, metadata));
                    }
                    continue;
                }
                if (element.Attribute("Include")?.Value is not { } include) {
                    continue;
                }

                string[] parts = Split(include).ToArray();
                bool single = parts.Length == 1 && !HasWildcard(parts[0]);
                if (single) {
                    ProjectModelItem item = new(itemType, parts[0]) { Tag = element };
                    Copy(metadata, item);
                    model.Items.Add(item);
                    itemElements.Add(element);
                    continue;
                }
                // Several parts or wildcards: each match is an item, but the element is not rewritten per item.
                string[] excludes = Split(element.Attribute("Exclude")?.Value).ToArray();
                foreach (string part in parts) {
                    IEnumerable<string> matches = HasWildcard(part) ? ExpandWildcard(part).Where(x => !excludes.Any(e => Matches(e, x))) : new[] { part };
                    foreach (string match in matches) {
                        ProjectModelItem item = new(itemType, match, isImplicit: true) { Tag = element };
                        Copy(metadata, item);
                        model.Items.Add(item);
                    }
                }
            }
        }

        static void Copy(Dictionary<string, string> metadata, ProjectModelItem item) {
            foreach (KeyValuePair<string, string> pair in metadata) {
                item.Metadata[pair.Key] = pair.Value;
            }
        }

        static Dictionary<string, string> ReadMetadata(XElement element) {
            Dictionary<string, string> metadata = new(StringComparer.OrdinalIgnoreCase);
            foreach (XAttribute attribute in element.Attributes()) {
                if (!ItemAttributes.Contains(attribute.Name.LocalName) && !attribute.IsNamespaceDeclaration) {
                    metadata[attribute.Name.LocalName] = attribute.Value;
                }
            }
            foreach (XElement child in element.Elements()) {
                metadata[child.Name.LocalName] = child.Value;
            }
            return metadata;
        }

        void ReadGlobals(XElement root, ProjectModel model) {
            XElement? userProperties = root.Element(ns + "ProjectExtensions")?.Element(ns + "VisualStudio")?.Element(ns + "UserProperties");
            foreach (XAttribute attribute in userProperties?.Attributes() ?? Enumerable.Empty<XAttribute>()) {
                model.Globals[attribute.Name.LocalName] = attribute.Value;
            }
        }

        #endregion

        #region SDK default items

        bool DefaultItemsEnabled(string property) {
            static bool IsFalse(string? value) => string.Equals(value?.Trim(), "false", StringComparison.OrdinalIgnoreCase);
            ProjectModel model = loading ?? Model;
            return !IsFalse(model.GetProperty("EnableDefaultItems")) && !IsFalse(model.GetProperty(property));
        }

        /// <summary>
        /// The item type the SDK's default items give a path, or null if no default item covers it (excluded,
        /// or that kind of default item is turned off).
        /// </summary>
        string? DefaultItemTypeOf(string relativePath) {
            string path = ProjectModel.NormalizePath(relativePath);
            if (!IsSdkStyle || path.StartsWith("..", StringComparison.Ordinal) || IsExcludedByDefault(path)) {
                return null;
            }
            string type = GetDefaultItemType(path);
            string property = type switch {
                ProjectItemTypes.Compile => "EnableDefaultCompileItems",
                ProjectItemTypes.EmbeddedResource => "EnableDefaultEmbeddedResourceItems",
                _ => "EnableDefaultNoneItems",
            };
            return DefaultItemsEnabled(property) ? type : null;
        }

        bool IsExcludedByDefault(string path) {
            string[] parts = path.Split('\\');
            string first = parts[0];
            string name = parts[parts.Length - 1];
            if (string.Equals(first, "bin", StringComparison.OrdinalIgnoreCase) || string.Equals(first, "obj", StringComparison.OrdinalIgnoreCase)) {
                return true;
            }
            if (parts.Any(x => x.StartsWith(".", StringComparison.Ordinal))) {
                return true;        // hidden files and folders (.git, .vs...)
            }
            return name.EndsWith(".user", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith("proj", StringComparison.OrdinalIgnoreCase) && name.Contains('.')
                || name.EndsWith(".sln", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".vssscc", StringComparison.OrdinalIgnoreCase);
        }

        bool IsRemoved(string itemType, string relativePath) {
            return removes.Any(x => string.Equals(x.ItemType, itemType, StringComparison.OrdinalIgnoreCase) && Matches(x.Pattern, relativePath));
        }

        void AddDefaultItems(ProjectModel model, List<(string ItemType, string Pattern, Dictionary<string, string> Metadata)> updates) {
            if (!FileSystem.DirectoryExists(ProjectDirectory)) {
                return;
            }
            foreach (UPath file in FileSystem.EnumerateFiles(ProjectDirectory, "*", SearchOption.AllDirectories)) {
                string relative = SolutionPaths.MakeRelative(ProjectDirectory, file);
                string? type = DefaultItemTypeOf(relative);
                if (type is null || IsRemoved(type, relative)) {
                    continue;
                }
                // A file listed explicitly with the default item type is that item already.
                if (model.FindByInclude(relative, x => string.Equals(x.ItemType, type, StringComparison.OrdinalIgnoreCase)) is not null) {
                    continue;
                }
                ProjectModelItem item = new(type, relative, isImplicit: true);
                foreach ((string updateType, string pattern, Dictionary<string, string> metadata) in updates) {
                    if (string.Equals(updateType, type, StringComparison.OrdinalIgnoreCase) && Matches(pattern, relative)) {
                        Copy(metadata, item);
                    }
                }
                model.Items.Add(item);
            }
        }

        protected override bool IsIncludedByDefault(ProjectModelItem item) {
            if (item.Tag is not null || item.Metadata.Count > 0) {
                return false;       // written in the file, or needs metadata the defaults don't give
            }
            string? type = DefaultItemTypeOf(item.Include);
            return type is not null && string.Equals(type, item.ItemType, StringComparison.OrdinalIgnoreCase) && !IsRemoved(type, item.Include);
        }

        protected override void OnItemAdded(ProjectModelItem item) {
            // Adding back a default item that a Remove took out: drop that Remove instead of listing the file.
            string include = ProjectModel.NormalizePath(item.Include);
            removes.RemoveAll(x => string.Equals(x.ItemType, item.ItemType, StringComparison.OrdinalIgnoreCase)
                && string.Equals(ProjectModel.NormalizePath(x.Pattern), include, StringComparison.OrdinalIgnoreCase)
                && RemoveElementPart(x.Element, x.Pattern));
        }

        protected override void OnItemRemoved(ProjectModelItem item) {
            if (item.IsImplicit) {
                string itemType = item.Tag is XElement element ? element.Name.LocalName : item.ItemType;
                removes.Add((itemType, ProjectModel.NormalizePath(item.Include), null));
            }
        }

        protected override void OnItemNoLongerDefault(ProjectModelItem item, string originalInclude) {
            string itemType = item.Tag is XElement element ? element.Name.LocalName : DefaultItemTypeOf(originalInclude) ?? item.ItemType;
            if (FileSystem.FileExists(SolutionPaths.Resolve(ProjectDirectory, originalInclude))) {
                removes.Add((itemType, ProjectModel.NormalizePath(originalInclude), null));
            }
            item.Tag = null;
        }

        /// <summary>
        /// Takes one pattern out of a Remove element, deleting the element when nothing is left. True for a
        /// Remove not written yet (no element).
        /// </summary>
        static bool RemoveElementPart(XElement? element, string pattern) {
            if (element is null) {
                return true;
            }
            string[] rest = Split(element.Attribute("Remove")?.Value).Where(x => !string.Equals(ProjectModel.NormalizePath(x), ProjectModel.NormalizePath(pattern), StringComparison.OrdinalIgnoreCase)).ToArray();
            if (rest.Length == 0) {
                XElement? group = element.Parent;
                element.Remove();
                if (group is not null && !group.HasElements) {
                    group.Remove();
                }
            } else {
                element.SetAttributeValue("Remove", string.Join(";", rest));
            }
            return true;
        }

        #endregion

        #region Wildcards

        static bool HasWildcard(string pattern) => pattern.IndexOfAny(new[] { '*', '?' }) >= 0;

        IEnumerable<string> ExpandWildcard(string pattern) {
            if (!FileSystem.DirectoryExists(ProjectDirectory)) {
                yield break;
            }
            foreach (UPath file in FileSystem.EnumerateFiles(ProjectDirectory, "*", SearchOption.AllDirectories)) {
                string relative = SolutionPaths.MakeRelative(ProjectDirectory, file);
                if (Matches(pattern, relative)) {
                    yield return relative;
                }
            }
        }

        /// <summary>
        /// Whether a path (relative to the project folder) matches an MSBuild pattern with *, ** and ?.
        /// </summary>
        static bool Matches(string pattern, string path) {
            string normalizedPattern = ProjectModel.NormalizePath(pattern);
            string normalizedPath = ProjectModel.NormalizePath(path);
            if (!HasWildcard(normalizedPattern)) {
                return string.Equals(normalizedPattern, normalizedPath, StringComparison.OrdinalIgnoreCase);
            }
            StringBuilder regex = new("^");
            for (int i = 0; i < normalizedPattern.Length; i++) {
                char c = normalizedPattern[i];
                if (c == '*' && i + 1 < normalizedPattern.Length && normalizedPattern[i + 1] == '*') {
                    bool slashAfter = i + 2 < normalizedPattern.Length && normalizedPattern[i + 2] == '\\';
                    regex.Append(slashAfter ? @"(.*\\)?" : ".*");
                    i += slashAfter ? 2 : 1;
                } else if (c == '*') {
                    regex.Append(@"[^\\]*");
                } else if (c == '?') {
                    regex.Append(@"[^\\]");
                } else {
                    regex.Append(Regex.Escape(c.ToString()));
                }
            }
            regex.Append('$');
            return Regex.IsMatch(normalizedPath, regex.ToString(), RegexOptions.IgnoreCase);
        }

        #endregion

        #region Saving

        protected override void SaveModel(ProjectModel model) {
            XElement root = document.Root!;
            SaveProperties(root, model);
            SaveConfigurations(root, model);
            SaveItems(root, model);
            SaveGlobals(root, model);

            XmlWriterSettings settings = new() {
                Indent = true,
                IndentChars = "  ",
                NewLineChars = "\r\n",
                OmitXmlDeclaration = document.Declaration is null,
                Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: document.Declaration is not null),
            };
            using MemoryStream stream = new();
            using (XmlWriter writer = XmlWriter.Create(stream, settings)) {
                document.Save(writer);
            }
            FileSystem.CreateDirectory(ProjectDirectory);
            FileSystem.WriteAllBytes(ProjectFile, stream.ToArray());
        }

        XElement UnconditionedPropertyGroup(XElement root) {
            XElement? group = root.Elements(ns + "PropertyGroup").FirstOrDefault(x => x.Attribute("Condition") is null);
            if (group is null) {
                group = new XElement(ns + "PropertyGroup");
                root.AddFirst(group);
            }
            return group;
        }

        void SaveProperties(XElement root, ProjectModel model) {
            XElement[] unconditioned = root.Elements(ns + "PropertyGroup").Where(x => x.Attribute("Condition") is null).ToArray();
            foreach (KeyValuePair<string, string> property in model.Properties) {
                if (string.Equals(property.Key, "Configurations", StringComparison.OrdinalIgnoreCase) || string.Equals(property.Key, "Platforms", StringComparison.OrdinalIgnoreCase)) {
                    continue;       // SaveConfigurations writes these
                }
                XElement? existing = unconditioned.SelectMany(x => x.Elements(ns + property.Key)).LastOrDefault();
                if (existing is null) {
                    UnconditionedPropertyGroup(root).Add(new XElement(ns + property.Key, property.Value));
                } else if (existing.Value != property.Value) {
                    existing.Value = property.Value;
                }
            }
            foreach (string removed in loadedProperties.Where(x => !model.Properties.ContainsKey(x)).ToArray()) {
                foreach (XElement element in unconditioned.SelectMany(x => x.Elements(ns + removed)).ToArray()) {
                    element.Remove();
                }
            }
            loadedProperties.Clear();
            loadedProperties.UnionWith(model.Properties.Keys);
        }

        void SaveConfigurations(XElement root, ProjectModel model) {
            if (IsSdkStyle) {
                SetListProperty("Configurations", model.Configurations, new[] { "Debug", "Release" });
                SetListProperty("Platforms", model.Platforms, new[] { "AnyCPU" });
                return;
            }

            // Legacy projects have one property group per configuration and platform.
            HashSet<string> wanted = new(StringComparer.OrdinalIgnoreCase);
            foreach (string configuration in model.EffectiveConfigurations) {
                foreach (string platform in model.EffectivePlatforms) {
                    wanted.Add(configuration + "|" + platform);
                }
            }
            HashSet<string> present = new(StringComparer.OrdinalIgnoreCase);
            foreach (XElement group in root.Elements(ns + "PropertyGroup").ToArray()) {
                Match match = ConfigurationPlatformCondition.Match(group.Attribute("Condition")?.Value ?? string.Empty);
                if (!match.Success) {
                    continue;
                }
                string key = match.Groups[1].Value + "|" + match.Groups[2].Value;
                if (wanted.Contains(key)) {
                    present.Add(key);
                } else {
                    group.Remove();
                }
            }
            XElement? anchor = root.Elements(ns + "PropertyGroup").LastOrDefault();
            foreach (string key in wanted.Where(x => !present.Contains(x))) {
                string configuration = key.Split('|')[0];
                XElement group = new(ns + "PropertyGroup",
                    new XAttribute("Condition", $" '$(Configuration)|$(Platform)' == '{key}' "),
                    new XElement(ns + "OutputPath", $"bin\\{configuration}\\"));
                if (anchor is null) {
                    root.AddFirst(group);
                } else {
                    anchor.AddAfterSelf(group);
                }
                anchor = group;
            }

            void SetListProperty(string name, List<string> values, string[] defaults) {
                bool isDefault = values.Count == 0 || values.SequenceEqual(defaults, StringComparer.OrdinalIgnoreCase);
                XElement? existing = root.Elements(ns + "PropertyGroup").Where(x => x.Attribute("Condition") is null).SelectMany(x => x.Elements(ns + name)).LastOrDefault();
                if (isDefault) {
                    existing?.Remove();
                    return;
                }
                string value = string.Join(";", values);
                if (existing is null) {
                    UnconditionedPropertyGroup(root).Add(new XElement(ns + name, value));
                } else {
                    existing.Value = value;
                }
            }
        }

        void SaveItems(XElement root, ProjectModel model) {
            // Elements of items that are gone.
            HashSet<XElement> kept = new(model.Items.Select(x => x.Tag).OfType<XElement>());
            foreach (XElement element in itemElements.Where(x => !kept.Contains(x)).ToArray()) {
                RemoveItemElement(element);
            }

            // Changed items written in the file.
            foreach (ProjectModelItem item in model.Items.Where(x => !x.IsImplicit && x.Tag is XElement && x.IsChanged)) {
                WriteItem((XElement)item.Tag!, item);
            }

            // Removes not written yet, then new items (in this order, so a new Include wins over a Remove).
            XElement? group = null;
            foreach ((string itemType, string pattern, XElement? element) in removes.Where(x => x.Element is null).ToArray()) {
                XElement remove = new(ns + itemType, new XAttribute("Remove", pattern));
                (group ??= NewItemGroup(root)).Add(remove);
                removes.Remove((itemType, pattern, null));
                removes.Add((itemType, pattern, remove));
            }
            foreach (ProjectModelItem item in model.Items.Where(x => !x.IsImplicit && x.Tag is null)) {
                XElement element = new(ns + item.ItemType);
                WriteItem(element, item);
                (ItemGroupFor(root, item.ItemType) ?? (group ??= NewItemGroup(root))).Add(element);
                item.Tag = element;
                itemElements.Add(element);
            }
        }

        void RemoveItemElement(XElement element) {
            XElement? group = element.Parent;
            element.Remove();
            itemElements.Remove(element);
            if (group is not null && !group.HasElements && group.Parent is not null) {
                group.Remove();
            }
        }

        /// <summary>
        /// An unconditioned item group that already holds items of this type, to keep like items together.
        /// </summary>
        XElement? ItemGroupFor(XElement root, string itemType) {
            return root.Elements(ns + "ItemGroup").FirstOrDefault(x => x.Attribute("Condition") is null && x.Elements(ns + itemType).Any(e => e.Attribute("Include") is not null));
        }

        /// <summary>
        /// A new item group after the last one; in a legacy project, before the closing imports.
        /// </summary>
        XElement NewItemGroup(XElement root) {
            XElement group = new(ns + "ItemGroup");
            XElement? lastItemGroup = root.Elements(ns + "ItemGroup").LastOrDefault();
            if (lastItemGroup is not null) {
                lastItemGroup.AddAfterSelf(group);
            } else if (root.Elements(ns + "Import").LastOrDefault() is { } lastImport && !IsSdkStyle) {
                lastImport.AddBeforeSelf(group);
            } else {
                root.Add(group);
            }
            return group;
        }

        /// <summary>
        /// Writes an item into an element: its type, Include and metadata (attributes in SDK-style projects,
        /// child elements in legacy ones, as Visual Studio writes them).
        /// </summary>
        void WriteItem(XElement element, ProjectModelItem item) {
            element.Name = ns + item.ItemType;
            element.SetAttributeValue("Include", item.Include);
            foreach (XAttribute attribute in element.Attributes().Where(x => !ItemAttributes.Contains(x.Name.LocalName) && !x.IsNamespaceDeclaration).ToArray()) {
                attribute.Remove();
            }
            element.Elements().Remove();
            foreach (KeyValuePair<string, string> metadata in item.Metadata) {
                if (IsSdkStyle) {
                    element.SetAttributeValue(metadata.Key, metadata.Value);
                } else {
                    element.Add(new XElement(ns + metadata.Key, metadata.Value));
                }
            }
        }

        void SaveGlobals(XElement root, ProjectModel model) {
            XElement? extensions = root.Element(ns + "ProjectExtensions");
            XElement? userProperties = extensions?.Element(ns + "VisualStudio")?.Element(ns + "UserProperties");
            if (model.Globals.Count == 0) {
                userProperties?.RemoveAttributes();
                return;
            }
            if (extensions is null) {
                extensions = new XElement(ns + "ProjectExtensions");
                root.Add(extensions);
            }
            XElement visualStudio = extensions.Element(ns + "VisualStudio") ?? AddChild(extensions, "VisualStudio");
            userProperties ??= AddChild(visualStudio, "UserProperties");
            userProperties.RemoveAttributes();
            foreach (KeyValuePair<string, string> global in model.Globals) {
                userProperties.SetAttributeValue(global.Key, global.Value);
            }

            XElement AddChild(XElement parent, string name) {
                XElement child = new(ns + name);
                parent.Add(child);
                return child;
            }
        }

        #endregion
    }
}
