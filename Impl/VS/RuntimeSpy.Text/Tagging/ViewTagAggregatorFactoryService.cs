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
using Microsoft.VisualStudio.Text.Projection;
using Microsoft.VisualStudio.Text.Tagging;
using RuntimeSpy.Text.Composition;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;

namespace RuntimeSpy.Text.Tagging {
    /// <summary>
    /// Creates tag aggregators of text views: the tags of every buffer in a view's buffer graph, from both
    /// buffer tagger providers and view tagger providers.
    /// </summary>
    /// <remarks>
    /// A view tagger provider gives taggers when its content type and tag type apply, and when the view has one
    /// of its <c>[TextViewRole]</c> roles (or it declares none). An aggregator is disposed when its view closes.
    /// </remarks>
    [Export(typeof(IViewTagAggregatorFactoryService))]
    public sealed class ViewTagAggregatorFactoryService : IViewTagAggregatorFactoryService {
        readonly List<Lazy<ITaggerProvider, IProviderMetadata>> bufferProviders;
        readonly List<Lazy<IViewTaggerProvider, IProviderMetadata>> viewProviders;
        readonly IBufferGraphFactoryService bufferGraphFactory;
        readonly IExtensionErrorHandler errorHandler;

        /// <summary>
        /// Creates the factory.
        /// </summary>
        /// <param name="taggerProviders">The buffer tagger providers, with their metadata.</param>
        /// <param name="viewTaggerProviders">The view tagger providers, with their metadata.</param>
        /// <param name="bufferGraphFactory">Creates the graphs that tags are mapped through.</param>
        /// <param name="errorHandler">Receives the exceptions thrown by taggers; <see cref="ExtensionErrorHandler.Default"/> when <see langword="null"/>.</param>
        [ImportingConstructor]
        public ViewTagAggregatorFactoryService(
            [ImportMany] IEnumerable<Lazy<ITaggerProvider, IProviderMetadata>> taggerProviders,
            [ImportMany] IEnumerable<Lazy<IViewTaggerProvider, IProviderMetadata>> viewTaggerProviders,
            IBufferGraphFactoryService bufferGraphFactory,
            [Import(AllowDefault = true)] IExtensionErrorHandler? errorHandler = null) {
            Requires.NotNull(taggerProviders, nameof(taggerProviders));
            Requires.NotNull(viewTaggerProviders, nameof(viewTaggerProviders));
            bufferProviders = ExtensionSelection.Order(taggerProviders).ToList();
            viewProviders = ExtensionSelection.Order(viewTaggerProviders).ToList();
            this.bufferGraphFactory = bufferGraphFactory ?? throw new ArgumentNullException(nameof(bufferGraphFactory));
            this.errorHandler = errorHandler ?? ExtensionErrorHandler.Default;
        }

        /// <summary>
        /// Creates an aggregator of the tags of a view.
        /// </summary>
        /// <typeparam name="T">The tag type.</typeparam>
        /// <param name="textView">The view.</param>
        /// <returns>The aggregator.</returns>
        public ITagAggregator<T> CreateTagAggregator<T>(ITextView textView) where T : ITag => CreateTagAggregator<T>(textView, TagAggregatorOptions.None);

        /// <summary>
        /// Creates an aggregator of the tags of a view.
        /// </summary>
        /// <typeparam name="T">The tag type.</typeparam>
        /// <param name="textView">The view.</param>
        /// <param name="options">The options, which may also be <see cref="TagAggregatorOptions2"/> values.</param>
        /// <returns>The aggregator.</returns>
        public ITagAggregator<T> CreateTagAggregator<T>(ITextView textView, TagAggregatorOptions options) where T : ITag {
            Requires.NotNull(textView, nameof(textView));
            if (textView.IsClosed) {
                throw new InvalidOperationException("The text view is closed.");
            }
            TagAggregator<T> aggregator = new(bufferGraphFactory, errorHandler, textView.TextViewModel.VisualBuffer, (TagAggregatorOptions2)(int)options, buffer => CreateTaggers<T>(textView, buffer));
            textView.Closed += (sender, e) => aggregator.Dispose();
            return aggregator;
        }

        List<ITagger<T>> CreateTaggers<T>(ITextView view, ITextBuffer buffer) where T : ITag {
            List<ITagger<T>> taggers = new();
            foreach (Lazy<ITaggerProvider, IProviderMetadata> provider in bufferProviders) {
                if (ExtensionSelection.Match(provider.Metadata, buffer.ContentType) < 0 || !BufferTagAggregatorFactoryService.Produces<T>(provider.Metadata)) {
                    continue;
                }
                try {
                    ITagger<T>? tagger = provider.Value.CreateTagger<T>(buffer);
                    if (tagger != null) {
                        taggers.Add(tagger);
                    }
                } catch (Exception e) {
                    errorHandler.HandleError(provider.Value, e);
                }
            }
            foreach (Lazy<IViewTaggerProvider, IProviderMetadata> provider in viewProviders) {
                if (ExtensionSelection.Match(provider.Metadata, buffer.ContentType) < 0 || !BufferTagAggregatorFactoryService.Produces<T>(provider.Metadata)) {
                    continue;
                }
                IEnumerable<string>? roles = provider.Metadata.TextViewRoles;
                if (roles != null && roles.Any() && !view.Roles.ContainsAny(roles)) {
                    continue;
                }
                try {
                    ITagger<T>? tagger = provider.Value.CreateTagger<T>(view, buffer);
                    if (tagger != null) {
                        taggers.Add(tagger);
                    }
                } catch (Exception e) {
                    errorHandler.HandleError(provider.Value, e);
                }
            }
            return taggers;
        }
    }
}
