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
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Text.Tagging;
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Composition;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Threading;

namespace RuntimeSpy.Text.Classification {
    /// <summary>
    /// Turns the classifiers that classifier providers give into a tagger of <see cref="ClassificationTag"/>s,
    /// so that classifications go through tag aggregators, and so through projection buffers.
    /// </summary>
    /// <remarks>
    /// Classifier providers are exported as in Visual Studio, with <c>[ContentType]</c>. Without MEF, give
    /// this provider to the <see cref="Tagging.BufferTagAggregatorFactoryService"/> along with the other tagger providers.
    /// </remarks>
    [Export(typeof(ITaggerProvider))]
    [ContentType(ExtensionSelection.AnyContentType)]
    [TagType(typeof(ClassificationTag))]
    public sealed class ClassifierTaggerProvider : ITaggerProvider {
        readonly List<Lazy<IClassifierProvider, IProviderMetadata>> classifierProviders;
        readonly IExtensionErrorHandler errorHandler;

        /// <summary>
        /// Creates the provider.
        /// </summary>
        /// <param name="classifierProviders">The classifier providers, with their metadata.</param>
        /// <param name="errorHandler">Receives the exceptions thrown by classifiers; <see cref="ExtensionErrorHandler.Default"/> when <see langword="null"/>.</param>
        [ImportingConstructor]
        public ClassifierTaggerProvider(
            [ImportMany] IEnumerable<Lazy<IClassifierProvider, IProviderMetadata>> classifierProviders,
            [Import(AllowDefault = true)] IExtensionErrorHandler? errorHandler = null) {
            Requires.NotNull(classifierProviders, nameof(classifierProviders));
            this.classifierProviders = ExtensionSelection.Order(classifierProviders).ToList();
            this.errorHandler = errorHandler ?? ExtensionErrorHandler.Default;
        }

        /// <summary>
        /// Creates a tagger of the classifications of every classifier of the buffer's content type.
        /// </summary>
        /// <typeparam name="T">The tag type; a type that <see cref="ClassificationTag"/> is.</typeparam>
        /// <param name="buffer">The buffer.</param>
        /// <returns>The tagger, or <see langword="null"/> when no classifier applies.</returns>
        public ITagger<T>? CreateTagger<T>(ITextBuffer buffer) where T : ITag {
            Requires.NotNull(buffer, nameof(buffer));
            if (!typeof(T).IsAssignableFrom(typeof(ClassificationTag))) {
                return null;
            }
            List<IClassifier> classifiers = new();
            foreach (Lazy<IClassifierProvider, IProviderMetadata> provider in classifierProviders) {
                if (ExtensionSelection.Match(provider.Metadata, buffer.ContentType) < 0) {
                    continue;
                }
                try {
                    IClassifier? classifier = provider.Value.GetClassifier(buffer);
                    if (classifier != null) {
                        classifiers.Add(classifier);
                    }
                } catch (Exception e) {
                    errorHandler.HandleError(provider.Value, e);
                }
            }
            return classifiers.Count == 0 ? null : (ITagger<T>)(object)new ClassifierTagger(classifiers);
        }

        /// <summary>
        /// The classifications of some classifiers, as tags.
        /// </summary>
        sealed class ClassifierTagger : IAccurateTagger<ClassificationTag>, IDisposable {
            readonly List<IClassifier> classifiers;

            public ClassifierTagger(List<IClassifier> classifiers) {
                this.classifiers = classifiers;
                foreach (IClassifier classifier in classifiers) {
                    classifier.ClassificationChanged += OnClassificationChanged;
                }
            }

            public event EventHandler<SnapshotSpanEventArgs>? TagsChanged;

            public IEnumerable<ITagSpan<ClassificationTag>> GetTags(NormalizedSnapshotSpanCollection spans) {
                foreach (IClassifier classifier in classifiers) {
                    foreach (SnapshotSpan span in spans) {
                        foreach (ClassificationSpan c in classifier.GetClassificationSpans(span)) {
                            yield return new TagSpan<ClassificationTag>(c.Span, new ClassificationTag(c.ClassificationType));
                        }
                    }
                }
            }

            public IEnumerable<ITagSpan<ClassificationTag>> GetAllTags(NormalizedSnapshotSpanCollection spans, CancellationToken cancel) {
                foreach (IClassifier classifier in classifiers) {
                    foreach (SnapshotSpan span in spans) {
                        cancel.ThrowIfCancellationRequested();
                        IList<ClassificationSpan> classified = classifier is IAccurateClassifier exact
                            ? exact.GetAllClassificationSpans(span, cancel)
                            : classifier.GetClassificationSpans(span);
                        foreach (ClassificationSpan c in classified) {
                            yield return new TagSpan<ClassificationTag>(c.Span, new ClassificationTag(c.ClassificationType));
                        }
                    }
                }
            }

            public void Dispose() {
                foreach (IClassifier classifier in classifiers) {
                    classifier.ClassificationChanged -= OnClassificationChanged;
                }
            }

            void OnClassificationChanged(object? sender, ClassificationChangedEventArgs e) => TagsChanged?.Invoke(this, new SnapshotSpanEventArgs(e.ChangeSpan));
        }
    }
}
