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
using RuntimeSpy.Text.Tracking;
using System;

namespace RuntimeSpy.Text.Images {
    /// <summary>
    /// One version in the history of a text, linked to the next one by the changes between them.
    /// </summary>
    public sealed class TextImageVersion : ITextImageVersion {
        internal TextImageVersion(object identifier, int versionNumber, int reiteratedVersionNumber, int length) {
            Identifier = identifier;
            VersionNumber = versionNumber;
            ReiteratedVersionNumber = reiteratedVersionNumber;
            Length = length;
        }

        /// <summary>
        /// Gets the next version, or <see langword="null"/> for the most recent one.
        /// </summary>
        public ITextImageVersion? Next { get; private set; }

        /// <summary>
        /// Gets the length of the text in this version.
        /// </summary>
        public int Length { get; }

        /// <summary>
        /// Gets the changes that turn this version into <see cref="Next"/>, or <see langword="null"/> for the most recent version.
        /// </summary>
        public INormalizedTextChangeCollection? Changes { get; private set; }

        /// <summary>
        /// Gets the number of this version. The first version of a text is 0, and each next one adds 1.
        /// </summary>
        public int VersionNumber { get; }

        /// <summary>
        /// Gets the oldest version whose text is known to be the same as this one, because the changes in between were undone.
        /// </summary>
        public int ReiteratedVersionNumber { get; }

        /// <summary>
        /// Gets the identifier shared by every version of the same history.
        /// </summary>
        public object Identifier { get; }

        /// <summary>
        /// Translates a position from another version of the same history to this version.
        /// </summary>
        /// <param name="other">The position and the version it belongs to.</param>
        /// <param name="mode">Which way the position moves when text is inserted at it.</param>
        /// <returns>The position in this version.</returns>
        /// <exception cref="ArgumentException"><paramref name="other"/> has no version.</exception>
        public int TrackTo(VersionedPosition other, PointTrackingMode mode) {
            ITextImageVersion from = other.Version ?? throw new ArgumentException("The position has no version.", nameof(other));
            return TrackingMath.TrackPosition(from, this, other.Position, mode);
        }

        /// <summary>
        /// Translates a span from another version of the same history to this version.
        /// </summary>
        /// <param name="span">The span and the version it belongs to.</param>
        /// <param name="mode">How the edges of the span move when text is inserted at them.</param>
        /// <returns>The span in this version.</returns>
        /// <exception cref="ArgumentException"><paramref name="span"/> has no version.</exception>
        public Span TrackTo(VersionedSpan span, SpanTrackingMode mode) {
            ITextImageVersion from = span.Version ?? throw new ArgumentException("The span has no version.", nameof(span));
            return TrackingMath.TrackSpan(from, this, span.Span, mode);
        }

        /// <summary>
        /// Creates the version that follows this one.
        /// </summary>
        /// <param name="changes">The changes from this version to the new one.</param>
        /// <param name="newLength">The length of the text in the new version.</param>
        /// <param name="reiteratedVersionNumber">The reiterated version number given by an undo system, if any.</param>
        /// <returns>The new version.</returns>
        internal TextImageVersion CreateNext(INormalizedTextChangeCollection changes, int newLength, int? reiteratedVersionNumber) {
            int number = VersionNumber + 1;
            int reiterated = reiteratedVersionNumber ?? (changes.Count == 0 ? ReiteratedVersionNumber : number);
            TextImageVersion next = new(Identifier, number, reiterated, newLength);
            Changes = changes;
            Next = next;
            return next;
        }

        /// <summary>
        /// Gets a description for the debugger.
        /// </summary>
        /// <returns>The version number.</returns>
        public override string ToString() => "V" + VersionNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
