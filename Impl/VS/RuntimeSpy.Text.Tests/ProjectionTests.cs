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
using Microsoft.VisualStudio.Text.Projection;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using Xunit;

namespace RuntimeSpy.Text.Tests {
    public class ProjectionTests {
        readonly TestServices services = new();

        [Fact]
        public void ShowsSourceSpansAndLiterals() {
            ITextBuffer a = services.CreateBuffer("Hello");
            ITextBuffer b = services.CreateBuffer("World");
            IProjectionBuffer p = Projection(Whole(a, SpanTrackingMode.EdgeInclusive), " ", Whole(b, SpanTrackingMode.EdgeInclusive));
            Assert.Equal("Hello World", p.CurrentSnapshot.GetText());
            Assert.Equal(3, p.CurrentSnapshot.SpanCount);
            Assert.Equal(3, p.SourceBuffers.Count);
            Assert.Same(a, p.SourceBuffers[0]);
            Assert.Same(services.ProjectionFactory.ProjectionContentType, p.ContentType);
            Assert.Same(services.BufferFactory.InertContentType, p.SourceBuffers[1].ContentType);
        }

        [Fact]
        public void SourceEditsFlowUpWithPreciseChanges() {
            ITextBuffer a = services.CreateBuffer("Hello");
            ITextBuffer b = services.CreateBuffer("World");
            IProjectionBuffer p = Projection(Whole(a, SpanTrackingMode.EdgeInclusive), " ", Whole(b, SpanTrackingMode.EdgeInclusive));
            ITrackingPoint w = p.CurrentSnapshot.CreateTrackingPoint(6, PointTrackingMode.Positive);
            ITextSnapshot before = p.CurrentSnapshot;
            a.Insert(0, ">>");
            Assert.Equal(">>Hello World", p.CurrentSnapshot.GetText());
            Assert.Equal('W', w.GetCharacter(p.CurrentSnapshot));
            ITextChange change = Assert.Single(before.Version.Changes!);
            Assert.Equal(new Span(0, 0), change.OldSpan);
            Assert.Equal(">>", change.NewText);
            b.Replace(new Span(0, 5), "Earth");
            Assert.Equal(">>Hello Earth", p.CurrentSnapshot.GetText());
            Assert.Empty(services.Errors);
        }

        [Fact]
        public void ExclusiveSpansIgnoreInsertionsAtTheirEdges() {
            ITextBuffer a = services.CreateBuffer("Hello");
            IProjectionBuffer p = Projection(a.CurrentSnapshot.CreateTrackingSpan(1, 3, SpanTrackingMode.EdgeExclusive));
            Assert.Equal("ell", p.CurrentSnapshot.GetText());
            a.Insert(1, "[");
            a.Insert(5, "]");
            Assert.Equal("H[ell]o", a.CurrentSnapshot.GetText());
            Assert.Equal("ell", p.CurrentSnapshot.GetText());
            a.Insert(3, "-");
            Assert.Equal("e-ll", p.CurrentSnapshot.GetText());
        }

        [Fact]
        public void EditsAreRoutedToSourcesAsOneVersion() {
            ITextBuffer a = services.CreateBuffer("Hello");
            ITextBuffer b = services.CreateBuffer("World");
            IProjectionBuffer p = Projection(Whole(a, SpanTrackingMode.EdgeInclusive), Whole(b, SpanTrackingMode.EdgeInclusive));
            ITextSnapshot before = p.CurrentSnapshot;
            int changed = 0;
            p.Changed += (s, e) => changed++;
            p.Replace(new Span(4, 2), "_");
            Assert.Equal("Hell_", a.CurrentSnapshot.GetText());
            Assert.Equal("orld", b.CurrentSnapshot.GetText());
            Assert.Equal("Hell_orld", p.CurrentSnapshot.GetText());
            Assert.Equal(before.Version.VersionNumber + 1, p.CurrentSnapshot.Version.VersionNumber);
            Assert.Equal(1, changed);
            ITextChange change = Assert.Single(before.Version.Changes!);
            Assert.Equal(new Span(4, 2), change.OldSpan);
            Assert.Equal("_", change.NewText);
        }

        [Fact]
        public void InsertionsAtSeamsGoWhereTheyShow() {
            ITextBuffer a = services.CreateBuffer("Hello");
            ITextBuffer b = services.CreateBuffer("World");
            IProjectionBuffer p = Projection(a.CurrentSnapshot.CreateTrackingSpan(0, 5, SpanTrackingMode.EdgeExclusive), Whole(b, SpanTrackingMode.EdgeInclusive));
            // a's span does not grow at its end, but b's grows at its start, so the text goes to b.
            p.Insert(5, "+");
            Assert.Equal("Hello", a.CurrentSnapshot.GetText());
            Assert.Equal("+World", b.CurrentSnapshot.GetText());
            Assert.Equal("Hello+World", p.CurrentSnapshot.GetText());
        }

        [Fact]
        public void LiteralsAreReadOnlyUnlessWritable() {
            ITextBuffer a = services.CreateBuffer("Hello");
            IProjectionBuffer p = Projection(Whole(a, SpanTrackingMode.EdgeInclusive), "!");
            using (ITextEdit edit = p.CreateEdit()) {
                Assert.False(edit.Delete(5, 1));
                Assert.True(edit.HasFailedChanges);
            }
            Assert.True(p.IsReadOnly(new Span(5, 1)));
            Assert.False(p.IsReadOnly(5));

            IProjectionBuffer writable = services.ProjectionFactory.CreateProjectionBuffer(null, new List<object> { "!" }, ProjectionBufferOptions.WritableLiteralSpans);
            writable.Insert(1, "?");
            Assert.Equal("!?", writable.CurrentSnapshot.GetText());
        }

        [Fact]
        public void ResolverSplitsInsertionsAtSeams() {
            ITextBuffer a = services.CreateBuffer("Hello");
            ITextBuffer b = services.CreateBuffer("World");
            IProjectionBuffer p = services.ProjectionFactory.CreateProjectionBuffer(
                new SplittingResolver(), new List<object> { Whole(a, SpanTrackingMode.EdgeInclusive), Whole(b, SpanTrackingMode.EdgeInclusive) }, ProjectionBufferOptions.None);
            p.Insert(5, "XY");
            Assert.Equal("HelloX", a.CurrentSnapshot.GetText());
            Assert.Equal("YWorld", b.CurrentSnapshot.GetText());
            Assert.Equal("HelloXYWorld", p.CurrentSnapshot.GetText());
            Assert.Same(b.CurrentSnapshot, p.CurrentSnapshot.MapToSourceSnapshot(6).Snapshot);
        }

        [Fact]
        public void SpanChangesRaiseEventsInOrder() {
            ITextBuffer a = services.CreateBuffer("Hello");
            ITextBuffer b = services.CreateBuffer("World");
            IProjectionBuffer p = Projection(Whole(a, SpanTrackingMode.EdgeInclusive));
            List<string> log = new();
            p.SourceBuffersChanged += (s, e) => log.Add("Buffers+" + e.AddedBuffers.Count);
            p.SourceSpansChanged += (s, e) => log.Add("Spans@" + e.SpanPosition + "+" + e.InsertedSpans.Count);
            p.Changed += (s, e) => log.Add("Changed");
            p.InsertSpan(1, Whole(b, SpanTrackingMode.EdgeInclusive));
            Assert.Equal(new[] { "Buffers+1", "Spans@1+1", "Changed" }, log);
            Assert.Equal("HelloWorld", p.CurrentSnapshot.GetText());

            p.DeleteSpans(0, 1);
            Assert.Equal("World", p.CurrentSnapshot.GetText());
            Assert.Equal(new[] { b }, p.SourceBuffers);
        }

        [Fact]
        public void RejectsInvalidSpans() {
            ITextBuffer a = services.CreateBuffer("Hello");
            Assert.Throws<ArgumentException>(() => Projection(a.CurrentSnapshot.CreateTrackingSpan(0, 3, SpanTrackingMode.EdgeExclusive), a.CurrentSnapshot.CreateTrackingSpan(2, 3, SpanTrackingMode.EdgeExclusive)));
            Assert.Throws<ArgumentException>(() => Projection(a.CurrentSnapshot.CreateTrackingSpan(0, 3, SpanTrackingMode.EdgeInclusive)));
            Assert.Throws<ArgumentException>(() => services.ProjectionFactory.CreateProjectionBuffer(null, new List<object> { 42 }, ProjectionBufferOptions.None));
            IProjectionBuffer permissive = services.ProjectionFactory.CreateProjectionBuffer(
                null, new List<object> { a.CurrentSnapshot.CreateTrackingSpan(0, 3, SpanTrackingMode.EdgeInclusive) }, ProjectionBufferOptions.PermissiveEdgeInclusiveSourceSpans);
            Assert.Equal("Hel", permissive.CurrentSnapshot.GetText());

            IProjectionBuffer inner = Projection(Whole(a, SpanTrackingMode.EdgeInclusive));
            IProjectionBuffer outer = Projection(Whole(inner, SpanTrackingMode.EdgeInclusive));
            Assert.Throws<ArgumentException>(() => inner.InsertSpan(1, Whole(outer, SpanTrackingMode.EdgeExclusive)));
        }

        [Fact]
        public void MapsAcrossSeams() {
            ITextBuffer a = services.CreateBuffer("Hello");
            ITextBuffer b = services.CreateBuffer("World");
            IProjectionSnapshot p = Projection(Whole(a, SpanTrackingMode.EdgeInclusive), Whole(b, SpanTrackingMode.EdgeInclusive)).CurrentSnapshot;
            Assert.Equal(new SnapshotPoint(a.CurrentSnapshot, 5), p.MapToSourceSnapshot(5, PositionAffinity.Predecessor));
            Assert.Equal(new SnapshotPoint(b.CurrentSnapshot, 0), p.MapToSourceSnapshot(5, PositionAffinity.Successor));
            Assert.Equal(2, p.MapToSourceSnapshots(5).Count);
            Assert.Equal(new SnapshotPoint(b.CurrentSnapshot, 0), p.MapToSourceSnapshot(0 + 5, PositionAffinity.Successor));
            Assert.Equal(5, p.MapFromSourceSnapshot(new SnapshotPoint(b.CurrentSnapshot, 0), PositionAffinity.Successor)!.Value.Position);
            ReadOnlyCollection<SnapshotSpan> pieces = p.MapToSourceSnapshots(new Span(3, 4));
            Assert.Equal(new[] { "lo", "Wo" }, pieces.Select(s => s.GetText()));
            Assert.Equal(new[] { new Span(6, 2) }, p.MapFromSourceSnapshot(new SnapshotSpan(b.CurrentSnapshot, 1, 2)));
            Assert.Throws<ArgumentException>(() => p.MapFromSourceSnapshot(new SnapshotPoint(services.CreateBuffer("x").CurrentSnapshot, 0), PositionAffinity.Successor));
        }

        [Fact]
        public void NestedSourceEditsFromProjectionHandlersKeepSourceEventOrder() {
            ITextBuffer s = services.CreateBuffer("abc");
            IProjectionBuffer p = Projection(Whole(s, SpanTrackingMode.EdgeInclusive));
            List<int> sourceVersions = new();
            s.Changed += (sender, e) => sourceVersions.Add(e.AfterVersion.VersionNumber);
            p.Changed += (sender, e) => {
                if (e.AfterVersion.VersionNumber == 1) {
                    s.Insert(0, "x");
                }
            };
            s.Insert(3, "d");
            Assert.Equal(new[] { 1, 2 }, sourceVersions);
            Assert.Equal("xabcd", p.CurrentSnapshot.GetText());
            Assert.Empty(services.Errors);
        }

        [Fact]
        public void RandomEditsKeepProjectionsConsistent() {
            Random random = new(2026);
            ITextBuffer s1 = services.CreateBuffer(RandomText(random, 40));
            ITextBuffer s2 = services.CreateBuffer(RandomText(random, 40));
            ITrackingSpan middle = s1.CurrentSnapshot.CreateTrackingSpan(5, 30, SpanTrackingMode.EdgeExclusive);
            ITrackingSpan whole = Whole(s2, SpanTrackingMode.EdgeInclusive);
            IProjectionBuffer p = Projection(middle, "|", whole);
            ITextSnapshot last = p.CurrentSnapshot;
            for (int i = 0; i < 400; i++) {
                switch (random.Next(3)) {
                    case 0:
                        RandomEdit(random, s1);
                        break;
                    case 1:
                        RandomEdit(random, s2);
                        break;
                    default:
                        RandomEdit(random, p);
                        break;
                }
                IProjectionSnapshot current = p.CurrentSnapshot;
                Assert.Equal(middle.GetText(s1.CurrentSnapshot) + "|" + s2.CurrentSnapshot.GetText(), current.GetText());
                Assert.Equal(string.Concat(current.GetSourceSpans().Select(x => x.GetText())), current.GetText());
                AssertChangesReplay(last, current);
                last = current;
            }
            Assert.Empty(services.Errors);
        }

        [Fact]
        public void ElisionHidesAndExposes() {
            ITextBuffer source = services.CreateBuffer("0123456789");
            IElisionBuffer e = Elision(source);
            List<string> log = new();
            e.SourceSpansChanged += (s, args) => log.Add("elided " + string.Join(",", args.ElidedSpans) + " expanded " + string.Join(",", args.ExpandedSpans));
            e.ElideSpans(new NormalizedSpanCollection(new Span(3, 3)));
            Assert.Equal("0126789", e.CurrentSnapshot.GetText());
            Assert.Equal(new[] { "elided [3..6) expanded " }, log);

            source.Insert(3, "a");
            Assert.Equal("012a6789", e.CurrentSnapshot.GetText());
            source.Insert(5, "h");
            Assert.Equal("012a6789", e.CurrentSnapshot.GetText());

            e.ExpandSpans(new NormalizedSpanCollection(new Span(0, source.CurrentSnapshot.Length)));
            Assert.Equal(source.CurrentSnapshot.GetText(), e.CurrentSnapshot.GetText());
        }

        [Fact]
        public void ElisionReexposesTextTypedWhereExposedTextWasDeleted() {
            ITextBuffer source = services.CreateBuffer("0123456789");
            IElisionBuffer e = Elision(source);
            e.ElideSpans(new NormalizedSpanCollection(new[] { new Span(2, 2), new Span(6, 2) }));
            Assert.Equal("014589", e.CurrentSnapshot.GetText());
            source.Delete(new Span(4, 2));
            Assert.Equal("0189", e.CurrentSnapshot.GetText());
            source.Insert(4, "Z");
            Assert.Equal("01Z89", e.CurrentSnapshot.GetText());
        }

        [Fact]
        public void ElisionKeepsTextHiddenAtTheStartOfTheSource() {
            ITextBuffer source = services.CreateBuffer("0123456789");
            IElisionBuffer e = Elision(source);
            e.ElideSpans(new NormalizedSpanCollection(new Span(0, 3)));
            source.Insert(0, "X");
            Assert.Equal("3456789", e.CurrentSnapshot.GetText());
        }

        [Fact]
        public void ElisionEditsAndMapping() {
            ITextBuffer source = services.CreateBuffer("0123456789");
            IElisionBuffer e = Elision(source);
            e.ElideSpans(new NormalizedSpanCollection(new Span(3, 3)));
            e.Insert(3, "+");
            Assert.Equal("012+3456789", source.CurrentSnapshot.GetText());
            Assert.Equal("012+6789", e.CurrentSnapshot.GetText());

            IElisionSnapshot s = e.CurrentSnapshot;
            Assert.Null(s.MapFromSourceSnapshot(new SnapshotPoint(source.CurrentSnapshot, 5), PositionAffinity.Successor));
            Assert.Equal(4, s.MapFromSourceSnapshotToNearest(new SnapshotPoint(source.CurrentSnapshot, 6)).Position);
            Assert.Equal(2, s.MapToSourceSnapshots(new Span(1, 5)).Count);

            IElisionBuffer filled = services.ProjectionFactory.CreateElisionBuffer(
                null, new NormalizedSnapshotSpanCollection(new SnapshotSpan(source.CurrentSnapshot, 0, source.CurrentSnapshot.Length)), ElisionBufferOptions.FillInMappingMode);
            filled.ElideSpans(new NormalizedSpanCollection(new Span(4, 3)));
            SnapshotSpan one = Assert.Single(filled.CurrentSnapshot.MapToSourceSnapshots(new Span(1, 5)));
            Assert.Equal(new Span(1, 8), one.Span);
        }

        [Fact]
        public void RandomElisionStaysConsistent() {
            Random random = new(77);
            ITextBuffer source = services.CreateBuffer(RandomText(random, 60));
            IElisionBuffer e = Elision(source);
            ITextSnapshot last = e.CurrentSnapshot;
            for (int i = 0; i < 400; i++) {
                int length = source.CurrentSnapshot.Length;
                int start = random.Next(length + 1);
                Span span = new(start, random.Next(Math.Min(8, length - start) + 1));
                switch (random.Next(4)) {
                    case 0:
                        e.ElideSpans(new NormalizedSpanCollection(span));
                        break;
                    case 1:
                        e.ExpandSpans(new NormalizedSpanCollection(span));
                        break;
                    case 2:
                        RandomEdit(random, e);
                        break;
                    default:
                        RandomEdit(random, source);
                        break;
                }
                IElisionSnapshot current = e.CurrentSnapshot;
                Assert.Same(source.CurrentSnapshot, current.SourceSnapshot);
                Assert.Equal(string.Concat(current.GetSourceSpans().Select(x => x.GetText())), current.GetText());
                AssertChangesReplay(last, current);
                last = current;
            }
            Assert.Empty(services.Errors);
        }

        [Fact]
        public void BufferGraphMapsUpAndDown() {
            ITextBuffer s = services.CreateBuffer("abcdef");
            IProjectionBuffer p = Projection(Whole(s, SpanTrackingMode.EdgeInclusive), "!");
            IElisionBuffer e = services.ProjectionFactory.CreateElisionBuffer(
                null, new NormalizedSnapshotSpanCollection(new SnapshotSpan(p.CurrentSnapshot, 0, p.CurrentSnapshot.Length)), ElisionBufferOptions.None);
            e.ElideSpans(new NormalizedSpanCollection(new Span(1, 2)));
            Assert.Equal("adef!", e.CurrentSnapshot.GetText());

            IBufferGraph graph = services.GraphFactory.CreateBufferGraph(e);
            Assert.Same(graph, services.GraphFactory.CreateBufferGraph(e));
            Assert.Equal(4, graph.GetTextBuffers(_ => true).Count);

            SnapshotPoint? down = graph.MapDownToBuffer(new SnapshotPoint(e.CurrentSnapshot, 1), PointTrackingMode.Positive, s, PositionAffinity.Successor);
            Assert.Equal(3, down!.Value.Position);
            // Position 1 is the edge of the exposed "a", so it maps; position 2, between the hidden "b" and "c", does not.
            Assert.Equal(1, graph.MapUpToBuffer(new SnapshotPoint(s.CurrentSnapshot, 1), PointTrackingMode.Positive, PositionAffinity.Successor, e)!.Value.Position);
            Assert.Null(graph.MapUpToBuffer(new SnapshotPoint(s.CurrentSnapshot, 2), PointTrackingMode.Positive, PositionAffinity.Successor, e));
            Assert.Equal(2, graph.MapUpToBuffer(new SnapshotPoint(s.CurrentSnapshot, 4), PointTrackingMode.Positive, PositionAffinity.Successor, e)!.Value.Position);

            NormalizedSnapshotSpanCollection spans = graph.MapDownToBuffer(new SnapshotSpan(e.CurrentSnapshot, 0, 3), SpanTrackingMode.EdgeExclusive, s);
            Assert.Equal(new[] { new Span(0, 1), new Span(3, 2) }, spans.Select(x => x.Span));

            IMappingPoint point = graph.CreateMappingPoint(new SnapshotPoint(s.CurrentSnapshot, 4), PointTrackingMode.Positive);
            s.Insert(0, "Z");
            Assert.Equal("Zadef!", e.CurrentSnapshot.GetText());
            Assert.Equal('e', point.GetPoint(e, PositionAffinity.Successor)!.Value.GetChar());
            Assert.Same(s.CurrentSnapshot, point.GetInsertionPoint(b => ReferenceEquals(b, s))!.Value.Snapshot);

            IMappingSpan mapped = graph.CreateMappingSpan(new SnapshotSpan(e.CurrentSnapshot, 1, 3), SpanTrackingMode.EdgeExclusive);
            Assert.Equal("ade", string.Concat(mapped.GetSpans(s).Select(x => x.GetText())));
        }

        [Fact]
        public void BufferGraphFollowsSourceBufferChanges() {
            ITextBuffer s = services.CreateBuffer("abc");
            ITextBuffer t = services.CreateBuffer("xyz");
            IProjectionBuffer p = Projection(Whole(s, SpanTrackingMode.EdgeInclusive));
            IBufferGraph graph = services.GraphFactory.CreateBufferGraph(p);
            GraphBuffersChangedEventArgs? args = null;
            graph.GraphBuffersChanged += (sender, e) => args = e;
            p.InsertSpan(1, Whole(t, SpanTrackingMode.EdgeInclusive));
            Assert.NotNull(args);
            Assert.Equal(new[] { t }, args!.AddedBuffers);
            Assert.Equal(2, graph.MapDownToBuffer(new SnapshotPoint(p.CurrentSnapshot, 5), PointTrackingMode.Positive, t, PositionAffinity.Successor)!.Value.Position);
        }

        IProjectionBuffer Projection(params object[] spans) => services.ProjectionFactory.CreateProjectionBuffer(null, spans.ToList(), ProjectionBufferOptions.None);

        IElisionBuffer Elision(ITextBuffer source) {
            NormalizedSnapshotSpanCollection all = new(new SnapshotSpan(source.CurrentSnapshot, 0, source.CurrentSnapshot.Length));
            return services.ProjectionFactory.CreateElisionBuffer(null, all, ElisionBufferOptions.None);
        }

        static ITrackingSpan Whole(ITextBuffer buffer, SpanTrackingMode mode) => buffer.CurrentSnapshot.CreateTrackingSpan(0, buffer.CurrentSnapshot.Length, mode);

        static string RandomText(Random random, int length) {
            char[] chars = new char[length];
            for (int i = 0; i < length; i++) {
                chars[i] = "abcdefgh \n"[random.Next(10)];
            }
            return new string(chars);
        }

        static void RandomEdit(Random random, ITextBuffer buffer) {
            int length = buffer.CurrentSnapshot.Length;
            int start = random.Next(length + 1);
            int removed = random.Next(Math.Min(5, length - start) + 1);
            buffer.Replace(new Span(start, removed), RandomText(random, random.Next(4)));
        }

        /// <summary>
        /// Replays the changes of every version from one snapshot to another on the text, which must give the new text.
        /// </summary>
        static void AssertChangesReplay(ITextSnapshot from, ITextSnapshot to) {
            StringBuilder text = new(from.GetText());
            for (ITextVersion v = from.Version; v.VersionNumber < to.Version.VersionNumber; v = v.Next!) {
                IList<ITextChange> changes = v.Changes!;
                for (int i = changes.Count - 1; i >= 0; i--) {
                    ITextChange c = changes[i];
                    Assert.Equal(c.OldText, text.ToString(c.OldPosition, c.OldLength));
                    text.Remove(c.OldPosition, c.OldLength).Insert(c.OldPosition, c.NewText);
                }
                Assert.Equal(v.Next!.Length, text.Length);
            }
            Assert.Equal(to.GetText(), text.ToString());
        }

        /// <summary>
        /// Puts the first character of an insertion at a seam in the first source, the rest in the last.
        /// </summary>
        sealed class SplittingResolver : IProjectionEditResolver {
            public void FillInInsertionSizes(SnapshotPoint projectionInsertionPoint, ReadOnlyCollection<SnapshotPoint> sourceInsertionPoints, string insertionText, IList<int> insertionSizes) {
                insertionSizes[0] = Math.Min(1, insertionText.Length);
                insertionSizes[insertionSizes.Count - 1] += insertionText.Length - insertionSizes[0];
            }

            public void FillInReplacementSizes(SnapshotSpan projectionReplacementSpan, ReadOnlyCollection<SnapshotSpan> sourceReplacementSpans, string insertionText, IList<int> insertionSizes) {
                insertionSizes[0] = insertionText.Length;
            }

            public int GetTypicalInsertionPosition(SnapshotPoint projectionInsertionPoint, ReadOnlyCollection<SnapshotPoint> sourceInsertionPoints) => sourceInsertionPoints.Count - 1;
        }
    }
}
