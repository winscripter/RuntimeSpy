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
using System;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// Adds and removes read-only regions of a buffer, all at once when applied.
    /// </summary>
    sealed class ReadOnlyRegionEdit : TextBufferEdit, IReadOnlyRegionEdit {
        readonly List<ReadOnlyRegion> added = new();
        readonly List<ReadOnlyRegion> removed = new();

        public ReadOnlyRegionEdit(BaseBuffer buffer, TextSnapshot snapshot)
            : base(buffer, snapshot) {
        }

        /// <summary>
        /// Creates a region whose edges do not grow, and that allows insertions at its edges.
        /// </summary>
        public IReadOnlyRegion CreateReadOnlyRegion(Span span) {
            return CreateDynamicReadOnlyRegion(span, SpanTrackingMode.EdgeExclusive, EdgeInsertionMode.Allow, null);
        }

        public IReadOnlyRegion CreateReadOnlyRegion(Span span, SpanTrackingMode trackingMode, EdgeInsertionMode edgeInsertionMode) {
            return CreateDynamicReadOnlyRegion(span, trackingMode, edgeInsertionMode, null);
        }

        public IReadOnlyRegion CreateDynamicReadOnlyRegion(Span span, SpanTrackingMode trackingMode, EdgeInsertionMode edgeInsertionMode, DynamicReadOnlyRegionQuery? callback) {
            CheckActive();
            if (span.End > BaseSnapshot.Length) {
                throw new ArgumentOutOfRangeException(nameof(span));
            }
            ITrackingSpan tracking = BaseSnapshot.CreateTrackingSpan(span, trackingMode);
            ReadOnlyRegion region = new(Buffer, tracking, edgeInsertionMode, callback);
            added.Add(region);
            return region;
        }

        public void RemoveReadOnlyRegion(IReadOnlyRegion readOnlyRegion) {
            CheckActive();
            Requires.NotNull(readOnlyRegion, nameof(readOnlyRegion));
            if (readOnlyRegion is not ReadOnlyRegion region || !ReferenceEquals(region.Buffer, Buffer)) {
                throw new ArgumentException("The read-only region does not belong to this buffer.", nameof(readOnlyRegion));
            }
            if (!added.Remove(region)) {
                removed.Add(region);
            }
        }

        protected override ITextSnapshot ApplyCore() => Buffer.ApplyReadOnlyRegionEdit(this, added, removed);
    }
}
