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
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   The few TemplateData fields of a .vstemplate the solution needs to find templates. It is read with
    ///   <see cref="XDocument"/>: the generated schema classes are internal, and XmlSerializer only handles
    ///   public types.
    /// </para>
    /// </summary>
    sealed class TemplateSummary {
        static readonly XNamespace ns = "http://schemas.microsoft.com/developer/vstemplate/2005";

        TemplateSummary(XElement templateData) {
            Name = Get("Name");
            Description = Get("Description");
            ProjectType = Get("ProjectType");
            DefaultName = Get("DefaultName");
            TemplateID = Get("TemplateID");
            CustomDataSignature = Get("CustomDataSignature");

            // Localized names (Package and ID attributes) point into resources that are not available here.
            string? Get(string element) {
                XElement? value = templateData.Element(ns + element);
                return value is null || value.Attribute("Package") is not null || value.Attribute("ID") is not null ? null : value.Value.Trim();
            }
        }

        public string? Name { get; }
        public string? Description { get; }
        public string? ProjectType { get; }
        public string? DefaultName { get; }
        public string? TemplateID { get; }
        public string? CustomDataSignature { get; }

        /// <summary>
        /// Reads a .vstemplate.
        /// </summary>
        /// <param name="stream">The contents of the .vstemplate file.</param>
        /// <returns>The summary, or null if the file is not a .vstemplate.</returns>
        public static TemplateSummary? Read(Stream stream) {
            XDocument document;
            try {
                document = XDocument.Load(stream);
            } catch (XmlException) {
                return null;
            }
            XElement? root = document.Root;
            if (root is null || root.Name != ns + "VSTemplate" || root.Element(ns + "TemplateData") is not { } templateData) {
                return null;
            }
            return new TemplateSummary(templateData);
        }
    }

    /// <summary>
    /// A template found on disk, as returned by <see cref="EnvDTE90.Solution3.GetProjectItemTemplates(string, string)"/>.
    /// </summary>
    sealed class TemplateInfo : EnvDTE90.Template {
        public TemplateInfo(string filePath, TemplateSummary template) {
            FilePath = filePath;
            ID = template.TemplateID ?? string.Empty;
            Name = template.Name ?? string.Empty;
            Description = template.Description ?? string.Empty;
            BaseName = template.DefaultName ?? string.Empty;
            CustomDataSignature = template.CustomDataSignature ?? string.Empty;
        }

        public string ID { get; }
        public string Name { get; }
        public string Description { get; }
        public string FilePath { get; }
        public string BaseName { get; }
        public string CustomDataSignature { get; }
        public string CustomData => string.Empty;
    }

    /// <summary>
    /// A list of templates.
    /// </summary>
    sealed class TemplateCollection : EnvDTE90.Templates {
        readonly List<EnvDTE90.Template> templates;

        public TemplateCollection(IEnumerable<EnvDTE90.Template> templates) => this.templates = templates.ToList();

        /// <summary>
        /// Gets a template by its 1-based index.
        /// </summary>
        /// <param name="index">The 1-based index.</param>
        /// <returns>The template.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is out of range.</exception>
        public EnvDTE90.Template this[int index] {
            get {
                if (index < 1 || index > templates.Count) {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }
                return templates[index - 1];
            }
        }

        public int Count => templates.Count;
        public IEnumerator GetEnumerator() => templates.GetEnumerator();
    }

    /// <summary>
    /// <para>
    ///   Finds templates in template folders. A template is either a .vstemplate file or a .zip that
    ///   holds one, as in Visual Studio.
    /// </para>
    /// </summary>
    static class TemplateLocator {
        /// <summary>
        /// Whether a file is a .vstemplate or a .zip.
        /// </summary>
        /// <param name="path">The file.</param>
        /// <returns>True for a .vstemplate or .zip.</returns>
        public static bool IsTemplateFile(UPath path) {
            string? extension = path.GetExtensionWithDot();
            return string.Equals(extension, ".vstemplate", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".zip", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Every .vstemplate and .zip below <paramref name="directory"/>.
        /// </summary>
        /// <param name="fileSystem">The file system.</param>
        /// <param name="directory">The template folder.</param>
        /// <returns>The paths of the template files.</returns>
        public static IEnumerable<UPath> EnumerateTemplateFiles(IFileSystem fileSystem, UPath directory) {
            if (!fileSystem.DirectoryExists(directory)) {
                return Enumerable.Empty<UPath>();
            }
            return fileSystem.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Where(IsTemplateFile);
        }

        /// <summary>
        /// Reads the template in a .vstemplate file, or in the first .vstemplate of a .zip.
        /// </summary>
        /// <param name="fileSystem">The file system.</param>
        /// <param name="path">The template file.</param>
        /// <param name="template">The template, when it could be read.</param>
        /// <returns>True if the file holds a valid template.</returns>
        public static bool TryRead(IFileSystem fileSystem, UPath path, [NotNullWhen(true)] out TemplateSummary? template) {
            template = null;
            if (!IsTemplateFile(path) || !fileSystem.FileExists(path)) {
                return false;
            }
            try {
                using Stream stream = fileSystem.OpenFile(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (string.Equals(path.GetExtensionWithDot(), ".zip", StringComparison.OrdinalIgnoreCase)) {
                    using ZipArchive archive = new(stream, ZipArchiveMode.Read);
                    ZipArchiveEntry? entry = archive.Entries.FirstOrDefault(x => x.Name.EndsWith(".vstemplate", StringComparison.OrdinalIgnoreCase));
                    if (entry is null) {
                        return false;
                    }
                    using Stream entryStream = entry.Open();
                    template = TemplateSummary.Read(entryStream);
                } else {
                    template = TemplateSummary.Read(stream);
                }
                return template is not null;
            } catch (IOException) {
                return false;
            } catch (InvalidDataException) {
                return false;
            }
        }

        /// <summary>
        /// Finds a template by file name (with or without its extension) or by its display name.
        /// </summary>
        /// <param name="fileSystem">The file system.</param>
        /// <param name="directories">The folders to search, in order.</param>
        /// <param name="templateName">The file name or display name of the template.</param>
        /// <returns>The path of the template file, or null.</returns>
        public static UPath? Find(IFileSystem fileSystem, IEnumerable<UPath> directories, string templateName) {
            List<UPath> candidates = directories.SelectMany(x => EnumerateTemplateFiles(fileSystem, x)).ToList();

            foreach (UPath candidate in candidates) {
                if (string.Equals(candidate.GetName(), templateName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(candidate.GetNameWithoutExtension(), templateName, StringComparison.OrdinalIgnoreCase)) {
                    return candidate;
                }
            }
            foreach (UPath candidate in candidates) {
                if (TryRead(fileSystem, candidate, out TemplateSummary? template)
                    && string.Equals(template.Name, templateName, StringComparison.OrdinalIgnoreCase)) {
                    return candidate;
                }
            }
            return null;
        }
    }
}
