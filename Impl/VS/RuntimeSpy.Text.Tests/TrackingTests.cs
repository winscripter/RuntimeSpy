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
using Xunit;

namespace RuntimeSpy.Text.Tests {
    public class TrackingTests {
        readonly TestServices services = new();

        [Fact]
        public void PointsMoveWithInsertionsAtThemByMode() {
            ITextBuffer buffer = services.CreateBuffer("hello world");
            ITrackingPoint positive = buffer.CurrentSnapshot.CreateTrackingPoint(5, PointTrackingMode.Positive);
            ITrackingPoint negative = buffer.CurrentSnapshot.CreateTrackingPoint(5, PointTrackingMode.Negative);
            ITrackingPoint after = buffer.CurrentSnapshot.CreateTrackingPoint(8, PointTrackingMode.Negative);
            ITextSnapshot snapshot = buffer.Insert(5, "XX");
            Assert.Equal(7, positive.GetPosition(snapshot));
            Assert.Equal(5, negative.GetPosition(snapshot));
            Assert.Equal(10, after.GetPosition(snapshot));
            Assert.Equal('r', after.GetCharacter(snapshot));
        }

        [Fact]
        public void PointsInsideAReplacementGoToItsEdges() {
            ITextBuffer buffer = services.CreateBuffer("hello world");
            ITrackingPoint positive = buffer.CurrentSnapshot.CreateTrackingPoint(2, PointTrackingMode.Positive);
            ITrackingPoint negative = buffer.CurrentSnapshot.CreateTrackingPoint(2, PointTrackingMode.Negative);
            ITextSnapshot snapshot = buffer.Replace(new Span(0, 5), "HI");
            Assert.Equal(2, positive.GetPosition(snapshot));
            Assert.Equal(0, negative.GetPosition(snapshot));
        }

        [Fact]
        public void SpanEdgesTrackByMode() {
            ITextBuffer buffer = services.CreateBuffer("abcdef");
            ITrackingSpan inclusive = buffer.CurrentSnapshot.CreateTrackingSpan(new Span(2, 2), SpanTrackingMode.EdgeInclusive);
            ITrackingSpan exclusive = buffer.CurrentSnapshot.CreateTrackingSpan(new Span(2, 2), SpanTrackingMode.EdgeExclusive);
            ITrackingSpan positive = buffer.CurrentSnapshot.CreateTrackingSpan(new Span(2, 2), SpanTrackingMode.EdgePositive);
            ITrackingSpan negative = buffer.CurrentSnapshot.CreateTrackingSpan(new Span(2, 2), SpanTrackingMode.EdgeNegative);
            using (ITextEdit edit = buffer.CreateEdit()) {
                edit.Insert(2, "<");
                edit.Insert(4, ">");
                edit.Apply();
            }
            ITextSnapshot s = buffer.CurrentSnapshot;
            Assert.Equal("ab<cd>ef", s.GetText());
            Assert.Equal("<cd>", inclusive.GetText(s));
            Assert.Equal("cd", exclusive.GetText(s));
            Assert.Equal("cd>", positive.GetText(s));
            Assert.Equal("<cd", negative.GetText(s));
        }

        [Fact]
        public void DeletedSpansCollapse() {
            ITextBuffer buffer = services.CreateBuffer("abcdef");
            ITrackingSpan span = buffer.CurrentSnapshot.CreateTrackingSpan(new Span(2, 2), SpanTrackingMode.EdgeExclusive);
            ITextSnapshot s = buffer.Delete(new Span(1, 4));
            Assert.Equal(new Span(1, 0), span.GetSpan(s).Span);
        }

        [Fact]
        public void TrackingBackwardIsLossyWithForwardFidelity() {
            ITextBuffer buffer = services.CreateBuffer("hello world");
            ITextSnapshot v0 = buffer.CurrentSnapshot;
            ITrackingPoint forward = v0.CreateTrackingPoint(3, PointTrackingMode.Negative, TrackingFidelityMode.Forward);
            ITrackingPoint backward = v0.CreateTrackingPoint(3, PointTrackingMode.Negative, TrackingFidelityMode.Backward);
            ITextSnapshot v1 = buffer.Delete(new Span(0, 6));
            Assert.Equal(0, forward.GetPosition(v1));
            Assert.Equal(0, backward.GetPosition(v1));
            Assert.Equal(0, forward.GetPosition(v0));
            Assert.Equal(3, backward.GetPosition(v0));
        }

        [Fact]
        public void UndoRedoFidelityReturnsToTheOriginalPosition() {
            ITextBuffer buffer = services.CreateBuffer("hello world");
            ITextSnapshot v0 = buffer.CurrentSnapshot;
            ITrackingPoint forward = v0.CreateTrackingPoint(3, PointTrackingMode.Negative, TrackingFidelityMode.Forward);
            ITrackingPoint undoRedo = v0.CreateTrackingPoint(3, PointTrackingMode.Negative, TrackingFidelityMode.UndoRedo);
            buffer.Delete(new Span(0, 6));
            using (ITextEdit undo = buffer.CreateEdit(EditOptions.None, v0.Version.ReiteratedVersionNumber, null)) {
                undo.Insert(0, "hello ");
                undo.Apply();
            }
            ITextSnapshot v2 = buffer.CurrentSnapshot;
            Assert.Equal("hello world", v2.GetText());
            Assert.Equal(0, forward.GetPosition(v2));
            Assert.Equal(3, undoRedo.GetPosition(v2));
        }

        [Fact]
        public void CustomSpansUseTheirCallback() {
            ITextBuffer buffer = services.CreateBuffer("abcdef");
            object state = new();
            ITrackingSpan span = buffer.CurrentSnapshot.Version.CreateCustomTrackingSpan(
                new Span(1, 2), TrackingFidelityMode.Forward, state,
                (self, current, target, currentSpan, customState) => {
                    Assert.Same(state, customState);
                    return new Span(0, target.Length);
                });
            ITextSnapshot s = buffer.Insert(0, "xyz");
            Assert.Equal(SpanTrackingMode.Custom, span.TrackingMode);
            Assert.Equal(new Span(0, 9), span.GetSpan(s).Span);
        }

        [Fact]
        public void TrackingRejectsOtherBuffers() {
            ITextBuffer a = services.CreateBuffer("abc");
            ITextBuffer b = services.CreateBuffer("abc");
            ITrackingPoint point = a.CurrentSnapshot.CreateTrackingPoint(1, PointTrackingMode.Positive);
            Assert.Throws<ArgumentException>(() => point.GetPosition(b.CurrentSnapshot));
            Assert.Throws<ArgumentException>(() => a.CurrentSnapshot.CreateTrackingSpan(new Span(0, 1), SpanTrackingMode.Custom));
        }

        [Fact]
        public void ImageVersionsTrackLikeTextVersions() {
            ITextBuffer buffer = services.CreateBuffer("abc");
            ITextImageVersion v0 = ((ITextVersion2)buffer.CurrentSnapshot.Version).ImageVersion;
            buffer.Insert(0, "xx");
            ITextImageVersion v1 = ((ITextVersion2)buffer.CurrentSnapshot.Version).ImageVersion;
            Assert.Equal(3, v1.TrackTo(new VersionedPosition(v0, 1), PointTrackingMode.Positive));
            Assert.Equal(new Span(2, 3), v1.TrackTo(new VersionedSpan(v0, new Span(0, 3)), SpanTrackingMode.EdgeExclusive));
            Assert.Same(v0.Identifier, v1.Identifier);
        }
    }
}
