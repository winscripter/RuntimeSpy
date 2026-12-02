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
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Buffers;
using RuntimeSpy.Text.Storage;
using System;
using System.Collections.ObjectModel;

namespace RuntimeSpy.Text.Projection {
    /// <summary>
    /// A snapshot of a <see cref="ProjectionBuffer"/>.
    /// </summary>
    public sealed class ProjectionSnapshot : ProjectionSnapshotBase {
        internal ProjectionSnapshot(ProjectionBuffer buffer, TextVersion version, IContentType contentType, TextRope text, SnapshotSpan[] spans)
            : base(buffer, version, contentType, text, spans) {
        }
    }

    /// <summary>
    /// A snapshot of an <see cref="ElisionBuffer"/>: the exposed parts of one snapshot of its source buffer.
    /// </summary>
    public sealed class ElisionSnapshot : ProjectionSnapshotBase, IElisionSnapshot {
        readonly ElisionBuffer buffer;

        internal ElisionSnapshot(ElisionBuffer buffer, TextVersion version, IContentType contentType, TextRope text, SnapshotSpan[] spans, ITextSnapshot sourceSnapshot)
            : base(buffer, version, contentType, text, spans) {
            this.buffer = buffer;
            SourceSnapshot = sourceSnapshot;
        }

        /// <summary>
        /// Gets the snapshot of the source buffer this snapshot exposes parts of.
        /// </summary>
        public ITextSnapshot SourceSnapshot { get; }

        IElisionBuffer IElisionSnapshot.TextBuffer => buffer;

        /// <summary>
        /// Maps a span to the source. With <see cref="ElisionBufferOptions.FillInMappingMode"/>, the result
        /// is one span that also covers the hidden text between the first and the last part.
        /// </summary>
        /// <param name="span">The span.</param>
        /// <returns>The source spans.</returns>
        public override ReadOnlyCollection<SnapshotSpan> MapToSourceSnapshots(Span span) {
            ReadOnlyCollection<SnapshotSpan> pieces = base.MapToSourceSnapshots(span);
            if ((buffer.Options & ElisionBufferOptions.FillInMappingMode) == 0 || pieces.Count < 2) {
                return pieces;
            }
            SnapshotSpan filled = new(pieces[0].Start, pieces[pieces.Count - 1].End);
            return Array.AsReadOnly(new[] { filled });
        }

        /// <summary>
        /// Maps a source position to this snapshot, or to the nearest exposed position if it is hidden.
        /// </summary>
        /// <param name="point">A position in <see cref="SourceSnapshot"/>.</param>
        /// <returns>The position; 0 when nothing is exposed.</returns>
        /// <exception cref="ArgumentException"><paramref name="point"/> is not in <see cref="SourceSnapshot"/>.</exception>
        public SnapshotPoint MapFromSourceSnapshotToNearest(SnapshotPoint point) {
            Requires.Argument(ReferenceEquals(point.Snapshot, SourceSnapshot), nameof(point), "The point is not in the source snapshot of this elision snapshot.");
            SnapshotPoint? exact = MapFromSourceSnapshot(point, PositionAffinity.Successor);
            if (exact.HasValue) {
                return exact.Value;
            }
            int best = 0;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < Spans.Length; i++) {
                SnapshotSpan s = Spans[i];
                int distance = point.Position < s.Start.Position ? s.Start.Position - point.Position : point.Position - s.End.Position;
                int candidate = point.Position < s.Start.Position ? GetSpanStart(i) : GetSpanStart(i) + s.Length;
                if (distance < bestDistance) {
                    bestDistance = distance;
                    best = candidate;
                }
            }
            return new SnapshotPoint(this, best);
        }
    }
}
