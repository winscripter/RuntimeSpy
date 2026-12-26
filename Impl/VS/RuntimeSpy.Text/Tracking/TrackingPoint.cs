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
    /// A position that follows the edits of a buffer.
    /// </summary>
    sealed class TrackingPoint : TrackedValue<int>, ITrackingPoint {
        public TrackingPoint(TextVersion version, int position, PointTrackingMode trackingMode, TrackingFidelityMode fidelity)
            : base(version, position, fidelity) {
            TrackingMode = trackingMode;
        }

        public PointTrackingMode TrackingMode { get; }

        public SnapshotPoint GetPoint(ITextSnapshot snapshot) => new(snapshot, GetPosition(snapshot));

        public int GetPosition(ITextSnapshot snapshot) {
            CheckSnapshot(snapshot);
            return GetValue(snapshot.Version);
        }

        public int GetPosition(ITextVersion version) => GetValue(version);

        public char GetCharacter(ITextSnapshot snapshot) => GetPoint(snapshot).GetChar();

        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0} ({1})", GetValue(TextBuffer.CurrentSnapshot.Version), TrackingMode);

        protected override int Track(TextVersion from, TextVersion to, int value) => TrackingMath.TrackPosition(from.Image, to.Image, value, TrackingMode);
    }
}
