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
using Microsoft.VisualStudio.Language.StandardClassification;
using Microsoft.VisualStudio.Text.Classification;
using RuntimeSpy.Text.Composition;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;

namespace RuntimeSpy.Text.Classification {
    /// <summary>
    /// Knows every classification type: the predefined ones, those that extensions define, and transient ones.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Extensions define classification types as in Visual Studio, by exporting a
    /// <see cref="ClassificationTypeDefinition"/> with a <c>[Name]</c> and optional <c>[BaseDefinition]</c>s:
    /// <code>
    /// [Export(typeof(ClassificationTypeDefinition))]
    /// [Name("my keyword")]
    /// [BaseDefinition(PredefinedClassificationTypeNames.Keyword)]
    /// internal static ClassificationTypeDefinition MyKeyword;
    /// </code>
    /// </para>
    /// <para>
    /// The predefined types derive as in Visual Studio: comments, identifiers, keywords, operators,
    /// literals and the like are formal language, and strings, numbers and characters are literals.
    /// </para>
    /// </remarks>
    [Export(typeof(IClassificationTypeRegistryService))]
    public sealed class ClassificationTypeRegistryService : IClassificationTypeRegistryService {
        readonly Dictionary<(ClassificationLayer, string), ClassificationType> types = new();
        readonly Dictionary<string, ClassificationType> transients = new(StringComparer.Ordinal);
        readonly object gate = new();

        /// <summary>
        /// Creates the registry with the predefined classification types only.
        /// </summary>
        public ClassificationTypeRegistryService()
            : this(Enumerable.Empty<Lazy<ClassificationTypeDefinition, IProviderMetadata>>()) {
        }

        /// <summary>
        /// Creates the registry with the predefined classification types and the given definitions.
        /// </summary>
        /// <param name="definitions">The definitions extensions export, with their <c>[Name]</c> and <c>[BaseDefinition]</c>.</param>
        [ImportingConstructor]
        public ClassificationTypeRegistryService([ImportMany] IEnumerable<Lazy<ClassificationTypeDefinition, IProviderMetadata>> definitions) {
            Requires.NotNull(definitions, nameof(definitions));
            AddPredefined();
            List<IProviderMetadata> named = definitions.Select(d => d.Metadata).Where(m => !string.IsNullOrEmpty(m.Name)).ToList();
            // Create every type first, then link the bases, so definitions may name bases in any order.
            foreach (IProviderMetadata metadata in named) {
                if (Find(ClassificationLayer.Default, metadata.Name!) == null) {
                    Add(ClassificationLayer.Default, metadata.Name!, Enumerable.Empty<IClassificationType>());
                }
            }
            foreach (IProviderMetadata metadata in named) {
                ClassificationType type = Find(ClassificationLayer.Default, metadata.Name!)!;
                foreach (string baseName in metadata.BaseDefinition ?? Enumerable.Empty<string>()) {
                    ClassificationType? baseType = Find(ClassificationLayer.Default, baseName);
                    if (baseType != null && !ReferenceEquals(baseType, type)) {
                        type.AddBaseType(baseType);
                    }
                }
            }
        }

        /// <summary>
        /// Gets a classification type.
        /// </summary>
        /// <param name="type">The name, compared case-insensitively.</param>
        /// <returns>The type, or <see langword="null"/>.</returns>
        public IClassificationType? GetClassificationType(string type) {
            Requires.NotNull(type, nameof(type));
            lock (gate) {
                return Find(ClassificationLayer.Default, type) ?? types.Values.FirstOrDefault(t => string.Equals(t.Classification, type, StringComparison.OrdinalIgnoreCase));
            }
        }

        /// <summary>
        /// Gets a classification type of a layer.
        /// </summary>
        /// <param name="layer">The layer.</param>
        /// <param name="type">The name, compared case-insensitively.</param>
        /// <returns>The type, or <see langword="null"/>.</returns>
        public ILayeredClassificationType? GetClassificationType(ClassificationLayer layer, string type) {
            Requires.NotNull(type, nameof(type));
            lock (gate) {
                return Find(layer, type);
            }
        }

        /// <summary>
        /// Creates a classification type.
        /// </summary>
        /// <param name="type">The name.</param>
        /// <param name="baseTypes">The types it derives from.</param>
        /// <returns>The new type.</returns>
        /// <exception cref="InvalidOperationException">A type with this name exists.</exception>
        public IClassificationType CreateClassificationType(string type, IEnumerable<IClassificationType> baseTypes) {
            return CreateClassificationType(ClassificationLayer.Default, type, baseTypes);
        }

        /// <summary>
        /// Creates a classification type in a layer.
        /// </summary>
        /// <param name="layer">The layer.</param>
        /// <param name="type">The name.</param>
        /// <param name="baseTypes">The types it derives from.</param>
        /// <returns>The new type.</returns>
        /// <exception cref="InvalidOperationException">A type with this name exists in the layer.</exception>
        public ILayeredClassificationType CreateClassificationType(ClassificationLayer layer, string type, IEnumerable<IClassificationType> baseTypes) {
            Requires.NotNullOrEmpty(type, nameof(type));
            Requires.NotNull(baseTypes, nameof(baseTypes));
            lock (gate) {
                if (Find(layer, type) != null) {
                    throw new InvalidOperationException("The classification type '" + type + "' already exists.");
                }
                return Add(layer, type, baseTypes);
            }
        }

        /// <summary>
        /// Creates (or reuses) a type that derives from all of some types, to classify text that several classifiers classified.
        /// </summary>
        /// <param name="baseTypes">The types, at least one.</param>
        /// <returns>The transient type. The same set of base types gives the same transient type.</returns>
        /// <exception cref="InvalidOperationException"><paramref name="baseTypes"/> is empty.</exception>
        public IClassificationType CreateTransientClassificationType(IEnumerable<IClassificationType> baseTypes) {
            Requires.NotNull(baseTypes, nameof(baseTypes));
            List<IClassificationType> list = baseTypes.Distinct().OrderBy(t => t.Classification, StringComparer.OrdinalIgnoreCase).ToList();
            if (list.Count == 0) {
                throw new InvalidOperationException("A transient classification type needs at least one base type.");
            }
            return CreateTransientCore(list);
        }

        /// <summary>
        /// Creates (or reuses) a type that derives from all of some types.
        /// </summary>
        /// <param name="baseTypes">The types, at least one.</param>
        /// <returns>The transient type.</returns>
        public IClassificationType CreateTransientClassificationType(params IClassificationType[] baseTypes) {
            return CreateTransientClassificationType((IEnumerable<IClassificationType>)baseTypes);
        }

        IClassificationType CreateTransientCore(List<IClassificationType> list) {
            string key = string.Join(" - ", list.Select(t => t.Classification));
            lock (gate) {
                if (!transients.TryGetValue(key, out ClassificationType? type)) {
                    type = new ClassificationType("(TRANSIENT) " + key, list, ClassificationLayer.Default, isTransient: true);
                    transients[key] = type;
                }
                return type;
            }
        }

        ClassificationType? Find(ClassificationLayer layer, string name) {
            return types.TryGetValue((layer, name.ToUpperInvariant()), out ClassificationType? type) ? type : null;
        }

        ClassificationType Add(ClassificationLayer layer, string name, IEnumerable<IClassificationType> baseTypes) {
            ClassificationType type = new(name, baseTypes, layer, isTransient: false);
            types[(layer, name.ToUpperInvariant())] = type;
            return type;
        }

        void AddPredefined() {
            ClassificationType text = Add(ClassificationLayer.Default, PredefinedClassificationTypeNames.Text, Array.Empty<IClassificationType>());
            Add(ClassificationLayer.Default, PredefinedClassificationTypeNames.NaturalLanguage, new[] { text });
            ClassificationType formal = Add(ClassificationLayer.Default, PredefinedClassificationTypeNames.FormalLanguage, new[] { text });
            IClassificationType[] formalBase = { formal };
            foreach (string name in new[] {
                PredefinedClassificationTypeNames.Comment,
                PredefinedClassificationTypeNames.Identifier,
                PredefinedClassificationTypeNames.Keyword,
                PredefinedClassificationTypeNames.WhiteSpace,
                PredefinedClassificationTypeNames.Operator,
                PredefinedClassificationTypeNames.Punctuation,
                PredefinedClassificationTypeNames.Other,
                PredefinedClassificationTypeNames.ExcludedCode,
                PredefinedClassificationTypeNames.PreprocessorKeyword,
                PredefinedClassificationTypeNames.SymbolDefinition,
                PredefinedClassificationTypeNames.SymbolReference,
                PredefinedClassificationTypeNames.Method,
                PredefinedClassificationTypeNames.Type,
                PredefinedClassificationTypeNames.MarkupNode,
                PredefinedClassificationTypeNames.MarkupAttribute,
                PredefinedClassificationTypeNames.MarkupAttributeValue,
                PredefinedClassificationTypeNames.BidirectionalTextControlCharacter,
            }) {
                Add(ClassificationLayer.Default, name, formalBase);
            }
            ClassificationType literal = Add(ClassificationLayer.Default, PredefinedClassificationTypeNames.Literal, formalBase);
            IClassificationType[] literalBase = { literal };
            Add(ClassificationLayer.Default, PredefinedClassificationTypeNames.String, literalBase);
            Add(ClassificationLayer.Default, PredefinedClassificationTypeNames.Number, literalBase);
            Add(ClassificationLayer.Default, PredefinedClassificationTypeNames.Character, literalBase);
            foreach (string name in new[] {
                PredefinedClassificationTypeNames.BracePairLevelOne,
                PredefinedClassificationTypeNames.BracePairLevelTwo,
                PredefinedClassificationTypeNames.BracePairLevelThree,
                PredefinedClassificationTypeNames.MismatchedBrace,
                PredefinedClassificationTypeNames.PeekBackground,
                PredefinedClassificationTypeNames.PeekBackgroundUnfocused,
                PredefinedClassificationTypeNames.PeekFocusedBorder,
                PredefinedClassificationTypeNames.PeekHistorySelected,
                PredefinedClassificationTypeNames.PeekHistoryHovered,
                PredefinedClassificationTypeNames.PeekLabelText,
                PredefinedClassificationTypeNames.PeekHighlightedText,
                PredefinedClassificationTypeNames.PeekHighlightedTextUnfocused,
            }) {
                Add(ClassificationLayer.Default, name, Array.Empty<IClassificationType>());
            }
        }
    }
}
