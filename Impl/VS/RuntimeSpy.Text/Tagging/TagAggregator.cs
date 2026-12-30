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
using RuntimeSpy.Text.Projection;
using System;
using System.Collections.Generic;
using System.Threading;

namespace RuntimeSpy.Text.Tagging {
    /// <summary>
    /// Gathers the tags of the taggers of a buffer and of the buffers it is projected from, as mapping spans.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The aggregator keeps taggers for every buffer of its graph, and follows the graph: taggers are
    /// created for buffers that join it, disposed for buffers that leave it, and created again when a
    /// buffer's content type changes. With <see cref="TagAggregatorOptions.MapByContentType"/>, it only looks
    /// through projection buffers of the <c>projection</c> content type; with
    /// <see cref="TagAggregatorOptions2.NoProjection"/>, only at its own buffer.
    /// </para>
    /// <para>
    /// <see cref="BatchedTagsChanged"/> gathers the changes of a turn of the synchronization context the
    /// aggregator was created on, and is raised on it. Without one, it is raised with each change.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The tag type.</typeparam>
    sealed class TagAggregator<T> : IAccurateTagAggregator<T> where T : ITag {
        readonly Func<ITextBuffer, List<ITagger<T>>> createTaggers;
        readonly IExtensionErrorHandler errorHandler;
        readonly ITextBuffer topBuffer;
        readonly TagAggregatorOptions2 options;
        readonly SynchronizationContext? context;
        readonly Dictionary<ITextBuffer, List<ITagger<T>>> taggers = new();
        List<IMappingSpan>? batch;
        bool disposed;

        public TagAggregator(BufferTagAggregatorFactoryService factory, ITextBuffer topBuffer, TagAggregatorOptions2 options)
            : this(factory.BufferGraphFactory, factory.ErrorHandler, topBuffer, options, factory.CreateTaggers<T>) {
        }

        public TagAggregator(IBufferGraphFactoryService graphFactory, IExtensionErrorHandler errorHandler, ITextBuffer topBuffer, TagAggregatorOptions2 options, Func<ITextBuffer, List<ITagger<T>>> createTaggers) {
            this.createTaggers = createTaggers;
            this.errorHandler = errorHandler;
            this.topBuffer = topBuffer;
            this.options = options;
            context = SynchronizationContext.Current;
            BufferGraph = graphFactory.CreateBufferGraph(topBuffer);
            BufferGraph.GraphBuffersChanged += OnGraphBuffersChanged;
            BufferGraph.GraphBufferContentTypeChanged += OnGraphBufferContentTypeChanged;
            if ((options & TagAggregatorOptions2.DeferTaggerCreation) != 0 && context != null) {
                context.Post(_ => {
                    if (!disposed) {
                        Synchronize();
                        RaiseChangedEverywhere();
                    }
                }, null);
            } else {
                Synchronize();
            }
        }

        public event EventHandler<TagsChangedEventArgs>? TagsChanged;

        public event EventHandler<BatchedTagsChangedEventArgs>? BatchedTagsChanged;

        public IBufferGraph BufferGraph { get; }

        public IEnumerable<IMappingTagSpan<T>> GetTags(SnapshotSpan span) => GetTags(new NormalizedSnapshotSpanCollection(span));

        public IEnumerable<IMappingTagSpan<T>> GetTags(IMappingSpan span) {
            Requires.NotNull(span, nameof(span));
            return Collect(buffer => span.GetSpans(buffer), null);
        }

        public IEnumerable<IMappingTagSpan<T>> GetTags(NormalizedSnapshotSpanCollection snapshotSpans) {
            Requires.NotNull(snapshotSpans, nameof(snapshotSpans));
            return snapshotSpans.Count == 0 ? Array.Empty<IMappingTagSpan<T>>() : Collect(buffer => MapTo(snapshotSpans, buffer), null);
        }

        public IEnumerable<IMappingTagSpan<T>> GetAllTags(SnapshotSpan span, CancellationToken cancel) {
            return GetAllTags(new NormalizedSnapshotSpanCollection(span), cancel);
        }

        public IEnumerable<IMappingTagSpan<T>> GetAllTags(IMappingSpan span, CancellationToken cancel) {
            Requires.NotNull(span, nameof(span));
            return Collect(buffer => span.GetSpans(buffer), cancel);
        }

        public IEnumerable<IMappingTagSpan<T>> GetAllTags(NormalizedSnapshotSpanCollection snapshotSpans, CancellationToken cancel) {
            Requires.NotNull(snapshotSpans, nameof(snapshotSpans));
            return snapshotSpans.Count == 0 ? Array.Empty<IMappingTagSpan<T>>() : Collect(buffer => MapTo(snapshotSpans, buffer), cancel);
        }

        public void Dispose() {
            if (disposed) {
                return;
            }
            disposed = true;
            BufferGraph.GraphBuffersChanged -= OnGraphBuffersChanged;
            BufferGraph.GraphBufferContentTypeChanged -= OnGraphBufferContentTypeChanged;
            foreach (ITextBuffer buffer in new List<ITextBuffer>(taggers.Keys)) {
                Remove(buffer);
            }
        }

        /// <summary>
        /// Gets the tags of every tagger, each given the spans of its own buffer.
        /// </summary>
        /// <param name="map">Maps the request to a buffer.</param>
        /// <param name="accurate">When given, the cancellation of an accurate request, which accurate taggers answer with all their tags.</param>
        List<IMappingTagSpan<T>> Collect(Func<ITextBuffer, NormalizedSnapshotSpanCollection> map, CancellationToken? accurate) {
            List<IMappingTagSpan<T>> result = new();
            if (disposed) {
                return result;
            }
            foreach (KeyValuePair<ITextBuffer, List<ITagger<T>>> entry in new List<KeyValuePair<ITextBuffer, List<ITagger<T>>>>(taggers)) {
                if (entry.Value.Count == 0) {
                    continue;
                }
                NormalizedSnapshotSpanCollection spans = map(entry.Key);
                if (spans.Count == 0) {
                    continue;
                }
                foreach (ITagger<T> tagger in entry.Value) {
                    accurate?.ThrowIfCancellationRequested();
                    try {
                        IEnumerable<ITagSpan<T>>? tags = accurate.HasValue && tagger is IAccurateTagger<T> exact
                            ? exact.GetAllTags(spans, accurate.Value)
                            : tagger.GetTags(spans);
                        if (tags == null) {
                            continue;
                        }
                        foreach (ITagSpan<T> tag in tags) {
                            if (tag != null) {
                                result.Add(new MappingTagSpan<T>(BufferGraph.CreateMappingSpan(tag.Span, SpanTrackingMode.EdgeExclusive), tag.Tag));
                            }
                        }
                    } catch (OperationCanceledException) when (accurate.HasValue) {
                        throw;
                    } catch (Exception e) {
                        errorHandler.HandleError(tagger, e);
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// Maps spans of a buffer of the graph to another buffer of it, in its current snapshot.
        /// </summary>
        NormalizedSnapshotSpanCollection MapTo(NormalizedSnapshotSpanCollection spans, ITextBuffer buffer) {
            ITextSnapshot from = spans[0].Snapshot;
            if (ReferenceEquals(from.TextBuffer, buffer)) {
                return ReferenceEquals(from, buffer.CurrentSnapshot) ? spans : spans.CloneAndTrackTo(buffer.CurrentSnapshot, SpanTrackingMode.EdgeInclusive);
            }
            List<SnapshotSpan> mapped = new();
            foreach (SnapshotSpan span in spans) {
                NormalizedSnapshotSpanCollection down = BufferGraph.MapDownToBuffer(span, SpanTrackingMode.EdgeInclusive, buffer);
                mapped.AddRange(down.Count > 0 ? down : BufferGraph.MapUpToBuffer(span, SpanTrackingMode.EdgeInclusive, buffer));
            }
            return mapped.Count == 0 ? NormalizedSnapshotSpanCollection.Empty : new NormalizedSnapshotSpanCollection(mapped);
        }

        /// <summary>
        /// Gets the buffers to tag: the top one, and the buffers below it the options let the aggregator look through.
        /// </summary>
        HashSet<ITextBuffer> GetTaggedBuffers() {
            HashSet<ITextBuffer> result = new();
            Visit(topBuffer, result);
            return result;
        }

        void Visit(ITextBuffer buffer, HashSet<ITextBuffer> result) {
            if (!result.Add(buffer) || (options & TagAggregatorOptions2.NoProjection) != 0 || buffer is not IProjectionBufferBase projection) {
                return;
            }
            if ((options & TagAggregatorOptions2.MapByContentType) != 0
                && !ExtensionSelection.IsOfType(buffer.ContentType, ProjectionBufferFactoryService.ProjectionContentTypeName)) {
                return;
            }
            foreach (ITextBuffer source in projection.SourceBuffers) {
                Visit(source, result);
            }
        }

        /// <summary>
        /// Creates and removes taggers so that every tagged buffer has its own.
        /// </summary>
        void Synchronize() {
            HashSet<ITextBuffer> wanted = GetTaggedBuffers();
            foreach (ITextBuffer buffer in new List<ITextBuffer>(taggers.Keys)) {
                if (!wanted.Contains(buffer)) {
                    Remove(buffer);
                }
            }
            foreach (ITextBuffer buffer in wanted) {
                if (!taggers.ContainsKey(buffer)) {
                    List<ITagger<T>> created = createTaggers(buffer);
                    foreach (ITagger<T> tagger in created) {
                        tagger.TagsChanged += OnTaggerTagsChanged;
                    }
                    taggers[buffer] = created;
                }
            }
        }

        void Remove(ITextBuffer buffer) {
            if (!taggers.TryGetValue(buffer, out List<ITagger<T>>? list)) {
                return;
            }
            taggers.Remove(buffer);
            foreach (ITagger<T> tagger in list) {
                tagger.TagsChanged -= OnTaggerTagsChanged;
                if (tagger is IDisposable disposable) {
                    try {
                        disposable.Dispose();
                    } catch (Exception e) {
                        errorHandler.HandleError(tagger, e);
                    }
                }
            }
        }

        void OnGraphBuffersChanged(object? sender, GraphBuffersChangedEventArgs e) {
            if (!disposed) {
                Synchronize();
            }
        }

        void OnGraphBufferContentTypeChanged(object? sender, GraphBufferContentTypeChangedEventArgs e) {
            if (disposed) {
                return;
            }
            // Taggers depend on the content type, so the buffer gets new ones.
            Remove(e.TextBuffer);
            Synchronize();
            RaiseChanged(new SnapshotSpan(e.TextBuffer.CurrentSnapshot, 0, e.TextBuffer.CurrentSnapshot.Length));
        }

        void OnTaggerTagsChanged(object? sender, SnapshotSpanEventArgs e) {
            if (!disposed) {
                RaiseChanged(e.Span);
            }
        }

        void RaiseChangedEverywhere() {
            foreach (ITextBuffer buffer in taggers.Keys) {
                RaiseChanged(new SnapshotSpan(buffer.CurrentSnapshot, 0, buffer.CurrentSnapshot.Length));
            }
        }

        void RaiseChanged(SnapshotSpan span) {
            IMappingSpan mapping = BufferGraph.CreateMappingSpan(span, SpanTrackingMode.EdgeExclusive);
            Raise(TagsChanged, new TagsChangedEventArgs(mapping));
            if (BatchedTagsChanged == null) {
                return;
            }
            if (context == null) {
                Raise(BatchedTagsChanged, new BatchedTagsChangedEventArgs(new[] { mapping }));
                return;
            }
            if (batch == null) {
                batch = new List<IMappingSpan>();
                context.Post(_ => FlushBatch(), null);
            }
            batch.Add(mapping);
        }

        void FlushBatch() {
            List<IMappingSpan>? spans = batch;
            batch = null;
            if (spans != null && !disposed) {
                Raise(BatchedTagsChanged, new BatchedTagsChangedEventArgs(spans));
            }
        }

        void Raise<TArgs>(EventHandler<TArgs>? handlers, TArgs args) {
            if (handlers == null) {
                return;
            }
            foreach (EventHandler<TArgs> handler in handlers.GetInvocationList()) {
                try {
                    handler(this, args);
                } catch (Exception e) {
                    errorHandler.HandleError(handler, e);
                }
            }
        }
    }
}
