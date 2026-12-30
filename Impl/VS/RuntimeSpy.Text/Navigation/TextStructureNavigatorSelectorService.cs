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
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Composition;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;

namespace RuntimeSpy.Text.Navigation {
    /// <summary>
    /// Picks the text structure navigator of a buffer: the one of the closest content type that has one.
    /// </summary>
    /// <remarks>
    /// Navigator providers are exported as in Visual Studio, with <c>[ContentType]</c>. A provider for the exact
    /// content type wins over one for a base type. When none applies, or a provider returns nothing,
    /// <see cref="PlainTextStructureNavigator"/> is used.
    /// </remarks>
    [Export(typeof(ITextStructureNavigatorSelectorService))]
    public sealed class TextStructureNavigatorSelectorService : ITextStructureNavigatorSelectorService {
        readonly List<Lazy<ITextStructureNavigatorProvider, IProviderMetadata>> providers;
        readonly IExtensionErrorHandler errorHandler;

        /// <summary>
        /// Creates the service.
        /// </summary>
        /// <param name="navigatorProviders">The navigator providers, with their metadata.</param>
        /// <param name="errorHandler">Receives the exceptions thrown by providers; <see cref="ExtensionErrorHandler.Default"/> when <see langword="null"/>.</param>
        [ImportingConstructor]
        public TextStructureNavigatorSelectorService(
            [ImportMany] IEnumerable<Lazy<ITextStructureNavigatorProvider, IProviderMetadata>> navigatorProviders,
            [Import(AllowDefault = true)] IExtensionErrorHandler? errorHandler = null) {
            Requires.NotNull(navigatorProviders, nameof(navigatorProviders));
            providers = navigatorProviders.ToList();
            this.errorHandler = errorHandler ?? ExtensionErrorHandler.Default;
        }

        /// <summary>
        /// Gets the navigator of a buffer, kept in its properties until its content type changes.
        /// </summary>
        /// <param name="textBuffer">The buffer.</param>
        /// <returns>The navigator.</returns>
        public ITextStructureNavigator GetTextStructureNavigator(ITextBuffer textBuffer) {
            Requires.NotNull(textBuffer, nameof(textBuffer));
            if (textBuffer.Properties.TryGetProperty(typeof(ITextStructureNavigator), out ITextStructureNavigator cached)) {
                return cached;
            }
            ITextStructureNavigator navigator = CreateTextStructureNavigator(textBuffer, textBuffer.ContentType);
            textBuffer.Properties.AddProperty(typeof(ITextStructureNavigator), navigator);
            textBuffer.ContentTypeChanged += OnContentTypeChanged;
            return navigator;
        }

        /// <summary>
        /// Creates a navigator for a buffer, as if it had a content type.
        /// </summary>
        /// <param name="textBuffer">The buffer.</param>
        /// <param name="contentType">The content type to pick the navigator for.</param>
        /// <returns>The navigator.</returns>
        public ITextStructureNavigator CreateTextStructureNavigator(ITextBuffer textBuffer, IContentType contentType) {
            Requires.NotNull(textBuffer, nameof(textBuffer));
            Requires.NotNull(contentType, nameof(contentType));
            List<Lazy<ITextStructureNavigatorProvider, IProviderMetadata>> candidates = providers
                .Where(p => ExtensionSelection.Match(p.Metadata, contentType) >= 0)
                .OrderBy(p => ExtensionSelection.Match(p.Metadata, contentType))
                .ToList();
            foreach (Lazy<ITextStructureNavigatorProvider, IProviderMetadata> provider in candidates) {
                try {
                    ITextStructureNavigator? navigator = provider.Value.CreateTextStructureNavigator(textBuffer);
                    if (navigator != null) {
                        return navigator;
                    }
                } catch (Exception e) {
                    errorHandler.HandleError(provider.Value, e);
                }
            }
            return new PlainTextStructureNavigator(contentType);
        }

        void OnContentTypeChanged(object? sender, ContentTypeChangedEventArgs e) {
            ITextBuffer buffer = e.After.TextBuffer;
            buffer.ContentTypeChanged -= OnContentTypeChanged;
            buffer.Properties.RemoveProperty(typeof(ITextStructureNavigator));
        }
    }
}
