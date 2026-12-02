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
using RuntimeSpy.Text.Images;
using RuntimeSpy.Text.Tracking;
using System;
using System.Globalization;

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// A version of a <see cref="TextBuffer"/>: a link in its history, with the changes that lead to the next version.
    /// </summary>
    public sealed class TextVersion : ITextVersion2 {
        readonly BaseBuffer buffer;
        TextVersion? next;

        internal TextVersion(BaseBuffer buffer, TextImageVersion imageVersion) {
            this.buffer = buffer;
            Image = imageVersion;
        }

        /// <summary>
        /// Gets the buffer this version belongs to.
        /// </summary>
        public ITextBuffer TextBuffer => buffer;

        /// <summary>
        /// Gets the next version, or <see langword="null"/> for the most recent one.
        /// </summary>
        public ITextVersion? Next => next;

        /// <summary>
        /// Gets the length of the text in this version.
        /// </summary>
        public int Length => Image.Length;

        /// <summary>
        /// Gets the changes that turn this version into <see cref="Next"/>, or <see langword="null"/> for the most recent version.
        /// </summary>
        public INormalizedTextChangeCollection? Changes => Image.Changes;

        /// <summary>
        /// Gets the number of this version, starting at 0.
        /// </summary>
        public int VersionNumber => Image.VersionNumber;

        /// <summary>
        /// Gets the oldest version whose text is known to be the same as this one, because the changes in between were undone.
        /// </summary>
        public int ReiteratedVersionNumber => Image.ReiteratedVersionNumber;

        /// <summary>
        /// Gets the image version that this version wraps.
        /// </summary>
        public ITextImageVersion ImageVersion => Image;

        internal TextImageVersion Image { get; }

        internal BaseBuffer Buffer => buffer;

        /// <summary>
        /// Creates a tracking point that tracks with <see cref="TrackingFidelityMode.Forward"/> fidelity.
        /// </summary>
        /// <param name="position">The position in this version.</param>
        /// <param name="trackingMode">Which way the point moves when text is inserted at it.</param>
        /// <returns>The tracking point.</returns>
        public ITrackingPoint CreateTrackingPoint(int position, PointTrackingMode trackingMode) {
            return CreateTrackingPoint(position, trackingMode, TrackingFidelityMode.Forward);
        }

        /// <summary>
        /// Creates a tracking point.
        /// </summary>
        /// <param name="position">The position in this version.</param>
        /// <param name="trackingMode">Which way the point moves when text is inserted at it.</param>
        /// <param name="trackingFidelity">What the point returns for versions it was already tracked through.</param>
        /// <returns>The tracking point.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is outside this version.</exception>
        public ITrackingPoint CreateTrackingPoint(int position, PointTrackingMode trackingMode, TrackingFidelityMode trackingFidelity) {
            if (position < 0 || position > Length) {
                throw new ArgumentOutOfRangeException(nameof(position));
            }
            return new TrackingPoint(this, position, trackingMode, trackingFidelity);
        }

        /// <summary>
        /// Creates a tracking span that tracks with <see cref="TrackingFidelityMode.Forward"/> fidelity.
        /// </summary>
        /// <param name="span">The span in this version.</param>
        /// <param name="trackingMode">How the edges of the span move when text is inserted at them.</param>
        /// <returns>The tracking span.</returns>
        public ITrackingSpan CreateTrackingSpan(Span span, SpanTrackingMode trackingMode) {
            return CreateTrackingSpan(span, trackingMode, TrackingFidelityMode.Forward);
        }

        /// <summary>
        /// Creates a tracking span.
        /// </summary>
        /// <param name="span">The span in this version.</param>
        /// <param name="trackingMode">How the edges of the span move when text is inserted at them.</param>
        /// <param name="trackingFidelity">What the span returns for versions it was already tracked through.</param>
        /// <returns>The tracking span.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="span"/> ends after this version.</exception>
        /// <exception cref="ArgumentException"><paramref name="trackingMode"/> is <see cref="SpanTrackingMode.Custom"/>.</exception>
        public ITrackingSpan CreateTrackingSpan(Span span, SpanTrackingMode trackingMode, TrackingFidelityMode trackingFidelity) {
            if (span.End > Length) {
                throw new ArgumentOutOfRangeException(nameof(span));
            }
            if (trackingMode == SpanTrackingMode.Custom) {
                throw new ArgumentException("Use CreateCustomTrackingSpan to create a span that tracks in a custom way.", nameof(trackingMode));
            }
            return new TrackingSpan(this, span, trackingMode, trackingFidelity);
        }

        /// <summary>
        /// Creates a tracking span that tracks with <see cref="TrackingFidelityMode.Forward"/> fidelity.
        /// </summary>
        /// <param name="start">The start of the span in this version.</param>
        /// <param name="length">The length of the span.</param>
        /// <param name="trackingMode">How the edges of the span move when text is inserted at them.</param>
        /// <returns>The tracking span.</returns>
        public ITrackingSpan CreateTrackingSpan(int start, int length, SpanTrackingMode trackingMode) {
            return CreateTrackingSpan(new Span(start, length), trackingMode, TrackingFidelityMode.Forward);
        }

        /// <summary>
        /// Creates a tracking span.
        /// </summary>
        /// <param name="start">The start of the span in this version.</param>
        /// <param name="length">The length of the span.</param>
        /// <param name="trackingMode">How the edges of the span move when text is inserted at them.</param>
        /// <param name="trackingFidelity">What the span returns for versions it was already tracked through.</param>
        /// <returns>The tracking span.</returns>
        public ITrackingSpan CreateTrackingSpan(int start, int length, SpanTrackingMode trackingMode, TrackingFidelityMode trackingFidelity) {
            return CreateTrackingSpan(new Span(start, length), trackingMode, trackingFidelity);
        }

        /// <summary>
        /// Creates a tracking span whose tracking is computed by a callback.
        /// </summary>
        /// <param name="span">The span in this version.</param>
        /// <param name="trackingFidelity">What the span returns for versions it was already tracked through.</param>
        /// <param name="customState">State passed to <paramref name="behavior"/>.</param>
        /// <param name="behavior">Translates the span from one version to another.</param>
        /// <returns>The tracking span.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="span"/> ends after this version.</exception>
        public ITrackingSpan CreateCustomTrackingSpan(Span span, TrackingFidelityMode trackingFidelity, object? customState, CustomTrackToVersion behavior) {
            Requires.NotNull(behavior, nameof(behavior));
            if (span.End > Length) {
                throw new ArgumentOutOfRangeException(nameof(span));
            }
            return new CustomTrackingSpan(this, span, trackingFidelity, customState, behavior);
        }

        /// <summary>
        /// Gets a description for the debugger.
        /// </summary>
        /// <returns>The version number.</returns>
        public override string ToString() => "V" + VersionNumber.ToString(CultureInfo.InvariantCulture);

        internal TextVersion CreateNext(NormalizedTextChangeCollection changes, int newLength, int? reiteratedVersionNumber) {
            TextVersion created = new(buffer, Image.CreateNext(changes, newLength, reiteratedVersionNumber));
            next = created;
            return created;
        }
    }
}
