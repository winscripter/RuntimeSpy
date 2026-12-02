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
using RuntimeSpy.Text.Buffers;
using System;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Tracking {
    /// <summary>
    /// A value (a position or a span) that is tracked across the versions of a buffer,
    /// with the caching that <see cref="TrackingFidelityMode"/> asks for.
    /// </summary>
    /// <typeparam name="T">The tracked value.</typeparam>
    /// <remarks>
    /// <list type="bullet">
    /// <item><see cref="TrackingFidelityMode.Forward"/>: keeps one anchor, moved forward as newer
    /// versions are asked for. Asking for an older version recomputes it backward, which can differ
    /// from what that version gave before.</item>
    /// <item><see cref="TrackingFidelityMode.Backward"/>: remembers the value at every version it
    /// went through, so going back gives the same values again.</item>
    /// <item><see cref="TrackingFidelityMode.UndoRedo"/>: like Backward, and when a version's text
    /// is known to be the same as an earlier version (its reiterated version number, set by
    /// undo and redo), the value returns to what it was at that earlier version.</item>
    /// </list>
    /// Instances are thread-safe.
    /// </remarks>
    abstract class TrackedValue<T> {
        readonly object gate = new();
        readonly TextVersion origin;
        readonly T originValue;
        readonly Dictionary<int, T>? history;
        TextVersion anchor;
        T anchorValue;

        protected TrackedValue(TextVersion origin, T value, TrackingFidelityMode fidelity) {
            this.origin = origin;
            originValue = value;
            anchor = origin;
            anchorValue = value;
            TrackingFidelity = fidelity;
            if (fidelity != TrackingFidelityMode.Forward) {
                history = new Dictionary<int, T> { [origin.VersionNumber] = value };
            }
        }

        /// <summary>
        /// Gets the buffer the value is tracked in.
        /// </summary>
        public ITextBuffer TextBuffer => origin.Buffer;

        /// <summary>
        /// Gets the fidelity of the tracking.
        /// </summary>
        public TrackingFidelityMode TrackingFidelity { get; }

        /// <summary>
        /// Gets the value at a version.
        /// </summary>
        /// <param name="version">A version of <see cref="TextBuffer"/>.</param>
        /// <returns>The value at that version.</returns>
        /// <exception cref="ArgumentException"><paramref name="version"/> belongs to another buffer.</exception>
        protected T GetValue(ITextVersion version) {
            if (version is not TextVersion target || !ReferenceEquals(target.Buffer, origin.Buffer)) {
                throw new ArgumentException("The version does not belong to the buffer this was created on.", nameof(version));
            }
            lock (gate) {
                if (history == null) {
                    if (target == anchor) {
                        return anchorValue;
                    }
                    T value = Track(anchor, target, anchorValue);
                    if (target.VersionNumber > anchor.VersionNumber) {
                        anchor = target;
                        anchorValue = value;
                    }
                    return value;
                }
                if (history.TryGetValue(target.VersionNumber, out T? known)) {
                    return known;
                }
                if (target.VersionNumber < origin.VersionNumber) {
                    return Track(origin, target, originValue);
                }
                // Step forward from the newest known version, remembering every step.
                while (anchor != target) {
                    TextVersion next = (TextVersion)anchor.Next!;
                    T value = Track(anchor, next, anchorValue);
                    if (TrackingFidelity == TrackingFidelityMode.UndoRedo
                        && next.ReiteratedVersionNumber != next.VersionNumber
                        && history.TryGetValue(next.ReiteratedVersionNumber, out T? restored)) {
                        value = restored;
                    }
                    history[next.VersionNumber] = value;
                    anchor = next;
                    anchorValue = value;
                }
                return anchorValue;
            }
        }

        /// <summary>
        /// Checks that a snapshot belongs to <see cref="TextBuffer"/>.
        /// </summary>
        /// <param name="snapshot">The snapshot.</param>
        /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="snapshot"/> belongs to another buffer.</exception>
        protected void CheckSnapshot(ITextSnapshot snapshot) {
            if (snapshot == null) {
                throw new ArgumentNullException(nameof(snapshot));
            }
            if (!ReferenceEquals(snapshot.TextBuffer, origin.Buffer)) {
                throw new ArgumentException("The snapshot does not belong to the buffer this was created on.", nameof(snapshot));
            }
        }

        /// <summary>
        /// Translates the value between two versions, in either direction.
        /// </summary>
        /// <param name="from">The version the value belongs to.</param>
        /// <param name="to">The version to translate it to.</param>
        /// <param name="value">The value at <paramref name="from"/>.</param>
        /// <returns>The value at <paramref name="to"/>.</returns>
        protected abstract T Track(TextVersion from, TextVersion to, T value);
    }
}
