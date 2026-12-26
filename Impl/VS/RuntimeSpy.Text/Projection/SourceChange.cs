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

using Microsoft.VisualStudio.Text;
using RuntimeSpy.Text.Storage;
using RuntimeSpy.Text.Tracking;
using System;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Projection {
    /// <summary>
    /// A change of a source buffer between two of its snapshots: <c>[OldStart, OldEnd)</c> of the old one
    /// became <c>[NewStart, NewEnd)</c> of the new one.
    /// </summary>
    readonly struct SourceChange {
        public SourceChange(int oldStart, int oldEnd, int newStart, int newEnd) {
            OldStart = oldStart;
            OldEnd = oldEnd;
            NewStart = newStart;
            NewEnd = newEnd;
        }

        public int OldStart { get; }

        public int OldEnd { get; }

        public int NewStart { get; }

        public int NewEnd { get; }

        /// <summary>
        /// Gets the changes from one snapshot of a buffer to a later one, sorted and not overlapping.
        /// </summary>
        /// <param name="from">The older snapshot.</param>
        /// <param name="to">The newer snapshot of the same buffer.</param>
        /// <returns>
        /// The exact changes when <paramref name="to"/> directly follows <paramref name="from"/>. Across several
        /// versions, one change covering everything that changed, which is coarser but still correct.
        /// </returns>
        public static List<SourceChange> Between(ITextSnapshot from, ITextSnapshot to) {
            List<SourceChange> result = new();
            ITextVersion fromVersion = from.Version;
            ITextVersion toVersion = to.Version;
            if (ReferenceEquals(fromVersion, toVersion)) {
                return result;
            }
            if (ReferenceEquals(fromVersion.Next, toVersion)) {
                foreach (ITextChange c in fromVersion.Changes!) {
                    result.Add(new SourceChange(c.OldPosition, c.OldEnd, c.NewPosition, c.NewEnd));
                }
                return result;
            }
            if (fromVersion is not ITextVersion2 a || toVersion is not ITextVersion2 b) {
                result.Add(new SourceChange(0, from.Length, 0, to.Length));
                return result;
            }
            // Map every change back to the old snapshot; the hull of them is all that can differ.
            int start = int.MaxValue;
            int end = int.MinValue;
            ITextImageVersion origin = a.ImageVersion;
            for (ITextVersion v = fromVersion; !ReferenceEquals(v, toVersion); v = v.Next!) {
                ITextImageVersion step = ((ITextVersion2)v).ImageVersion;
                foreach (ITextChange c in v.Changes!) {
                    start = Math.Min(start, TrackingMath.TrackPosition(step, origin, c.OldPosition, PointTrackingMode.Negative));
                    end = Math.Max(end, TrackingMath.TrackPosition(step, origin, c.OldEnd, PointTrackingMode.Positive));
                }
            }
            if (start > end) {
                return result;
            }
            ITextImageVersion target = b.ImageVersion;
            int newStart = TrackingMath.TrackPosition(origin, target, start, PointTrackingMode.Negative);
            int newEnd = TrackingMath.TrackPosition(origin, target, end, PointTrackingMode.Positive);
            result.Add(new SourceChange(start, end, newStart, Math.Max(newStart, newEnd)));
            return result;
        }

        /// <summary>
        /// Gets part of a snapshot as a rope, sharing the text when the snapshot is one of ours.
        /// </summary>
        public static TextRope GetRope(ITextSnapshot snapshot, Span span) {
            return snapshot is Buffers.TextSnapshot ours ? ours.Rope.Substring(span.Start, span.Length) : TextRope.Create(snapshot.GetText(span));
        }
    }
}
