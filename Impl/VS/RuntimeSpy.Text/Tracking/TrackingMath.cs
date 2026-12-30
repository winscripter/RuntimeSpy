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
using System;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Tracking {
    /// <summary>
    /// Translates positions and spans between versions of a text.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A change replaces <c>[OldPosition, OldEnd)</c> with <c>[NewPosition, NewEnd)</c>. A point
    /// before it only moves by the changes before it, and a point after it by the change's delta.
    /// A point inside or at either edge of the change (an insertion has both edges at the point)
    /// moves to <c>NewEnd</c> when it tracks <see cref="PointTrackingMode.Positive"/>, and to
    /// <c>NewPosition</c> when it tracks <see cref="PointTrackingMode.Negative"/>: a positive point
    /// sticks to the text after it, a negative one to the text before it.
    /// </para>
    /// <para>
    /// The changes of a version are normalized: sorted, and never overlapping or touching. So at
    /// most one change can contain a point, and it is found with a binary search.
    /// </para>
    /// </remarks>
    static class TrackingMath {
        /// <summary>
        /// Translates a position between two versions of the same history, in either direction.
        /// </summary>
        /// <param name="from">The version the position belongs to.</param>
        /// <param name="to">The version to translate it to.</param>
        /// <param name="position">The position in <paramref name="from"/>.</param>
        /// <param name="mode">Which way the position moves when text is inserted at it.</param>
        /// <returns>The position in <paramref name="to"/>.</returns>
        /// <exception cref="ArgumentException">The versions belong to different histories.</exception>
        public static int TrackPosition(ITextImageVersion from, ITextImageVersion to, int position, PointTrackingMode mode) {
            CheckSameHistory(from, to);
            if (position < 0 || position > from.Length) {
                throw new ArgumentOutOfRangeException(nameof(position));
            }
            if (from.VersionNumber <= to.VersionNumber) {
                for (ITextImageVersion v = from; v != to; v = v.Next!) {
                    position = Forward(v.Changes!, position, mode);
                }
                return position;
            }
            List<ITextImageVersion> path = GetPath(to, from);
            for (int i = path.Count - 1; i >= 0; i--) {
                position = Backward(path[i].Changes!, position, mode);
            }
            return position;
        }

        /// <summary>
        /// Translates a span between two versions of the same history, in either direction.
        /// </summary>
        /// <param name="from">The version the span belongs to.</param>
        /// <param name="to">The version to translate it to.</param>
        /// <param name="span">The span in <paramref name="from"/>.</param>
        /// <param name="mode">How the edges of the span move when text is inserted at them.</param>
        /// <returns>The span in <paramref name="to"/>.</returns>
        /// <exception cref="ArgumentException">The versions belong to different histories, or <paramref name="mode"/> is <see cref="SpanTrackingMode.Custom"/>.</exception>
        public static Span TrackSpan(ITextImageVersion from, ITextImageVersion to, Span span, SpanTrackingMode mode) {
            CheckSameHistory(from, to);
            if (span.End > from.Length) {
                throw new ArgumentOutOfRangeException(nameof(span));
            }
            GetEdgeModes(mode, out PointTrackingMode startMode, out PointTrackingMode endMode);
            int start = span.Start;
            int end = span.End;
            if (from.VersionNumber <= to.VersionNumber) {
                for (ITextImageVersion v = from; v != to; v = v.Next!) {
                    start = Forward(v.Changes!, start, startMode);
                    end = Forward(v.Changes!, end, endMode);
                    if (end < start) {
                        start = end;
                    }
                }
            } else {
                List<ITextImageVersion> path = GetPath(to, from);
                for (int i = path.Count - 1; i >= 0; i--) {
                    start = Backward(path[i].Changes!, start, startMode);
                    end = Backward(path[i].Changes!, end, endMode);
                    if (end < start) {
                        start = end;
                    }
                }
            }
            return Span.FromBounds(start, end);
        }

        /// <summary>
        /// Gets how each edge of a span tracks.
        /// </summary>
        /// <param name="mode">The span tracking mode.</param>
        /// <param name="startMode">Set to how the start tracks.</param>
        /// <param name="endMode">Set to how the end tracks.</param>
        /// <exception cref="ArgumentException"><paramref name="mode"/> is <see cref="SpanTrackingMode.Custom"/> or not a known mode.</exception>
        public static void GetEdgeModes(SpanTrackingMode mode, out PointTrackingMode startMode, out PointTrackingMode endMode) {
            switch (mode) {
                case SpanTrackingMode.EdgeExclusive:
                    startMode = PointTrackingMode.Positive;
                    endMode = PointTrackingMode.Negative;
                    break;
                case SpanTrackingMode.EdgeInclusive:
                    startMode = PointTrackingMode.Negative;
                    endMode = PointTrackingMode.Positive;
                    break;
                case SpanTrackingMode.EdgePositive:
                    startMode = PointTrackingMode.Positive;
                    endMode = PointTrackingMode.Positive;
                    break;
                case SpanTrackingMode.EdgeNegative:
                    startMode = PointTrackingMode.Negative;
                    endMode = PointTrackingMode.Negative;
                    break;
                default:
                    throw new ArgumentException("Only CreateCustomTrackingSpan creates spans that track in a custom way.", nameof(mode));
            }
        }

        /// <summary>
        /// Translates a position through one set of changes, from the old text to the new one.
        /// </summary>
        /// <param name="changes">The normalized changes.</param>
        /// <param name="position">The position in the old text.</param>
        /// <param name="mode">Which way the position moves when text is inserted at it.</param>
        /// <returns>The position in the new text.</returns>
        public static int Forward(IList<ITextChange> changes, int position, PointTrackingMode mode) {
            // The last change that starts at or before the position.
            int lo = 0;
            int hi = changes.Count - 1;
            int found = -1;
            while (lo <= hi) {
                int mid = lo + ((hi - lo) / 2);
                if (changes[mid].OldPosition <= position) {
                    found = mid;
                    lo = mid + 1;
                } else {
                    hi = mid - 1;
                }
            }
            if (found < 0) {
                return position;
            }
            ITextChange change = changes[found];
            if (position <= change.OldEnd) {
                return mode == PointTrackingMode.Positive ? change.NewEnd : change.NewPosition;
            }
            return position + (change.NewEnd - change.OldEnd);
        }

        /// <summary>
        /// Translates a position through one set of changes, from the new text back to the old one.
        /// </summary>
        /// <param name="changes">The normalized changes.</param>
        /// <param name="position">The position in the new text.</param>
        /// <param name="mode">Which way the position moves where the changes removed text.</param>
        /// <returns>The position in the old text.</returns>
        public static int Backward(IList<ITextChange> changes, int position, PointTrackingMode mode) {
            int lo = 0;
            int hi = changes.Count - 1;
            int found = -1;
            while (lo <= hi) {
                int mid = lo + ((hi - lo) / 2);
                if (changes[mid].NewPosition <= position) {
                    found = mid;
                    lo = mid + 1;
                } else {
                    hi = mid - 1;
                }
            }
            if (found < 0) {
                return position;
            }
            ITextChange change = changes[found];
            if (position <= change.NewEnd) {
                return mode == PointTrackingMode.Positive ? change.OldEnd : change.OldPosition;
            }
            return position - (change.NewEnd - change.OldEnd);
        }

        /// <summary>
        /// Throws unless both versions belong to the same history.
        /// </summary>
        /// <param name="a">A version.</param>
        /// <param name="b">Another version.</param>
        /// <exception cref="ArgumentException">The versions belong to different histories.</exception>
        public static void CheckSameHistory(ITextImageVersion a, ITextImageVersion b) {
            if (!ReferenceEquals(a.Identifier, b.Identifier)) {
                throw new ArgumentException("The versions do not belong to the same text buffer.");
            }
        }

        /// <summary>
        /// Gets the versions from <paramref name="older"/> (included) to <paramref name="newer"/> (excluded).
        /// </summary>
        private static List<ITextImageVersion> GetPath(ITextImageVersion older, ITextImageVersion newer) {
            List<ITextImageVersion> path = new(newer.VersionNumber - older.VersionNumber);
            for (ITextImageVersion v = older; v != newer; v = v.Next!) {
                path.Add(v);
            }
            return path;
        }
    }
}
