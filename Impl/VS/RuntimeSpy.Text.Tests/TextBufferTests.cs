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
using Microsoft.VisualStudio.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace RuntimeSpy.Text.Tests {
    public class TextBufferTests {
        readonly TestServices services = new();

        [Fact]
        public void SimpleEditsCreateVersions() {
            ITextBuffer buffer = services.CreateBuffer("hello");
            ITextSnapshot v0 = buffer.CurrentSnapshot;
            ITextSnapshot v1 = buffer.Insert(5, " world");
            ITextSnapshot v2 = buffer.Delete(new Span(0, 6));
            ITextSnapshot v3 = buffer.Replace(new Span(0, 5), "earth");
            Assert.Equal("hello", v0.GetText());
            Assert.Equal("hello world", v1.GetText());
            Assert.Equal("world", v2.GetText());
            Assert.Equal("earth", v3.GetText());
            Assert.Equal(new[] { 0, 1, 2, 3 }, new[] { v0, v1, v2, v3 }.Select(s => s.Version.VersionNumber));
            Assert.Same(v1.Version, v0.Version.Next);
            Assert.Same(v3, buffer.CurrentSnapshot);
            Assert.Null(v3.Version.Changes);
            Assert.Empty(services.Errors);
        }

        [Fact]
        public void EditPositionsReferToTheSnapshotTheEditStartedOn() {
            ITextBuffer buffer = services.CreateBuffer("abcdef");
            ITextSnapshot before = buffer.CurrentSnapshot;
            using (ITextEdit edit = buffer.CreateEdit()) {
                edit.Insert(0, "X");
                edit.Delete(2, 1);
                edit.Replace(4, 2, "!");
                edit.Apply();
            }
            Assert.Equal("Xabd!", buffer.CurrentSnapshot.GetText());
            INormalizedTextChangeCollection changes = before.Version.Changes!;
            Assert.Equal(3, changes.Count);
            Assert.Equal(new[] { 0, 2, 4 }, changes.Select(c => c.OldPosition));
            Assert.Equal(new[] { 0, 3, 4 }, changes.Select(c => c.NewPosition));
        }

        [Fact]
        public void InsertionsAtOnePositionKeepTheirOrderAndTouchingChangesMerge() {
            ITextBuffer buffer = services.CreateBuffer("abcdef");
            ITextSnapshot before = buffer.CurrentSnapshot;
            using (ITextEdit edit = buffer.CreateEdit()) {
                edit.Insert(1, "1");
                edit.Insert(1, "2");
                edit.Delete(1, 2);
                edit.Apply();
            }
            Assert.Equal("a12def", buffer.CurrentSnapshot.GetText());
            ITextChange change = Assert.Single(before.Version.Changes!);
            Assert.Equal(new Span(1, 2), change.OldSpan);
            Assert.Equal("bc", change.OldText);
            Assert.Equal("12", change.NewText);
        }

        [Fact]
        public void EmptyEditCreatesNoVersion() {
            ITextBuffer buffer = services.CreateBuffer("abc");
            ITextSnapshot before = buffer.CurrentSnapshot;
            int changed = 0;
            buffer.Changed += (s, e) => changed++;
            using (ITextEdit edit = buffer.CreateEdit()) {
                Assert.True(edit.Insert(1, string.Empty));
                Assert.False(edit.HasEffectiveChanges);
                Assert.Same(before, edit.Apply());
            }
            Assert.Equal(0, changed);
            Assert.False(buffer.EditInProgress);
        }

        [Fact]
        public void OnlyOneEditAtATime() {
            ITextBuffer buffer = services.CreateBuffer("abc");
            ITextEdit edit = buffer.CreateEdit();
            Assert.True(buffer.EditInProgress);
            Assert.Throws<InvalidOperationException>(() => buffer.CreateEdit());
            Assert.Throws<InvalidOperationException>(() => buffer.CreateReadOnlyRegionEdit());
            edit.Apply();
            Assert.Throws<InvalidOperationException>(() => edit.Apply());
            Assert.Throws<InvalidOperationException>(() => edit.Insert(0, "x"));
            edit.Dispose();
            buffer.CreateEdit().Dispose();
            Assert.False(buffer.EditInProgress);
        }

        [Fact]
        public void EventsAreRaisedInOrderWithNestedEditsAndOnePostChanged() {
            ITextBuffer buffer = services.CreateBuffer("a");
            List<string> log = new();
            buffer.Changing += (s, e) => log.Add("Changing" + e.Before.Version.VersionNumber);
            buffer.ChangedHighPriority += (s, e) => log.Add("High" + e.AfterVersion.VersionNumber);
            buffer.Changed += (s, e) => {
                log.Add("Changed" + e.AfterVersion.VersionNumber);
                if (e.AfterVersion.VersionNumber == 1) {
                    buffer.Insert(0, "nested");
                }
            };
            buffer.ChangedLowPriority += (s, e) => log.Add("Low" + e.AfterVersion.VersionNumber);
            buffer.PostChanged += (s, e) => log.Add("Post");
            buffer.Insert(1, "b");
            Assert.Equal(new[] { "Changing0", "High1", "Changed1", "Changing1", "Low1", "High2", "Changed2", "Low2", "Post" }, log);
            Assert.Equal("nestedab", buffer.CurrentSnapshot.GetText());
            Assert.Empty(services.Errors);
        }

        [Fact]
        public void ChangingCanCancelAndAllowsANewEdit() {
            ITextBuffer buffer = services.CreateBuffer("abc");
            ITextSnapshot before = buffer.CurrentSnapshot;
            bool cancel = true;
            buffer.Changing += (s, e) => {
                if (cancel) {
                    e.Cancel();
                    Assert.False(buffer.EditInProgress);
                }
            };
            ITextEdit edit = buffer.CreateEdit();
            edit.Insert(0, "x");
            Assert.Same(before, edit.Apply());
            Assert.True(edit.Canceled);
            Assert.False(buffer.EditInProgress);
            cancel = false;
            Assert.Equal("xabc", buffer.Insert(0, "x").GetText());
        }

        [Fact]
        public void HandlerExceptionsGoToTheErrorHandlerAndOthersStillRun() {
            ITextBuffer buffer = services.CreateBuffer("abc");
            bool secondRan = false;
            buffer.Changed += (s, e) => throw new InvalidOperationException("boom");
            buffer.Changed += (s, e) => secondRan = true;
            buffer.Insert(0, "x");
            Assert.True(secondRan);
            Exception error = Assert.Single(services.Errors);
            Assert.Equal("boom", error.Message);
        }

        [Fact]
        public void ReadOnlyRegionsBlockEdits() {
            ITextBuffer buffer = services.CreateBuffer("0123456789");
            IReadOnlyRegion allow;
            IReadOnlyRegion deny;
            SnapshotSpan changedSpan = default;
            buffer.ReadOnlyRegionsChanged += (s, e) => changedSpan = e.Span;
            using (IReadOnlyRegionEdit edit = buffer.CreateReadOnlyRegionEdit()) {
                allow = edit.CreateReadOnlyRegion(new Span(2, 2));
                deny = edit.CreateReadOnlyRegion(new Span(6, 2), SpanTrackingMode.EdgeExclusive, EdgeInsertionMode.Deny);
                edit.Apply();
            }
            Assert.Equal(new Span(2, 6), changedSpan.Span);

            Assert.False(buffer.IsReadOnly(2));
            Assert.True(buffer.IsReadOnly(3));
            Assert.False(buffer.IsReadOnly(4));
            Assert.True(buffer.IsReadOnly(6));
            Assert.True(buffer.IsReadOnly(8));
            Assert.True(buffer.IsReadOnly(new Span(0, 3)));
            Assert.False(buffer.IsReadOnly(new Span(0, 2)));
            Assert.Equal(new[] { new Span(2, 2), new Span(6, 2) }, buffer.GetReadOnlyExtents(new Span(0, 10)));

            using (ITextEdit edit = buffer.CreateEdit()) {
                Assert.True(edit.Insert(2, "a"));
                Assert.False(edit.Insert(3, "b"));
                Assert.False(edit.Replace(new Span(4, 2), "c"));
                Assert.False(edit.Delete(new Span(7, 1)));
                Assert.True(edit.HasFailedChanges);
                edit.Apply();
            }
            Assert.Equal("01a23456789", buffer.CurrentSnapshot.GetText());

            using (IReadOnlyRegionEdit edit = buffer.CreateReadOnlyRegionEdit()) {
                edit.RemoveReadOnlyRegion(allow);
                edit.RemoveReadOnlyRegion(deny);
                edit.Apply();
            }
            Assert.False(buffer.IsReadOnly(new Span(0, buffer.CurrentSnapshot.Length)));
        }

        [Fact]
        public void DynamicReadOnlyRegionsAskTheirCallback() {
            ITextBuffer buffer = services.CreateBuffer("0123456789");
            bool active = false;
            List<bool> asked = new();
            using (IReadOnlyRegionEdit edit = buffer.CreateReadOnlyRegionEdit()) {
                edit.CreateDynamicReadOnlyRegion(new Span(2, 4), SpanTrackingMode.EdgeExclusive, EdgeInsertionMode.Allow, isEdit => {
                    asked.Add(isEdit);
                    return active;
                });
                edit.Apply();
            }
            Assert.False(buffer.IsReadOnly(3));
            active = true;
            Assert.True(buffer.IsReadOnly(3, true));
            Assert.Equal(new[] { false, true }, asked);
        }

        [Fact]
        public void ChangeContentTypeMakesAVersionWithoutChanges() {
            ITextBuffer buffer = services.CreateBuffer("abc");
            ITextSnapshot before = buffer.CurrentSnapshot;
            IContentType inert = services.BufferFactory.InertContentType;
            ContentTypeChangedEventArgs? args = null;
            buffer.ContentTypeChanged += (s, e) => args = e;
            buffer.ChangeContentType(inert, null);
            Assert.Same(inert, buffer.ContentType);
            Assert.Same(inert, buffer.CurrentSnapshot.ContentType);
            Assert.Same(services.BufferFactory.PlaintextContentType, before.ContentType);
            Assert.Empty(before.Version.Changes!);
            Assert.Equal(before.Version.ReiteratedVersionNumber, buffer.CurrentSnapshot.Version.ReiteratedVersionNumber);
            Assert.NotNull(args);
            Assert.Same(inert, args!.AfterContentType);
        }

        [Fact]
        public void ReiteratedVersionNumberComesFromTheEdit() {
            ITextBuffer buffer = services.CreateBuffer("abc");
            buffer.Insert(3, "d");
            using (ITextEdit undo = buffer.CreateEdit(EditOptions.None, 0, null)) {
                undo.Delete(3, 1);
                undo.Apply();
            }
            Assert.Equal(2, buffer.CurrentSnapshot.Version.VersionNumber);
            Assert.Equal(0, buffer.CurrentSnapshot.Version.ReiteratedVersionNumber);
            Assert.Throws<ArgumentOutOfRangeException>(() => buffer.CreateEdit(EditOptions.None, 99, null));
        }

        [Fact]
        public void SnapshotLinesAndLineBreaks() {
            ITextSnapshot snapshot = services.CreateBuffer("one\r\ntwo\nthree").CurrentSnapshot;
            Assert.Equal(3, snapshot.LineCount);
            ITextSnapshotLine first = snapshot.GetLineFromLineNumber(0);
            Assert.Equal("one", first.GetText());
            Assert.Equal("\r\n", first.GetLineBreakText());
            Assert.Equal(5, first.LengthIncludingLineBreak);
            Assert.Equal(1, snapshot.GetLineNumberFromPosition(5));
            Assert.Equal(0, snapshot.GetLineNumberFromPosition(4));
            Assert.Equal(new[] { "one", "two", "three" }, snapshot.Lines.Select(l => l.GetText()));
            Assert.Equal(0, snapshot.GetLineFromLineNumber(2).LineBreakLength);
        }

        [Fact]
        public void BufferFromSnapshotSpanSharesText() {
            ITextBuffer source = services.CreateBuffer(new string('x', 5000) + "middle" + new string('y', 5000));
            SnapshotSpan span = new(source.CurrentSnapshot, 5000, 6);
            ITextBuffer copy = services.BufferFactory.CreateTextBuffer(span, services.BufferFactory.TextContentType);
            Assert.Equal("middle", copy.CurrentSnapshot.GetText());
            Assert.Equal(0, copy.CurrentSnapshot.Version.VersionNumber);
        }

        [Fact]
        public void ThreadOwnershipBlocksOtherThreads() {
            ITextBuffer buffer = services.CreateBuffer("abc");
            buffer.TakeThreadOwnership();
            Assert.True(buffer.CheckEditAccess());
            bool otherAccess = true;
            Exception? otherError = null;
            System.Threading.Thread thread = new(() => {
                otherAccess = buffer.CheckEditAccess();
                try {
                    buffer.Insert(0, "x");
                } catch (Exception e) {
                    otherError = e;
                }
            });
            thread.Start();
            thread.Join();
            Assert.False(otherAccess);
            Assert.IsType<InvalidOperationException>(otherError);
        }
    }
}
