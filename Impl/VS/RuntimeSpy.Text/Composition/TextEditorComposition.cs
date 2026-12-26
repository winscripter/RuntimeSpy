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
using Microsoft.VisualStudio.Composition;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace RuntimeSpy.Text.Composition {
    /// <summary>
    /// Composes the editor services and their extensions with VS-MEF, the way Visual Studio does.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Parts are discovered from this assembly and the given ones, with both MEF attribute
    /// flavors (<c>System.ComponentModel.Composition</c>, which the editor's own attributes are
    /// built on, and <c>System.Composition</c>). Extensions export their providers as in Visual Studio:
    /// <code>
    /// [Export(typeof(ITaggerProvider))]
    /// [ContentType("csharp")]
    /// [TagType(typeof(ClassificationTag))]
    /// sealed class MyTaggerProvider : ITaggerProvider { ... }
    /// </code>
    /// </para>
    /// <para>
    /// A part whose imports cannot be satisfied is left out instead of failing the whole composition;
    /// <see cref="Errors"/> tells which and why. The host supplies its own services (such as the
    /// options of the document factory) by exporting them from a part in one of the assemblies.
    /// </para>
    /// <para>
    /// In the browser, MEF needs the parts' metadata at run time, so the assemblies that hold parts
    /// must not be trimmed.
    /// </para>
    /// </remarks>
    public sealed class TextEditorComposition {
        TextEditorComposition(ExportProvider exportProvider, IReadOnlyList<string> errors) {
            ExportProvider = exportProvider;
            Errors = errors;
        }

        /// <summary>
        /// Gets the export provider, to get services from: <c>ExportProvider.GetExportedValue&lt;ITextBufferFactoryService&gt;()</c>.
        /// </summary>
        public ExportProvider ExportProvider { get; }

        /// <summary>
        /// Gets why parts were left out of the composition, if any were.
        /// </summary>
        public IReadOnlyList<string> Errors { get; }

        /// <summary>
        /// Discovers and composes the parts of this assembly and of the given ones.
        /// </summary>
        /// <param name="assemblies">The assemblies of the host and of the extensions. This assembly is always included.</param>
        /// <param name="cancellationToken">Cancels the discovery.</param>
        /// <returns>The composition.</returns>
        public static async Task<TextEditorComposition> CreateAsync(IEnumerable<Assembly> assemblies, CancellationToken cancellationToken = default) {
            Requires.NotNull(assemblies, nameof(assemblies));
            List<Assembly> all = new() { typeof(TextEditorComposition).Assembly };
            foreach (Assembly assembly in assemblies) {
                if (!all.Contains(assembly)) {
                    all.Add(assembly);
                }
            }
            Resolver resolver = Resolver.DefaultInstance;
            PartDiscovery discovery = PartDiscovery.Combine(
                resolver,
                new AttributedPartDiscoveryV1(resolver),
                new AttributedPartDiscovery(resolver, isNonPublicSupported: true));
            DiscoveredParts parts = await discovery.CreatePartsAsync(all, cancellationToken: cancellationToken).ConfigureAwait(false);
            ComposableCatalog catalog = ComposableCatalog.Create(resolver).AddParts(parts);
            CompositionConfiguration configuration = CompositionConfiguration.Create(catalog);
            List<string> errors = parts.DiscoveryErrors.Select(e => e.ToString()).ToList();
            foreach (IReadOnlyCollection<ComposedPartDiagnostic> level in configuration.CompositionErrors) {
                errors.AddRange(level.Select(d => d.Message));
            }
            IExportProviderFactory factory = RuntimeComposition.CreateRuntimeComposition(configuration).CreateExportProviderFactory();
            return new TextEditorComposition(factory.CreateExportProvider(), errors);
        }

        /// <summary>
        /// Gets a service.
        /// </summary>
        /// <typeparam name="T">The contract, such as <c>IClassifierAggregatorService</c>.</typeparam>
        /// <returns>The service.</returns>
        public T GetService<T>() => ExportProvider.GetExportedValue<T>();
    }
}
