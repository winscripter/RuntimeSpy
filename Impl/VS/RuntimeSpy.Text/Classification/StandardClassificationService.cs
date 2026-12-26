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
using System.ComponentModel.Composition;

namespace RuntimeSpy.Text.Classification {
    /// <summary>
    /// Gives the predefined classification types by property, for classifiers that use the standard kinds of text.
    /// </summary>
    [Export(typeof(IStandardClassificationService))]
    public sealed class StandardClassificationService : IStandardClassificationService {
        readonly IClassificationTypeRegistryService registry;

        /// <summary>
        /// Creates the service.
        /// </summary>
        /// <param name="registry">The registry holding the predefined types.</param>
        [ImportingConstructor]
        public StandardClassificationService(IClassificationTypeRegistryService registry) {
            this.registry = registry ?? throw new System.ArgumentNullException(nameof(registry));
        }

        /// <inheritdoc/>
        public IClassificationType NaturalLanguage => Get(PredefinedClassificationTypeNames.NaturalLanguage);

        /// <inheritdoc/>
        public IClassificationType FormalLanguage => Get(PredefinedClassificationTypeNames.FormalLanguage);

        /// <inheritdoc/>
        public IClassificationType Comment => Get(PredefinedClassificationTypeNames.Comment);

        /// <inheritdoc/>
        public IClassificationType Identifier => Get(PredefinedClassificationTypeNames.Identifier);

        /// <inheritdoc/>
        public IClassificationType Keyword => Get(PredefinedClassificationTypeNames.Keyword);

        /// <inheritdoc/>
        public IClassificationType WhiteSpace => Get(PredefinedClassificationTypeNames.WhiteSpace);

        /// <inheritdoc/>
        public IClassificationType Operator => Get(PredefinedClassificationTypeNames.Operator);

        /// <inheritdoc/>
        public IClassificationType Literal => Get(PredefinedClassificationTypeNames.Literal);

        /// <inheritdoc/>
        public IClassificationType NumberLiteral => Get(PredefinedClassificationTypeNames.Number);

        /// <inheritdoc/>
        public IClassificationType StringLiteral => Get(PredefinedClassificationTypeNames.String);

        /// <inheritdoc/>
        public IClassificationType CharacterLiteral => Get(PredefinedClassificationTypeNames.Character);

        /// <inheritdoc/>
        public IClassificationType Other => Get(PredefinedClassificationTypeNames.Other);

        /// <inheritdoc/>
        public IClassificationType ExcludedCode => Get(PredefinedClassificationTypeNames.ExcludedCode);

        /// <inheritdoc/>
        public IClassificationType PreprocessorKeyword => Get(PredefinedClassificationTypeNames.PreprocessorKeyword);

        /// <inheritdoc/>
        public IClassificationType SymbolDefinition => Get(PredefinedClassificationTypeNames.SymbolDefinition);

        /// <inheritdoc/>
        public IClassificationType SymbolReference => Get(PredefinedClassificationTypeNames.SymbolReference);

        /// <inheritdoc/>
        public IClassificationType BidirectionalTextControlCharacter => Get(PredefinedClassificationTypeNames.BidirectionalTextControlCharacter);

        IClassificationType Get(string name) {
            IClassificationType? type = registry.GetClassificationType(name);
            Assumes.NotNull(type);
            return type;
        }
    }
}
