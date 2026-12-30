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

using Microsoft.VisualStudio.Shell.Interop;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   Exports an <see cref="IVsProjectFactory"/> for one project type. This plays the part of the
    ///   Projects\{guid} registry key of Visual Studio: the metadata tells the solution which project
    ///   type GUID the factory handles, which file extension its projects use, and where its templates are.
    /// </para>
    /// <code>
    /// [ExportProjectFactory(ProjectGuids.CSharpSdkBased, DefaultProjectExtension = "csproj", Language = "CSharp")]
    /// sealed class CSharpProjectFactory : VSProjectFactory { ... }
    /// </code>
    /// </summary>
    [MetadataAttribute]
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class ExportProjectFactoryAttribute : ExportAttribute {
        /// <summary>
        /// Exports the class as the factory of <paramref name="projectType"/>.
        /// </summary>
        /// <param name="projectType">The project type GUID, such as <see cref="ProjectGuids.CSharpSdkBased"/>.</param>
        public ExportProjectFactoryAttribute(string projectType) : base(typeof(IVsProjectFactory)) => ProjectType = projectType;

        /// <summary>
        /// The project type GUID.
        /// </summary>
        public string ProjectType { get; }

        /// <summary>
        /// The extension of the project file, without the dot (for example, csproj). Used to work out the
        /// type of a project file.
        /// </summary>
        public string? DefaultProjectExtension { get; set; }

        /// <summary>
        /// The language name used by templates (for example, CSharp), as passed to
        /// <see cref="EnvDTE90.Solution3.GetProjectTemplate(string, string)"/>.
        /// </summary>
        public string? Language { get; set; }

        /// <summary>
        /// The folder that holds the project templates of this project type.
        /// </summary>
        public string? ProjectTemplatesDir { get; set; }

        /// <summary>
        /// The folder that holds the item templates of this project type.
        /// </summary>
        public string? ItemTemplatesDir { get; set; }
    }

    /// <summary>
    /// The metadata of an <see cref="ExportProjectFactoryAttribute"/>. It is a class rather than an
    /// interface, so MEF can build it without generating code at run time (not available in the browser).
    /// </summary>
    public sealed class ProjectFactoryMetadata {
        /// <summary>
        /// Reads the metadata from the dictionary MEF supplies.
        /// </summary>
        /// <param name="metadata">The export metadata.</param>
        /// <exception cref="ArgumentException">The ProjectType entry is missing or is not a GUID.</exception>
        public ProjectFactoryMetadata(IDictionary<string, object> metadata) {
            if (!metadata.TryGetValue(nameof(ExportProjectFactoryAttribute.ProjectType), out object? type)
                || type is not string typeString
                || !Guid.TryParse(typeString, out Guid projectType)) {
                throw new ArgumentException("The project factory export has no valid ProjectType", nameof(metadata));
            }
            ProjectType = projectType;
            DefaultProjectExtension = Get(nameof(ExportProjectFactoryAttribute.DefaultProjectExtension))?.TrimStart('.');
            Language = Get(nameof(ExportProjectFactoryAttribute.Language));
            ProjectTemplatesDir = Get(nameof(ExportProjectFactoryAttribute.ProjectTemplatesDir));
            ItemTemplatesDir = Get(nameof(ExportProjectFactoryAttribute.ItemTemplatesDir));

            string? Get(string key) => metadata.TryGetValue(key, out object? value) ? value as string : null;
        }

        /// <summary>
        /// Creates metadata directly, without MEF.
        /// </summary>
        /// <param name="projectType">The project type GUID.</param>
        /// <param name="defaultProjectExtension">The project file extension, without the dot.</param>
        /// <param name="language">The template language name.</param>
        /// <param name="projectTemplatesDir">The project templates folder.</param>
        /// <param name="itemTemplatesDir">The item templates folder.</param>
        public ProjectFactoryMetadata(Guid projectType, string? defaultProjectExtension = null, string? language = null, string? projectTemplatesDir = null, string? itemTemplatesDir = null) {
            ProjectType = projectType;
            DefaultProjectExtension = defaultProjectExtension?.TrimStart('.');
            Language = language;
            ProjectTemplatesDir = projectTemplatesDir;
            ItemTemplatesDir = itemTemplatesDir;
        }

        public Guid ProjectType { get; }
        public string? DefaultProjectExtension { get; }
        public string? Language { get; }
        public string? ProjectTemplatesDir { get; }
        public string? ItemTemplatesDir { get; }
    }

    /// <summary>
    /// Every <see cref="IVsProjectFactory"/> exported with <see cref="ExportProjectFactoryAttribute"/>.
    /// The solution uses it to find the factory of a project type and the type of a project file.
    /// </summary>
    [Export(typeof(ProjectFactoryCatalog))]
    public class ProjectFactoryCatalog {
        readonly List<Lazy<IVsProjectFactory, ProjectFactoryMetadata>> factories;

        /// <summary>
        /// Creates the catalog from the exported factories.
        /// </summary>
        /// <param name="factories">The factories and their metadata.</param>
        [ImportingConstructor]
        public ProjectFactoryCatalog([ImportMany] IEnumerable<Lazy<IVsProjectFactory, ProjectFactoryMetadata>> factories) {
            this.factories = factories.ToList();
        }

        /// <summary>
        /// Registers a factory without MEF, for example from an extension of the IDE.
        /// </summary>
        /// <param name="factory">The factory.</param>
        /// <param name="metadata">Its project type, file extension...</param>
        /// <exception cref="ArgumentException">The project type is registered already.</exception>
        public void Register(IVsProjectFactory factory, ProjectFactoryMetadata metadata) {
            if (TryGetRegistration(metadata.ProjectType, out _)) {
                throw new ArgumentException($"The project type {metadata.ProjectType:B} is registered already", nameof(metadata));
            }
            factories.Add(new Lazy<IVsProjectFactory, ProjectFactoryMetadata>(() => factory, metadata));
        }

        /// <summary>
        /// The metadata of every registered factory.
        /// </summary>
        public IEnumerable<ProjectFactoryMetadata> Registrations => factories.Select(x => x.Metadata);

        /// <summary>
        /// Gets the registration of a project type.
        /// </summary>
        /// <param name="projectType">The project type GUID.</param>
        /// <param name="metadata">The registration, when found.</param>
        /// <returns>True if a factory is registered for <paramref name="projectType"/>.</returns>
        public bool TryGetRegistration(Guid projectType, [NotNullWhen(true)] out ProjectFactoryMetadata? metadata) {
            metadata = factories.FirstOrDefault(x => x.Metadata.ProjectType == projectType)?.Metadata;
            return metadata is not null;
        }

        /// <summary>
        /// Gets the factory of a project type, creating it the first time.
        /// </summary>
        /// <param name="projectType">The project type GUID.</param>
        /// <param name="factory">The factory, when found.</param>
        /// <returns>True if a factory is registered for <paramref name="projectType"/>.</returns>
        public bool TryGetFactory(Guid projectType, [NotNullWhen(true)] out IVsProjectFactory? factory) {
            factory = factories.FirstOrDefault(x => x.Metadata.ProjectType == projectType)?.Value;
            return factory is not null;
        }

        /// <summary>
        /// <para>
        ///   Works out the project type of a project file. Factories whose extension matches the file are
        ///   asked first; when that leaves more than one (or none), each factory is asked through
        ///   <see cref="IVsProjectFactory.CanCreateProject(string, uint, out int)"/>.
        /// </para>
        /// </summary>
        /// <param name="projectFile">The path of the project file.</param>
        /// <param name="projectType">The project type, when found.</param>
        /// <returns>True if a factory can open the file.</returns>
        public bool TryFindProjectType(string projectFile, out Guid projectType) {
            projectType = Guid.Empty;
            if (string.IsNullOrEmpty(projectFile)) {
                return false;
            }

            string extension = GetExtension(projectFile);
            Lazy<IVsProjectFactory, ProjectFactoryMetadata>[] byExtension = factories
                .Where(x => x.Metadata.DefaultProjectExtension is not null && string.Equals(x.Metadata.DefaultProjectExtension, extension, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (byExtension.Length == 1) {
                projectType = byExtension[0].Metadata.ProjectType;
                return true;
            }

            IEnumerable<Lazy<IVsProjectFactory, ProjectFactoryMetadata>> candidates = byExtension.Length > 1 ? byExtension : factories;
            foreach (Lazy<IVsProjectFactory, ProjectFactoryMetadata> candidate in candidates) {
                if (candidate.Value.CanCreateProject(projectFile, (uint)__VSCREATEPROJFLAGS.CPF_OPENFILE, out int canCreate) >= 0 && canCreate != 0) {
                    projectType = candidate.Metadata.ProjectType;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The registrations whose template language is <paramref name="language"/>, ignoring case.
        /// </summary>
        /// <param name="language">The language name, such as CSharp.</param>
        /// <returns>The matching registrations.</returns>
        public IEnumerable<ProjectFactoryMetadata> GetRegistrationsForLanguage(string language) {
            return Registrations.Where(x => string.Equals(x.Language, language, StringComparison.OrdinalIgnoreCase));
        }

        static string GetExtension(string path) {
            int slash = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            int dot = path.LastIndexOf('.');
            return dot > slash ? path.Substring(dot + 1) : string.Empty;
        }
    }
}
