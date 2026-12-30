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
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Threading;

namespace RuntimeSpy.Text.Classification {
    /// <summary>
    /// Gives each buffer one classifier that combines the classifications of every classifier and
    /// <see cref="IClassificationTag"/> tagger of the buffer and of the buffers it is projected from.
    /// </summary>
    [Export(typeof(IClassifierAggregatorService))]
    public sealed class ClassifierAggregatorService : IClassifierAggregatorService {
        readonly IBufferTagAggregatorFactoryService tagAggregatorFactory;
        readonly IClassificationTypeRegistryService registry;

        /// <summary>
        /// Creates the service.
        /// </summary>
        /// <param name="tagAggregatorFactory">Creates the tag aggregators of classification tags.</param>
        /// <param name="registry">Creates the transient types of overlapping classifications.</param>
        [ImportingConstructor]
        public ClassifierAggregatorService(IBufferTagAggregatorFactoryService tagAggregatorFactory, IClassificationTypeRegistryService registry) {
            this.tagAggregatorFactory = tagAggregatorFactory ?? throw new ArgumentNullException(nameof(tagAggregatorFactory));
            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        /// <summary>
        /// Gets the classifier of a buffer, created on first use and kept in its properties.
        /// </summary>
        /// <param name="textBuffer">The buffer.</param>
        /// <returns>The classifier.</returns>
        public IClassifier GetClassifier(ITextBuffer textBuffer) {
            Requires.NotNull(textBuffer, nameof(textBuffer));
            return textBuffer.Properties.GetOrCreateSingletonProperty(typeof(ClassifierAggregator), () => new ClassifierAggregator(
                textBuffer, tagAggregatorFactory.CreateTagAggregator<IClassificationTag>(textBuffer, TagAggregatorOptions.MapByContentType), registry));
        }
    }

    /// <summary>
    /// Classifies a buffer from the classification tags of its tag aggregator.
    /// </summary>
    /// <remarks>
    /// The spans returned never overlap and are sorted. Where classifications overlap, the text gets a
    /// transient classification type that derives from all of them.
    /// </remarks>
    sealed class ClassifierAggregator : IAccurateClassifier, IDisposable {
        readonly ITextBuffer buffer;
        readonly ITagAggregator<IClassificationTag> tags;
        readonly IClassificationTypeRegistryService registry;

        public ClassifierAggregator(ITextBuffer buffer, ITagAggregator<IClassificationTag> tags, IClassificationTypeRegistryService registry) {
            this.buffer = buffer;
            this.tags = tags;
            this.registry = registry;
            tags.TagsChanged += OnTagsChanged;
        }

        public event EventHandler<ClassificationChangedEventArgs>? ClassificationChanged;

        public IList<ClassificationSpan> GetClassificationSpans(SnapshotSpan span) => Classify(span, tags.GetTags(span));

        public IList<ClassificationSpan> GetAllClassificationSpans(SnapshotSpan span, CancellationToken cancel) {
            IEnumerable<IMappingTagSpan<IClassificationTag>> all = tags is IAccurateTagAggregator<IClassificationTag> accurate
                ? accurate.GetAllTags(span, cancel)
                : tags.GetTags(span);
            return Classify(span, all);
        }

        public void Dispose() {
            tags.TagsChanged -= OnTagsChanged;
            tags.Dispose();
        }

        /// <summary>
        /// Maps the tags to the span's snapshot, and splits them into spans that do not overlap.
        /// </summary>
        IList<ClassificationSpan> Classify(SnapshotSpan span, IEnumerable<IMappingTagSpan<IClassificationTag>> tagSpans) {
            List<(Span Span, IClassificationType Type)> pieces = new();
            foreach (IMappingTagSpan<IClassificationTag> tag in tagSpans) {
                foreach (SnapshotSpan mapped in tag.Span.GetSpans(span.Snapshot)) {
                    Span? part = mapped.Span.Intersection(span.Span);
                    if (part.HasValue && !part.Value.IsEmpty) {
                        pieces.Add((part.Value, tag.Tag.ClassificationType));
                    }
                }
            }
            List<ClassificationSpan> result = new();
            if (pieces.Count == 0) {
                return result;
            }
            SortedSet<int> bounds = new();
            foreach ((Span s, _) in pieces) {
                bounds.Add(s.Start);
                bounds.Add(s.End);
            }
            int[] points = bounds.ToArray();
            int previousEnd = -1;
            List<IClassificationType>? previousTypes = null;
            int previousStart = 0;
            for (int i = 0; i + 1 < points.Length; i++) {
                int from = points[i];
                int to = points[i + 1];
                List<IClassificationType> covering = pieces.Where(p => p.Span.Start <= from && to <= p.Span.End).Select(p => p.Type).Distinct().ToList();
                if (covering.Count == 0) {
                    Flush(span.Snapshot, result, previousStart, previousEnd, previousTypes);
                    previousTypes = null;
                    continue;
                }
                if (previousTypes != null && previousEnd == from && SameTypes(previousTypes, covering)) {
                    previousEnd = to;
                    continue;
                }
                Flush(span.Snapshot, result, previousStart, previousEnd, previousTypes);
                previousStart = from;
                previousEnd = to;
                previousTypes = covering;
            }
            Flush(span.Snapshot, result, previousStart, previousEnd, previousTypes);
            return result;
        }

        void Flush(ITextSnapshot snapshot, List<ClassificationSpan> result, int start, int end, List<IClassificationType>? types) {
            if (types == null || end <= start) {
                return;
            }
            IClassificationType type = types.Count == 1 ? types[0] : registry.CreateTransientClassificationType(types);
            result.Add(new ClassificationSpan(new SnapshotSpan(snapshot, Span.FromBounds(start, end)), type));
        }

        static bool SameTypes(List<IClassificationType> a, List<IClassificationType> b) => a.Count == b.Count && a.All(b.Contains);

        void OnTagsChanged(object? sender, TagsChangedEventArgs e) {
            EventHandler<ClassificationChangedEventArgs>? handler = ClassificationChanged;
            if (handler == null) {
                return;
            }
            foreach (SnapshotSpan span in e.Span.GetSpans(buffer)) {
                handler(this, new ClassificationChangedEventArgs(span));
            }
        }
    }
}
