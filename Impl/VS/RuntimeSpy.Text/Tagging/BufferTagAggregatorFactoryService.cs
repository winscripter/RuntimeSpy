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
using Microsoft.VisualStudio.Text.Projection;
using Microsoft.VisualStudio.Text.Tagging;
using RuntimeSpy.Text.Composition;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;

namespace RuntimeSpy.Text.Tagging {
    /// <summary>
    /// Creates tag aggregators, which gather the tags of every tagger of a buffer and of the buffers it is projected from.
    /// </summary>
    /// <remarks>
    /// Tagger providers are exported as in Visual Studio, with <c>[ContentType]</c> and <c>[TagType]</c>. A provider
    /// gives taggers to an aggregator of <c>T</c> when one of its tag types is a <c>T</c>, for every buffer of a content
    /// type it declares (or derives from).
    /// </remarks>
    [Export(typeof(IBufferTagAggregatorFactoryService))]
    public sealed class BufferTagAggregatorFactoryService : IBufferTagAggregatorFactoryService {
        readonly List<Lazy<ITaggerProvider, IProviderMetadata>> providers;

        /// <summary>
        /// Creates the factory.
        /// </summary>
        /// <param name="taggerProviders">The tagger providers, with their metadata.</param>
        /// <param name="bufferGraphFactory">Creates the graphs that tags are mapped through.</param>
        /// <param name="errorHandler">Receives the exceptions thrown by taggers; <see cref="ExtensionErrorHandler.Default"/> when <see langword="null"/>.</param>
        [ImportingConstructor]
        public BufferTagAggregatorFactoryService(
            [ImportMany] IEnumerable<Lazy<ITaggerProvider, IProviderMetadata>> taggerProviders,
            IBufferGraphFactoryService bufferGraphFactory,
            [Import(AllowDefault = true)] IExtensionErrorHandler? errorHandler = null) {
            Requires.NotNull(taggerProviders, nameof(taggerProviders));
            providers = ExtensionSelection.Order(taggerProviders).ToList();
            BufferGraphFactory = bufferGraphFactory ?? throw new ArgumentNullException(nameof(bufferGraphFactory));
            ErrorHandler = errorHandler ?? ExtensionErrorHandler.Default;
        }

        internal IBufferGraphFactoryService BufferGraphFactory { get; }

        internal IExtensionErrorHandler ErrorHandler { get; }

        /// <summary>
        /// Creates an aggregator of the tags of a buffer and of its source buffers.
        /// </summary>
        /// <typeparam name="T">The tag type.</typeparam>
        /// <param name="textBuffer">The buffer.</param>
        /// <returns>The aggregator. Dispose it when done, to dispose its taggers.</returns>
        public ITagAggregator<T> CreateTagAggregator<T>(ITextBuffer textBuffer) where T : ITag => CreateTagAggregator<T>(textBuffer, TagAggregatorOptions.None);

        /// <summary>
        /// Creates an aggregator of the tags of a buffer and of its source buffers.
        /// </summary>
        /// <typeparam name="T">The tag type.</typeparam>
        /// <param name="textBuffer">The buffer.</param>
        /// <param name="options">The options, which may also be <see cref="TagAggregatorOptions2"/> values.</param>
        /// <returns>The aggregator. Dispose it when done, to dispose its taggers.</returns>
        public ITagAggregator<T> CreateTagAggregator<T>(ITextBuffer textBuffer, TagAggregatorOptions options) where T : ITag {
            Requires.NotNull(textBuffer, nameof(textBuffer));
            return new TagAggregator<T>(this, textBuffer, (TagAggregatorOptions2)(int)options);
        }

        /// <summary>
        /// Creates the taggers of every provider that tags a buffer with tags of a type.
        /// </summary>
        internal List<ITagger<T>> CreateTaggers<T>(ITextBuffer buffer) where T : ITag {
            List<ITagger<T>> taggers = new();
            foreach (Lazy<ITaggerProvider, IProviderMetadata> provider in providers) {
                if (ExtensionSelection.Match(provider.Metadata, buffer.ContentType) < 0 || !Produces<T>(provider.Metadata)) {
                    continue;
                }
                try {
                    ITagger<T>? tagger = provider.Value.CreateTagger<T>(buffer);
                    if (tagger != null) {
                        taggers.Add(tagger);
                    }
                } catch (Exception e) {
                    ErrorHandler.HandleError(provider.Value, e);
                }
            }
            return taggers;
        }

        internal static bool Produces<T>(IProviderMetadata metadata) {
            foreach (Type tagType in metadata.TagTypes ?? Enumerable.Empty<Type>()) {
                if (typeof(T).IsAssignableFrom(tagType)) {
                    return true;
                }
            }
            return false;
        }
    }
}
