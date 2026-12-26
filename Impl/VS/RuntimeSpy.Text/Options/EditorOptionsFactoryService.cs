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
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Composition;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Reflection;

namespace RuntimeSpy.Text.Options {
    /// <summary>
    /// Creates editor options: the global ones, and those of scopes such as buffers and views, which inherit from their parent.
    /// </summary>
    /// <remarks>
    /// The options known are those Visual Studio defines in its editor assemblies (tab size, indent
    /// size, word wrap, ...), and those extensions export as <see cref="EditorOptionDefinition"/>s. An
    /// exported definition replaces a built-in one of the same name.
    /// </remarks>
    [Export(typeof(IEditorOptionsFactoryService))]
    public sealed class EditorOptionsFactoryService : IEditorOptionsFactoryService {
        readonly Dictionary<string, EditorOptionDefinition> definitions = new(StringComparer.Ordinal);

        /// <summary>
        /// Creates the factory with the built-in options only.
        /// </summary>
        public EditorOptionsFactoryService()
            : this(Enumerable.Empty<Lazy<EditorOptionDefinition, IProviderMetadata>>()) {
        }

        /// <summary>
        /// Creates the factory.
        /// </summary>
        /// <param name="optionDefinitions">The definitions extensions export.</param>
        /// <param name="errorHandler">Receives the exceptions of definitions that cannot be created; <see cref="ExtensionErrorHandler.Default"/> when <see langword="null"/>.</param>
        [ImportingConstructor]
        public EditorOptionsFactoryService(
            [ImportMany] IEnumerable<Lazy<EditorOptionDefinition, IProviderMetadata>> optionDefinitions,
            [Import(AllowDefault = true)] IExtensionErrorHandler? errorHandler = null) {
            Requires.NotNull(optionDefinitions, nameof(optionDefinitions));
            IExtensionErrorHandler errors = errorHandler ?? ExtensionErrorHandler.Default;
            AddBuiltIn(typeof(DefaultOptions).Assembly, errors);
            AddBuiltIn(typeof(DefaultTextViewOptions).Assembly, errors);
            AddBuiltIn(typeof(EditorOptionsFactoryService).Assembly, errors);
            foreach (Lazy<EditorOptionDefinition, IProviderMetadata> definition in optionDefinitions) {
                try {
                    definitions[definition.Value.Name] = definition.Value;
                } catch (Exception e) {
                    errors.HandleError(definition, e);
                }
            }
            GlobalOptions = new EditorOptions(this, null, null);
        }

        /// <summary>
        /// Gets the global options, the root of every scope.
        /// </summary>
        public IEditorOptions GlobalOptions { get; }

        internal IEnumerable<EditorOptionDefinition> Definitions => definitions.Values;

        /// <summary>
        /// Creates options that belong to no scope, inheriting from the global ones.
        /// </summary>
        /// <returns>The options.</returns>
        public IEditorOptions CreateOptions() => new EditorOptions(this, null, (EditorOptions)GlobalOptions);

        /// <summary>
        /// Gets the options of a scope, such as a buffer or a view, created on first use. They inherit from the global ones.
        /// </summary>
        /// <param name="scope">The scope.</param>
        /// <returns>The options, kept in the scope's properties.</returns>
        public IEditorOptions GetOptions(IPropertyOwner scope) {
            Requires.NotNull(scope, nameof(scope));
            return scope.Properties.GetOrCreateSingletonProperty(typeof(IEditorOptions), () => new EditorOptions(this, scope, (EditorOptions)GlobalOptions));
        }

        internal EditorOptionDefinition? GetDefinition(string optionId) => definitions.TryGetValue(optionId, out EditorOptionDefinition? d) ? d : null;

        void AddBuiltIn(Assembly assembly, IExtensionErrorHandler errors) {
            Type[] types;
            try {
                types = assembly.GetTypes();
            } catch (ReflectionTypeLoadException e) {
                types = e.Types.Where(t => t != null).ToArray()!;
            }
            foreach (Type type in types) {
                if (type.IsAbstract || type.ContainsGenericParameters || !typeof(EditorOptionDefinition).IsAssignableFrom(type) || type.GetConstructor(Type.EmptyTypes) == null) {
                    continue;
                }
                try {
                    EditorOptionDefinition definition = (EditorOptionDefinition)Activator.CreateInstance(type)!;
                    definitions[definition.Name] = definition;
                } catch (Exception e) {
                    if (errors is IExtensionErrorHandler2 logger) {
                        logger.LogError(type, e);
                    } else {
                        errors.HandleError(type, e);
                    }
                }
            }
        }
    }
}
