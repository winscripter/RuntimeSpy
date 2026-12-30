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
using System.ComponentModel.Composition;

namespace RuntimeSpy.Text.Projection {
    /// <summary>
    /// A position in one buffer of a graph (its anchor) that can be mapped to the others, following edits of the anchor.
    /// </summary>
    sealed class MappingPoint : IMappingPoint {
        readonly ITrackingPoint anchor;
        readonly PointTrackingMode trackingMode;
        readonly BufferGraph graph;

        public MappingPoint(SnapshotPoint point, PointTrackingMode trackingMode, BufferGraph graph) {
            Requires.Argument(point.Snapshot != null, nameof(point), "The point has no snapshot.");
            anchor = point.Snapshot.CreateTrackingPoint(point.Position, trackingMode);
            this.trackingMode = trackingMode;
            this.graph = graph;
            AnchorBuffer = point.Snapshot.TextBuffer;
        }

        public ITextBuffer AnchorBuffer { get; }

        public IBufferGraph BufferGraph => graph;

        public SnapshotPoint? GetPoint(ITextBuffer targetBuffer, PositionAffinity affinity) {
            Requires.NotNull(targetBuffer, nameof(targetBuffer));
            SnapshotPoint current = Current;
            if (ReferenceEquals(targetBuffer, AnchorBuffer)) {
                return current;
            }
            return graph.MapDownToBuffer(current, trackingMode, targetBuffer, affinity) ?? graph.MapUpToBuffer(current, trackingMode, affinity, targetBuffer);
        }

        public SnapshotPoint? GetPoint(ITextSnapshot targetSnapshot, PositionAffinity affinity) {
            Requires.NotNull(targetSnapshot, nameof(targetSnapshot));
            return GetPoint(targetSnapshot.TextBuffer, affinity)?.TranslateTo(targetSnapshot, trackingMode);
        }

        public SnapshotPoint? GetPoint(Predicate<ITextBuffer> match, PositionAffinity affinity) {
            Requires.NotNull(match, nameof(match));
            SnapshotPoint current = Current;
            if (match(AnchorBuffer)) {
                return current;
            }
            return graph.MapDownToFirstMatch(current, trackingMode, s => match(s.TextBuffer), affinity)
                ?? graph.MapUpToFirstMatch(current, trackingMode, s => match(s.TextBuffer), affinity);
        }

        public SnapshotPoint? GetInsertionPoint(Predicate<ITextBuffer> match) {
            Requires.NotNull(match, nameof(match));
            return graph.MapDownToInsertionPoint(Current, trackingMode, s => match(s.TextBuffer));
        }

        public override string ToString() => Current.ToString();

        SnapshotPoint Current => anchor.GetPoint(AnchorBuffer.CurrentSnapshot);
    }

    /// <summary>
    /// A span in one buffer of a graph (its anchor) that can be mapped to the others, following edits of the anchor.
    /// </summary>
    sealed class MappingSpan : IMappingSpan {
        readonly ITrackingSpan anchor;
        readonly SpanTrackingMode trackingMode;
        readonly BufferGraph graph;

        public MappingSpan(SnapshotSpan span, SpanTrackingMode trackingMode, BufferGraph graph) {
            Requires.Argument(span.Snapshot != null, nameof(span), "The span has no snapshot.");
            anchor = span.Snapshot.CreateTrackingSpan(span.Span, trackingMode);
            this.trackingMode = trackingMode;
            this.graph = graph;
            AnchorBuffer = span.Snapshot.TextBuffer;
        }

        public IMappingPoint Start => graph.CreateMappingPoint(Current.Start, EdgeMode(true));

        public IMappingPoint End => graph.CreateMappingPoint(Current.End, EdgeMode(false));

        public ITextBuffer AnchorBuffer { get; }

        public IBufferGraph BufferGraph => graph;

        public NormalizedSnapshotSpanCollection GetSpans(ITextBuffer targetBuffer) {
            Requires.NotNull(targetBuffer, nameof(targetBuffer));
            SnapshotSpan current = Current;
            if (ReferenceEquals(targetBuffer, AnchorBuffer)) {
                return new NormalizedSnapshotSpanCollection(current);
            }
            NormalizedSnapshotSpanCollection down = graph.MapDownToBuffer(current, trackingMode, targetBuffer);
            return down.Count > 0 ? down : graph.MapUpToBuffer(current, trackingMode, targetBuffer);
        }

        public NormalizedSnapshotSpanCollection GetSpans(ITextSnapshot targetSnapshot) {
            Requires.NotNull(targetSnapshot, nameof(targetSnapshot));
            NormalizedSnapshotSpanCollection spans = GetSpans(targetSnapshot.TextBuffer);
            return spans.Count == 0 ? spans : spans.CloneAndTrackTo(targetSnapshot, trackingMode);
        }

        public NormalizedSnapshotSpanCollection GetSpans(Predicate<ITextBuffer> match) {
            Requires.NotNull(match, nameof(match));
            SnapshotSpan current = Current;
            if (match(AnchorBuffer)) {
                return new NormalizedSnapshotSpanCollection(current);
            }
            NormalizedSnapshotSpanCollection down = graph.MapDownToFirstMatch(current, trackingMode, s => match(s.TextBuffer));
            return down.Count > 0 ? down : graph.MapUpToFirstMatch(current, trackingMode, s => match(s.TextBuffer));
        }

        public override string ToString() => Current.ToString();

        SnapshotSpan Current => anchor.GetSpan(AnchorBuffer.CurrentSnapshot);

        PointTrackingMode EdgeMode(bool start) {
            if (trackingMode == SpanTrackingMode.Custom) {
                return start ? PointTrackingMode.Positive : PointTrackingMode.Negative;
            }
            Tracking.TrackingMath.GetEdgeModes(trackingMode, out PointTrackingMode startMode, out PointTrackingMode endMode);
            return start ? startMode : endMode;
        }
    }

    /// <summary>
    /// Creates the buffer graph of a buffer, once: later calls give the same graph.
    /// </summary>
    [Export(typeof(IBufferGraphFactoryService))]
    public sealed class BufferGraphFactoryService : IBufferGraphFactoryService {
        readonly IExtensionErrorHandler errorHandler;

        /// <summary>
        /// Creates the factory.
        /// </summary>
        /// <param name="errorHandler">Receives the exceptions thrown by graph event handlers; <see cref="ExtensionErrorHandler.Default"/> when <see langword="null"/>.</param>
        [ImportingConstructor]
        public BufferGraphFactoryService([Import(AllowDefault = true)] IExtensionErrorHandler? errorHandler = null) {
            this.errorHandler = errorHandler ?? ExtensionErrorHandler.Default;
        }

        /// <summary>
        /// Gets the graph of a buffer and every buffer it is projected from.
        /// </summary>
        /// <param name="textBuffer">The top buffer.</param>
        /// <returns>The graph, kept in the buffer's properties.</returns>
        public IBufferGraph CreateBufferGraph(ITextBuffer textBuffer) {
            Requires.NotNull(textBuffer, nameof(textBuffer));
            return textBuffer.Properties.GetOrCreateSingletonProperty(typeof(IBufferGraph), () => new BufferGraph(textBuffer, errorHandler));
        }
    }
}
