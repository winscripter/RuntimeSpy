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
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RuntimeSpy.Text.Projection {
    /// <summary>
    /// A buffer and every buffer it is projected from, directly or through other projection buffers.
    /// Positions and spans map <em>down</em>, from projection buffers to their sources, and <em>up</em>, the other way.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Positions and spans given in an older snapshot are first tracked to the current snapshot of their
    /// buffer, with the given tracking mode. Results are in current snapshots.
    /// </para>
    /// <para>
    /// The graph follows changes of the source buffers of its projection buffers, and raises
    /// <see cref="GraphBuffersChanged"/> when buffers join or leave it.
    /// </para>
    /// </remarks>
    public sealed class BufferGraph : IBufferGraph {
        readonly IExtensionErrorHandler errorHandler;
        HashSet<ITextBuffer> buffers = new();
        Dictionary<ITextBuffer, List<IProjectionBufferBase>> consumers = new();

        internal BufferGraph(ITextBuffer topBuffer, IExtensionErrorHandler errorHandler) {
            TopBuffer = topBuffer;
            this.errorHandler = errorHandler;
            Rebuild(raise: false);
        }

        /// <summary>
        /// Raised when buffers joined or left the graph.
        /// </summary>
        public event EventHandler<GraphBuffersChangedEventArgs>? GraphBuffersChanged;

        /// <summary>
        /// Raised when the content type of a buffer of the graph changed.
        /// </summary>
        public event EventHandler<GraphBufferContentTypeChangedEventArgs>? GraphBufferContentTypeChanged;

        /// <summary>
        /// Gets the buffer at the top of the graph.
        /// </summary>
        public ITextBuffer TopBuffer { get; }

        /// <summary>
        /// Gets the buffers of the graph that a predicate selects.
        /// </summary>
        /// <param name="match">The predicate.</param>
        /// <returns>The buffers, the top one first.</returns>
        public Collection<ITextBuffer> GetTextBuffers(Predicate<ITextBuffer> match) {
            Requires.NotNull(match, nameof(match));
            Collection<ITextBuffer> result = new();
            foreach (ITextBuffer buffer in Ordered()) {
                if (match(buffer)) {
                    result.Add(buffer);
                }
            }
            return result;
        }

        /// <summary>
        /// Creates a point that can be mapped to any buffer of the graph.
        /// </summary>
        /// <param name="point">The point, in a buffer of the graph.</param>
        /// <param name="trackingMode">How the point tracks edits of its buffer.</param>
        /// <returns>The mapping point.</returns>
        public IMappingPoint CreateMappingPoint(SnapshotPoint point, PointTrackingMode trackingMode) => new MappingPoint(point, trackingMode, this);

        /// <summary>
        /// Creates a span that can be mapped to any buffer of the graph.
        /// </summary>
        /// <param name="span">The span, in a buffer of the graph.</param>
        /// <param name="trackingMode">How the span tracks edits of its buffer.</param>
        /// <returns>The mapping span.</returns>
        public IMappingSpan CreateMappingSpan(SnapshotSpan span, SpanTrackingMode trackingMode) => new MappingSpan(span, trackingMode, this);

        /// <summary>
        /// Maps a position down to a buffer.
        /// </summary>
        /// <param name="position">The position.</param>
        /// <param name="trackingMode">How to track it to the current snapshot.</param>
        /// <param name="targetBuffer">The buffer to map to.</param>
        /// <param name="affinity">Which source span to prefer on a seam.</param>
        /// <returns>The position in the current snapshot of <paramref name="targetBuffer"/>, or <see langword="null"/>.</returns>
        public SnapshotPoint? MapDownToBuffer(SnapshotPoint position, PointTrackingMode trackingMode, ITextBuffer targetBuffer, PositionAffinity affinity) {
            Requires.NotNull(targetBuffer, nameof(targetBuffer));
            return MapDown(position, trackingMode, s => ReferenceEquals(s.TextBuffer, targetBuffer), affinity);
        }

        /// <summary>
        /// Maps a position down to a snapshot.
        /// </summary>
        /// <param name="position">The position.</param>
        /// <param name="trackingMode">How to track positions between snapshots.</param>
        /// <param name="targetSnapshot">The snapshot to map to.</param>
        /// <param name="affinity">Which source span to prefer on a seam.</param>
        /// <returns>The position in <paramref name="targetSnapshot"/>, or <see langword="null"/>.</returns>
        public SnapshotPoint? MapDownToSnapshot(SnapshotPoint position, PointTrackingMode trackingMode, ITextSnapshot targetSnapshot, PositionAffinity affinity) {
            Requires.NotNull(targetSnapshot, nameof(targetSnapshot));
            SnapshotPoint? result = MapDownToBuffer(position, trackingMode, targetSnapshot.TextBuffer, affinity);
            return result?.TranslateTo(targetSnapshot, trackingMode);
        }

        /// <summary>
        /// Maps a position down to the first buffer whose snapshot a predicate selects.
        /// </summary>
        /// <param name="position">The position.</param>
        /// <param name="trackingMode">How to track it to the current snapshot.</param>
        /// <param name="match">Selects the snapshot to map to.</param>
        /// <param name="affinity">Which source span to prefer on a seam.</param>
        /// <returns>The position, or <see langword="null"/>.</returns>
        public SnapshotPoint? MapDownToFirstMatch(SnapshotPoint position, PointTrackingMode trackingMode, Predicate<ITextSnapshot> match, PositionAffinity affinity) {
            Requires.NotNull(match, nameof(match));
            return MapDown(position, trackingMode, s => match(s), affinity);
        }

        /// <summary>
        /// Maps a position down to where an insertion at it would go, choosing at seams like an edit would.
        /// </summary>
        /// <param name="position">The position.</param>
        /// <param name="trackingMode">How to track it to the current snapshot.</param>
        /// <param name="match">Selects the snapshot to map to.</param>
        /// <returns>The position, or <see langword="null"/>.</returns>
        public SnapshotPoint? MapDownToInsertionPoint(SnapshotPoint position, PointTrackingMode trackingMode, Predicate<ITextSnapshot> match) {
            Requires.NotNull(match, nameof(match));
            SnapshotPoint? current = ToCurrent(position, trackingMode);
            while (current.HasValue) {
                SnapshotPoint p = current.Value;
                if (match(p.Snapshot)) {
                    return p;
                }
                current = p.Snapshot is IProjectionSnapshot projection && projection.SpanCount > 0 ? projection.MapToSourceSnapshot(p.Position) : null;
            }
            return null;
        }

        /// <summary>
        /// Maps a span down to a buffer.
        /// </summary>
        /// <param name="span">The span.</param>
        /// <param name="trackingMode">How to track it to the current snapshot.</param>
        /// <param name="targetBuffer">The buffer to map to.</param>
        /// <returns>The spans in the current snapshot of <paramref name="targetBuffer"/>, possibly none.</returns>
        public NormalizedSnapshotSpanCollection MapDownToBuffer(SnapshotSpan span, SpanTrackingMode trackingMode, ITextBuffer targetBuffer) {
            Requires.NotNull(targetBuffer, nameof(targetBuffer));
            return MapDown(span, trackingMode, s => ReferenceEquals(s.TextBuffer, targetBuffer));
        }

        /// <summary>
        /// Maps a span down to a snapshot.
        /// </summary>
        /// <param name="span">The span.</param>
        /// <param name="trackingMode">How to track spans between snapshots.</param>
        /// <param name="targetSnapshot">The snapshot to map to.</param>
        /// <returns>The spans in <paramref name="targetSnapshot"/>, possibly none.</returns>
        public NormalizedSnapshotSpanCollection MapDownToSnapshot(SnapshotSpan span, SpanTrackingMode trackingMode, ITextSnapshot targetSnapshot) {
            Requires.NotNull(targetSnapshot, nameof(targetSnapshot));
            return TranslateAll(MapDownToBuffer(span, trackingMode, targetSnapshot.TextBuffer), targetSnapshot, trackingMode);
        }

        /// <summary>
        /// Maps a span down to the first buffer whose snapshot a predicate selects.
        /// </summary>
        /// <param name="span">The span.</param>
        /// <param name="trackingMode">How to track it to the current snapshot.</param>
        /// <param name="match">Selects the snapshot to map to.</param>
        /// <returns>The spans, possibly none.</returns>
        public NormalizedSnapshotSpanCollection MapDownToFirstMatch(SnapshotSpan span, SpanTrackingMode trackingMode, Predicate<ITextSnapshot> match) {
            Requires.NotNull(match, nameof(match));
            return MapDown(span, trackingMode, s => match(s));
        }

        /// <summary>
        /// Maps a position up to a buffer.
        /// </summary>
        /// <param name="point">The position.</param>
        /// <param name="trackingMode">How to track it to the current snapshot.</param>
        /// <param name="affinity">Which source span to prefer when the position is on the edge of two.</param>
        /// <param name="targetBuffer">The buffer to map to.</param>
        /// <returns>The position in the current snapshot of <paramref name="targetBuffer"/>, or <see langword="null"/>.</returns>
        public SnapshotPoint? MapUpToBuffer(SnapshotPoint point, PointTrackingMode trackingMode, PositionAffinity affinity, ITextBuffer targetBuffer) {
            Requires.NotNull(targetBuffer, nameof(targetBuffer));
            return MapUp(point, trackingMode, affinity, s => ReferenceEquals(s.TextBuffer, targetBuffer));
        }

        /// <summary>
        /// Maps a position up to a snapshot.
        /// </summary>
        /// <param name="point">The position.</param>
        /// <param name="trackingMode">How to track positions between snapshots.</param>
        /// <param name="affinity">Which source span to prefer when the position is on the edge of two.</param>
        /// <param name="targetSnapshot">The snapshot to map to.</param>
        /// <returns>The position in <paramref name="targetSnapshot"/>, or <see langword="null"/>.</returns>
        public SnapshotPoint? MapUpToSnapshot(SnapshotPoint point, PointTrackingMode trackingMode, PositionAffinity affinity, ITextSnapshot targetSnapshot) {
            Requires.NotNull(targetSnapshot, nameof(targetSnapshot));
            SnapshotPoint? result = MapUpToBuffer(point, trackingMode, affinity, targetSnapshot.TextBuffer);
            return result?.TranslateTo(targetSnapshot, trackingMode);
        }

        /// <summary>
        /// Maps a position up to the first buffer whose snapshot a predicate selects.
        /// </summary>
        /// <param name="point">The position.</param>
        /// <param name="trackingMode">How to track it to the current snapshot.</param>
        /// <param name="match">Selects the snapshot to map to.</param>
        /// <param name="affinity">Which source span to prefer when the position is on the edge of two.</param>
        /// <returns>The position, or <see langword="null"/>.</returns>
        public SnapshotPoint? MapUpToFirstMatch(SnapshotPoint point, PointTrackingMode trackingMode, Predicate<ITextSnapshot> match, PositionAffinity affinity) {
            Requires.NotNull(match, nameof(match));
            return MapUp(point, trackingMode, affinity, s => match(s));
        }

        /// <summary>
        /// Maps a span up to a buffer.
        /// </summary>
        /// <param name="span">The span.</param>
        /// <param name="trackingMode">How to track it to the current snapshot.</param>
        /// <param name="targetBuffer">The buffer to map to.</param>
        /// <returns>The spans in the current snapshot of <paramref name="targetBuffer"/>, possibly none.</returns>
        public NormalizedSnapshotSpanCollection MapUpToBuffer(SnapshotSpan span, SpanTrackingMode trackingMode, ITextBuffer targetBuffer) {
            Requires.NotNull(targetBuffer, nameof(targetBuffer));
            return MapUp(span, trackingMode, s => ReferenceEquals(s.TextBuffer, targetBuffer));
        }

        /// <summary>
        /// Maps a span up to a snapshot.
        /// </summary>
        /// <param name="span">The span.</param>
        /// <param name="trackingMode">How to track spans between snapshots.</param>
        /// <param name="targetSnapshot">The snapshot to map to.</param>
        /// <returns>The spans in <paramref name="targetSnapshot"/>, possibly none.</returns>
        public NormalizedSnapshotSpanCollection MapUpToSnapshot(SnapshotSpan span, SpanTrackingMode trackingMode, ITextSnapshot targetSnapshot) {
            Requires.NotNull(targetSnapshot, nameof(targetSnapshot));
            return TranslateAll(MapUpToBuffer(span, trackingMode, targetSnapshot.TextBuffer), targetSnapshot, trackingMode);
        }

        /// <summary>
        /// Maps a span up to the first buffer whose snapshot a predicate selects.
        /// </summary>
        /// <param name="span">The span.</param>
        /// <param name="trackingMode">How to track it to the current snapshot.</param>
        /// <param name="match">Selects the snapshot to map to.</param>
        /// <returns>The spans, possibly none.</returns>
        public NormalizedSnapshotSpanCollection MapUpToFirstMatch(SnapshotSpan span, SpanTrackingMode trackingMode, Predicate<ITextSnapshot> match) {
            Requires.NotNull(match, nameof(match));
            return MapUp(span, trackingMode, s => match(s));
        }

        SnapshotPoint? MapDown(SnapshotPoint position, PointTrackingMode trackingMode, Func<ITextSnapshot, bool> match, PositionAffinity affinity) {
            SnapshotPoint? current = ToCurrent(position, trackingMode);
            return current.HasValue ? Down(current.Value, match, affinity) : null;
        }

        static SnapshotPoint? Down(SnapshotPoint point, Func<ITextSnapshot, bool> match, PositionAffinity affinity) {
            if (match(point.Snapshot)) {
                return point;
            }
            if (point.Snapshot is not IProjectionSnapshot projection || projection.SpanCount == 0) {
                return null;
            }
            // The source position the affinity picks is tried first, then the others on the seam.
            SnapshotPoint preferred = projection.MapToSourceSnapshot(point.Position, affinity);
            SnapshotPoint? result = Down(preferred, match, affinity);
            if (result.HasValue) {
                return result;
            }
            foreach (SnapshotPoint other in projection.MapToSourceSnapshots(point.Position)) {
                if (other != preferred) {
                    result = Down(other, match, affinity);
                    if (result.HasValue) {
                        return result;
                    }
                }
            }
            return null;
        }

        NormalizedSnapshotSpanCollection MapDown(SnapshotSpan span, SpanTrackingMode trackingMode, Func<ITextSnapshot, bool> match) {
            SnapshotSpan? current = ToCurrent(span, trackingMode);
            if (!current.HasValue) {
                return NormalizedSnapshotSpanCollection.Empty;
            }
            ITextSnapshot? target = null;
            List<SnapshotSpan> result = new();
            Down(current.Value, match, ref target, result);
            return result.Count == 0 ? NormalizedSnapshotSpanCollection.Empty : new NormalizedSnapshotSpanCollection(result);
        }

        static void Down(SnapshotSpan span, Func<ITextSnapshot, bool> match, ref ITextSnapshot? target, List<SnapshotSpan> result) {
            if (target == null ? match(span.Snapshot) : ReferenceEquals(span.Snapshot, target)) {
                // The first snapshot that matches is the target; spans reaching other matches are dropped.
                target = span.Snapshot;
                result.Add(span);
                return;
            }
            if (span.Snapshot is IProjectionSnapshot projection) {
                foreach (SnapshotSpan piece in projection.MapToSourceSnapshots(span.Span)) {
                    Down(piece, match, ref target, result);
                }
            }
        }

        SnapshotPoint? MapUp(SnapshotPoint point, PointTrackingMode trackingMode, PositionAffinity affinity, Func<ITextSnapshot, bool> match) {
            SnapshotPoint? current = ToCurrent(point, trackingMode);
            return current.HasValue ? Up(current.Value, trackingMode, affinity, match, new HashSet<ITextBuffer>()) : null;
        }

        SnapshotPoint? Up(SnapshotPoint point, PointTrackingMode trackingMode, PositionAffinity affinity, Func<ITextSnapshot, bool> match, HashSet<ITextBuffer> visited) {
            if (match(point.Snapshot)) {
                return point;
            }
            if (!visited.Add(point.Snapshot.TextBuffer) || !consumers.TryGetValue(point.Snapshot.TextBuffer, out List<IProjectionBufferBase>? parents)) {
                return null;
            }
            foreach (IProjectionBufferBase parent in parents) {
                IProjectionSnapshot projection = parent.CurrentSnapshot;
                ITextSnapshot? source = projection.GetMatchingSnapshot(point.Snapshot.TextBuffer);
                if (source == null) {
                    continue;
                }
                SnapshotPoint? mapped = projection.MapFromSourceSnapshot(point.TranslateTo(source, trackingMode), affinity);
                if (mapped.HasValue) {
                    SnapshotPoint? result = Up(mapped.Value, trackingMode, affinity, match, visited);
                    if (result.HasValue) {
                        return result;
                    }
                }
            }
            return null;
        }

        NormalizedSnapshotSpanCollection MapUp(SnapshotSpan span, SpanTrackingMode trackingMode, Func<ITextSnapshot, bool> match) {
            SnapshotSpan? current = ToCurrent(span, trackingMode);
            if (!current.HasValue) {
                return NormalizedSnapshotSpanCollection.Empty;
            }
            ITextSnapshot? target = null;
            List<SnapshotSpan> result = new();
            Up(current.Value, trackingMode, match, ref target, result, new HashSet<ITextBuffer>());
            return result.Count == 0 ? NormalizedSnapshotSpanCollection.Empty : new NormalizedSnapshotSpanCollection(result);
        }

        void Up(SnapshotSpan span, SpanTrackingMode trackingMode, Func<ITextSnapshot, bool> match, ref ITextSnapshot? target, List<SnapshotSpan> result, HashSet<ITextBuffer> path) {
            if (target == null ? match(span.Snapshot) : ReferenceEquals(span.Snapshot, target)) {
                target = span.Snapshot;
                result.Add(span);
                return;
            }
            ITextBuffer buffer = span.Snapshot.TextBuffer;
            if (!consumers.TryGetValue(buffer, out List<IProjectionBufferBase>? parents) || !path.Add(buffer)) {
                return;
            }
            foreach (IProjectionBufferBase parent in parents) {
                IProjectionSnapshot projection = parent.CurrentSnapshot;
                ITextSnapshot? source = projection.GetMatchingSnapshot(buffer);
                if (source == null) {
                    continue;
                }
                foreach (Span mapped in projection.MapFromSourceSnapshot(span.TranslateTo(source, trackingMode))) {
                    Up(new SnapshotSpan(projection, mapped), trackingMode, match, ref target, result, path);
                }
            }
            path.Remove(buffer);
        }

        SnapshotPoint? ToCurrent(SnapshotPoint point, PointTrackingMode trackingMode) {
            Requires.Argument(point.Snapshot != null, nameof(point), "The point has no snapshot.");
            ITextBuffer buffer = point.Snapshot.TextBuffer;
            return buffers.Contains(buffer) ? point.TranslateTo(buffer.CurrentSnapshot, trackingMode) : null;
        }

        SnapshotSpan? ToCurrent(SnapshotSpan span, SpanTrackingMode trackingMode) {
            Requires.Argument(span.Snapshot != null, nameof(span), "The span has no snapshot.");
            ITextBuffer buffer = span.Snapshot.TextBuffer;
            return buffers.Contains(buffer) ? span.TranslateTo(buffer.CurrentSnapshot, trackingMode) : null;
        }

        static NormalizedSnapshotSpanCollection TranslateAll(NormalizedSnapshotSpanCollection spans, ITextSnapshot target, SpanTrackingMode trackingMode) {
            return spans.Count == 0 ? spans : spans.CloneAndTrackTo(target, trackingMode);
        }

        /// <summary>
        /// Gets the buffers of the graph, top first, in the order their source buffers list them.
        /// </summary>
        List<ITextBuffer> Ordered() {
            List<ITextBuffer> result = new();
            HashSet<ITextBuffer> seen = new();
            Visit(TopBuffer, seen, result, null);
            return result;
        }

        static void Visit(ITextBuffer buffer, HashSet<ITextBuffer> seen, List<ITextBuffer> result, Dictionary<ITextBuffer, List<IProjectionBufferBase>>? consumers) {
            if (!seen.Add(buffer)) {
                return;
            }
            result.Add(buffer);
            if (buffer is IProjectionBufferBase projection) {
                foreach (ITextBuffer source in projection.SourceBuffers) {
                    if (consumers != null) {
                        if (!consumers.TryGetValue(source, out List<IProjectionBufferBase>? list)) {
                            list = new List<IProjectionBufferBase>();
                            consumers[source] = list;
                        }
                        list.Add(projection);
                    }
                    Visit(source, seen, result, consumers);
                }
            }
        }

        void Rebuild(bool raise) {
            HashSet<ITextBuffer> seen = new();
            List<ITextBuffer> ordered = new();
            Dictionary<ITextBuffer, List<IProjectionBufferBase>> newConsumers = new();
            Visit(TopBuffer, seen, ordered, newConsumers);
            List<ITextBuffer> added = new();
            List<ITextBuffer> removed = new();
            foreach (ITextBuffer buffer in ordered) {
                if (!buffers.Contains(buffer)) {
                    added.Add(buffer);
                    buffer.ContentTypeChanged += OnContentTypeChanged;
                    if (buffer is IProjectionBuffer projection) {
                        projection.SourceBuffersChanged += OnSourceBuffersChanged;
                    }
                }
            }
            foreach (ITextBuffer buffer in buffers) {
                if (!seen.Contains(buffer)) {
                    removed.Add(buffer);
                    buffer.ContentTypeChanged -= OnContentTypeChanged;
                    if (buffer is IProjectionBuffer projection) {
                        projection.SourceBuffersChanged -= OnSourceBuffersChanged;
                    }
                }
            }
            buffers = seen;
            consumers = newConsumers;
            if (raise && (added.Count > 0 || removed.Count > 0)) {
                Raise(GraphBuffersChanged, new GraphBuffersChangedEventArgs(added, removed));
            }
        }

        void OnSourceBuffersChanged(object? sender, ProjectionSourceBuffersChangedEventArgs e) => Rebuild(raise: true);

        void OnContentTypeChanged(object? sender, ContentTypeChangedEventArgs e) {
            Raise(GraphBufferContentTypeChanged, new GraphBufferContentTypeChangedEventArgs(e.After.TextBuffer, e.BeforeContentType, e.AfterContentType));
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
