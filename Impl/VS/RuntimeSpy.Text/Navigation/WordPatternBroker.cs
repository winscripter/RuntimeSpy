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
using Microsoft.VisualStudio.Text.Configuration;
using RuntimeSpy.Text.Composition;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace RuntimeSpy.Text.Navigation {
    /// <summary>
    /// Gives the regular expression of a word at a position, from the word pattern provider of the buffer's content type.
    /// </summary>
    [Export(typeof(IWordPatternBroker))]
    public sealed class WordPatternBroker : IWordPatternBroker {
        readonly List<Lazy<IWordPatternProviderFactory, IProviderMetadata>> factories;
        readonly IExtensionErrorHandler errorHandler;

        /// <summary>
        /// Creates the broker.
        /// </summary>
        /// <param name="providerFactories">The word pattern provider factories, with their metadata.</param>
        /// <param name="errorHandler">Receives the exceptions thrown by providers; <see cref="ExtensionErrorHandler.Default"/> when <see langword="null"/>.</param>
        [ImportingConstructor]
        public WordPatternBroker(
            [ImportMany] IEnumerable<Lazy<IWordPatternProviderFactory, IProviderMetadata>> providerFactories,
            [Import(AllowDefault = true)] IExtensionErrorHandler? errorHandler = null) {
            Requires.NotNull(providerFactories, nameof(providerFactories));
            factories = providerFactories.ToList();
            this.errorHandler = errorHandler ?? ExtensionErrorHandler.Default;
        }

        /// <summary>
        /// Gets the regular expression matching whole words at a position.
        /// </summary>
        /// <param name="snapshotPoint">The position.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The pattern, or an empty string when no provider applies.</returns>
        public async Task<string> GetWordPatternExpressionAsync(SnapshotPoint snapshotPoint, CancellationToken cancellationToken) {
            ITextBuffer buffer = snapshotPoint.Snapshot.TextBuffer;
            IWordPatternProvider? provider = GetProvider(buffer);
            if (provider == null) {
                return string.Empty;
            }
            try {
                return await provider.GetWordPatternRegexAsync(snapshotPoint, cancellationToken).ConfigureAwait(false) ?? string.Empty;
            } catch (OperationCanceledException) {
                throw;
            } catch (Exception e) {
                errorHandler.HandleError(provider, e);
                return string.Empty;
            }
        }

        IWordPatternProvider? GetProvider(ITextBuffer buffer) {
            Key key = new(buffer.ContentType);
            if (buffer.Properties.TryGetProperty(typeof(Key), out (Key, IWordPatternProvider?) cached) && ReferenceEquals(cached.Item1.ContentType, buffer.ContentType)) {
                return cached.Item2;
            }
            IWordPatternProvider? provider = null;
            Lazy<IWordPatternProviderFactory, IProviderMetadata>? factory = ExtensionSelection.Closest(factories, buffer.ContentType);
            if (factory != null) {
                try {
                    provider = factory.Value.Create(buffer);
                } catch (Exception e) {
                    errorHandler.HandleError(factory.Value, e);
                }
            }
            buffer.Properties[typeof(Key)] = (key, provider);
            return provider;
        }

        /// <summary>
        /// The content type a cached provider was created for.
        /// </summary>
        sealed class Key {
            public Key(Microsoft.VisualStudio.Utilities.IContentType contentType) {
                ContentType = contentType;
            }

            public Microsoft.VisualStudio.Utilities.IContentType ContentType { get; }
        }
    }
}
