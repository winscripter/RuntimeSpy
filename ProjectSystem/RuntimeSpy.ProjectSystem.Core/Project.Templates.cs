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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    // Item templates: what Add New Item runs for a .vstemplate (on its own, or in a .zip).
    partial class Project {
        static readonly XNamespace VsTemplateNamespace = "http://schemas.microsoft.com/developer/vstemplate/2005";

        /// <summary>
        /// <para>
        ///   Runs an item template: every ProjectItem of the template's TemplateContent is written to
        ///   <paramref name="folder"/> and added to the project. Files marked ReplaceParameters get the template
        ///   parameters replaced ($safeitemname$, $rootnamespace$, $projectname$, $guid1$... and the template's
        ///   CustomParameters). A file marked OpenInEditor is opened.
        /// </para>
        /// <para>
        ///   .vsz wizards are COM objects, which cannot run here.
        /// </para>
        /// </summary>
        /// <param name="folder">The folder (or the root) the items go to.</param>
        /// <param name="template">The .vstemplate, or a .zip holding one.</param>
        /// <param name="itemName">The name the user typed, such as Widget.cs.</param>
        /// <returns>The new items.</returns>
        /// <exception cref="NotSupportedException">The template is a .vsz wizard.</exception>
        /// <exception cref="InvalidDataException">The template is not a valid item template.</exception>
        /// <exception cref="IOException">A file the template makes already exists.</exception>
        protected virtual IReadOnlyList<ProjectItemNode> RunItemTemplate(VSHierarchyNode folder, UPath template, string itemName) {
            if (string.Equals(template.GetExtensionWithDot(), ".vsz", StringComparison.OrdinalIgnoreCase)) {
                throw new NotSupportedException(".vsz wizards are COM objects and cannot run in RuntimeSpy");
            }
            CheckItemName(itemName);

            using TemplateSource source = TemplateSource.Open(fileSystem, template);
            XDocument document = source.ReadTemplate();
            XElement content = document.Root?.Element(VsTemplateNamespace + "TemplateContent")
                ?? throw new InvalidDataException("The template has no TemplateContent");

            Dictionary<string, string> parameters = CreateTemplateParameters(folder, itemName);
            foreach (XElement custom in content.Element(VsTemplateNamespace + "CustomParameters")?.Elements(VsTemplateNamespace + "CustomParameter") ?? Enumerable.Empty<XElement>()) {
                if (custom.Attribute("Name")?.Value is { } name) {
                    parameters[name] = ReplaceParameters(custom.Attribute("Value")?.Value ?? string.Empty, parameters);
                }
            }

            XElement[] projectItems = content.Elements(VsTemplateNamespace + "ProjectItem").ToArray();
            if (projectItems.Length == 0) {
                throw new InvalidDataException("The template has no ProjectItem");
            }

            UPath folderPath = FolderPath(folder);
            List<(UPath Path, string? ItemType, bool Open)> written = new();
            foreach (XElement projectItem in projectItems) {
                string sourceName = projectItem.Value.Trim();
                string? targetName = projectItem.Attribute("TargetFileName")?.Value;
                // A template with a single item names it after what the user typed.
                string target = projectItems.Length == 1 && targetName is null ? itemName : ReplaceParameters(targetName ?? sourceName, parameters);
                UPath targetPath = UPath.Combine(folderPath, target.Replace('\\', '/'));
                if (fileSystem.FileExists(targetPath)) {
                    throw new IOException($"The file '{targetPath}' already exists");
                }

                byte[] bytes = source.ReadFile(sourceName);
                if (string.Equals(projectItem.Attribute("ReplaceParameters")?.Value, "true", StringComparison.OrdinalIgnoreCase)) {
                    bytes = Encoding.UTF8.GetBytes(ReplaceParameters(DecodeText(bytes), parameters));
                }
                fileSystem.CreateDirectory(targetPath.GetDirectory());
                fileSystem.WriteAllBytes(targetPath, bytes);
                bool open = string.Equals(projectItem.Attribute("OpenInEditor")?.Value, "true", StringComparison.OrdinalIgnoreCase);
                written.Add((targetPath, projectItem.Attribute("ItemType")?.Value, open));
            }

            List<ProjectItemNode> added = new();
            foreach ((UPath path, string? itemType, bool open) in written) {
                ProjectItemNode node = AddExistingFile(EnsureFolder(RelativeToProject(path.GetDirectory())), path, copy: false);
                if (!string.IsNullOrEmpty(itemType)) {
                    SetItemType(node, itemType!);
                }
                added.Add(node);
                if (open) {
                    utilityService.OpenDocument(path.ToString(), Guid.Empty, null, Guid.Empty);
                }
            }
            return added;
        }

        /// <summary>
        /// The standard parameters of an item template. Override to add or change some.
        /// </summary>
        /// <param name="folder">The folder the item goes to.</param>
        /// <param name="itemName">The name the user typed.</param>
        /// <returns>The parameters, keyed by name without the dollar signs.</returns>
        protected virtual Dictionary<string, string> CreateTemplateParameters(VSHierarchyNode folder, string itemName) {
            string rootName = Path.GetFileNameWithoutExtension(itemName);
            string rootNamespace = model.GetProperty("RootNamespace") is { Length: > 0 } ns ? ns : SafeIdentifier(projectName);
            string folderNamespace = string.Join(".", SplitPath(FolderRelativePath(folder)).Select(SafeIdentifier));
            DateTime now = DateTime.Now;

            Dictionary<string, string> parameters = new(StringComparer.Ordinal) {
                ["itemname"] = itemName,
                ["safeitemname"] = SafeIdentifier(rootName),
                ["safeitemrootname"] = SafeIdentifier(rootName),
                ["fileinputname"] = rootName,
                ["fileinputextension"] = Path.GetExtension(itemName),
                ["rootnamespace"] = folderNamespace.Length == 0 ? rootNamespace : rootNamespace + "." + folderNamespace,
                ["defaultnamespace"] = rootNamespace,
                ["projectname"] = projectName,
                ["safeprojectname"] = SafeIdentifier(projectName),
                ["time"] = now.ToString(CultureInfo.CurrentCulture),
                ["year"] = now.Year.ToString(CultureInfo.InvariantCulture),
                ["username"] = Environment.UserName,
                ["machinename"] = Environment.MachineName,
                ["registeredorganization"] = string.Empty,
                ["clrversion"] = Environment.Version.ToString(),
                ["targetframeworkversion"] = model.GetProperty("TargetFramework") ?? string.Empty,
            };
            for (int i = 1; i <= 10; i++) {
                parameters["guid" + i] = Guid.NewGuid().ToString("D");
            }
            return parameters;
        }

        static string ReplaceParameters(string text, IReadOnlyDictionary<string, string> parameters) {
            StringBuilder result = new(text.Length);
            int position = 0;
            while (position < text.Length) {
                int start = text.IndexOf('$', position);
                int end = start < 0 ? -1 : text.IndexOf('$', start + 1);
                if (start < 0 || end < 0) {
                    result.Append(text, position, text.Length - position);
                    break;
                }
                string name = text.Substring(start + 1, end - start - 1);
                if (parameters.TryGetValue(name, out string? value) || parameters.TryGetValue("$" + name + "$", out value)) {
                    result.Append(text, position, start - position).Append(value);
                    position = end + 1;
                } else {
                    // Not a parameter: keep the first dollar sign and look again from the second one.
                    result.Append(text, position, end - position);
                    position = end;
                }
            }
            return result.ToString();
        }

        /// <summary>
        /// A name made into a valid identifier: invalid characters become underscores, and a leading digit
        /// gets an underscore in front.
        /// </summary>
        protected static string SafeIdentifier(string name) {
            StringBuilder result = new();
            foreach (char c in name) {
                result.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
            }
            if (result.Length == 0 || char.IsDigit(result[0])) {
                result.Insert(0, '_');
            }
            return result.ToString();
        }

        static string DecodeText(byte[] bytes) {
            using StreamReader reader = new(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }

        /// <summary>
        /// The files of a template: next to a .vstemplate file, or inside a .zip.
        /// </summary>
        sealed class TemplateSource : IDisposable {
            readonly IFileSystem fileSystem;
            readonly UPath? directory;
            readonly ZipArchive? archive;
            readonly string templateEntry;

            TemplateSource(IFileSystem fileSystem, UPath? directory, ZipArchive? archive, string templateEntry) {
                this.fileSystem = fileSystem;
                this.directory = directory;
                this.archive = archive;
                this.templateEntry = templateEntry;
            }

            public static TemplateSource Open(IFileSystem fileSystem, UPath template) {
                if (!fileSystem.FileExists(template)) {
                    throw new FileNotFoundException("The template does not exist", template.ToString());
                }
                if (!string.Equals(template.GetExtensionWithDot(), ".zip", StringComparison.OrdinalIgnoreCase)) {
                    return new TemplateSource(fileSystem, template.GetDirectory(), null, template.GetName());
                }
                ZipArchive archive = new(new MemoryStream(fileSystem.ReadAllBytes(template)), ZipArchiveMode.Read);
                ZipArchiveEntry entry = archive.Entries.FirstOrDefault(x => x.Name.EndsWith(".vstemplate", StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException("The .zip holds no .vstemplate");
                return new TemplateSource(fileSystem, null, archive, entry.FullName);
            }

            public XDocument ReadTemplate() {
                try {
                    using Stream stream = new MemoryStream(ReadFile(templateEntry));
                    return XDocument.Load(stream);
                } catch (XmlException ex) {
                    throw new InvalidDataException("The .vstemplate is not valid XML", ex);
                }
            }

            /// <summary>
            /// Reads a file of the template, by its path relative to the .vstemplate.
            /// </summary>
            public byte[] ReadFile(string relativePath) {
                if (archive is null) {
                    UPath path = UPath.Combine(directory!.Value, relativePath.Replace('\\', '/'));
                    if (!fileSystem.FileExists(path)) {
                        throw new InvalidDataException($"The template file '{relativePath}' is missing");
                    }
                    return fileSystem.ReadAllBytes(path);
                }
                string baseDirectory = templateEntry.Contains('/') ? templateEntry.Substring(0, templateEntry.LastIndexOf('/') + 1) : string.Empty;
                string wanted = (baseDirectory + relativePath.Replace('\\', '/')).TrimStart('/');
                ZipArchiveEntry entry = archive.Entries.FirstOrDefault(x => string.Equals(x.FullName, wanted, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException($"The template file '{relativePath}' is missing");
                using Stream stream = entry.Open();
                using MemoryStream copy = new();
                stream.CopyTo(copy);
                return copy.ToArray();
            }

            public void Dispose() => archive?.Dispose();
        }
    }
}
