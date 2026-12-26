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
using System.Globalization;

namespace RuntimeSpy.Text.Tracking {
    /// <summary>
    /// Base class of spans that follow the edits of a buffer.
    /// </summary>
    abstract class TrackingSpanBase : TrackedValue<Span>, ITrackingSpan {
        protected TrackingSpanBase(TextVersion version, Span span, TrackingFidelityMode fidelity)
            : base(version, span, fidelity) {
        }

        public abstract SpanTrackingMode TrackingMode { get; }

        public SnapshotSpan GetSpan(ITextSnapshot snapshot) {
            CheckSnapshot(snapshot);
            return new SnapshotSpan(snapshot, GetValue(snapshot.Version));
        }

        public Span GetSpan(ITextVersion version) => GetValue(version);

        public string GetText(ITextSnapshot snapshot) => GetSpan(snapshot).GetText();

        public SnapshotPoint GetStartPoint(ITextSnapshot snapshot) => GetSpan(snapshot).Start;

        public SnapshotPoint GetEndPoint(ITextSnapshot snapshot) => GetSpan(snapshot).End;

        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0} ({1})", GetValue(TextBuffer.CurrentSnapshot.Version), TrackingMode);
    }

    /// <summary>
    /// A span that follows the edits of a buffer, its edges tracking as its <see cref="SpanTrackingMode"/> says.
    /// </summary>
    sealed class TrackingSpan : TrackingSpanBase {
        public TrackingSpan(TextVersion version, Span span, SpanTrackingMode trackingMode, TrackingFidelityMode fidelity)
            : base(version, span, fidelity) {
            TrackingMode = trackingMode;
        }

        public override SpanTrackingMode TrackingMode { get; }

        protected override Span Track(TextVersion from, TextVersion to, Span value) => TrackingMath.TrackSpan(from.Image, to.Image, value, TrackingMode);
    }

    /// <summary>
    /// A span whose tracking is computed by a <see cref="CustomTrackToVersion"/> callback.
    /// </summary>
    sealed class CustomTrackingSpan : TrackingSpanBase {
        readonly object? customState;
        readonly CustomTrackToVersion behavior;

        public CustomTrackingSpan(TextVersion version, Span span, TrackingFidelityMode fidelity, object? customState, CustomTrackToVersion behavior)
            : base(version, span, fidelity) {
            this.customState = customState;
            this.behavior = behavior;
        }

        public override SpanTrackingMode TrackingMode => SpanTrackingMode.Custom;

        protected override Span Track(TextVersion from, TextVersion to, Span value) => behavior(this, from, to, value, customState);
    }
}
