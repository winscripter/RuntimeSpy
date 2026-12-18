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
using System.Reflection;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    // A small, string-backed text buffer for testing edit points. It supports what EditPointOnVSText uses:
    // snapshots and lines, edits, and tracking points that follow edits. Anything else throws.

    sealed class TestTextBuffer : ITextBuffer {
        readonly List<(int Version, int Position, int OldLength, int NewLength)> changes = new();
        TestSnapshot current;

        public TestTextBuffer(string text) => current = new TestSnapshot(this, text, 0);

        public ITextSnapshot CurrentSnapshot => current;
        public PropertyCollection Properties { get; } = new();
        public string Text => current.GetText();
        public HashSet<int> ReadOnlyPositions { get; } = new();

        internal int TrackPosition(int position, int fromVersion, int toVersion, PointTrackingMode mode) {
            foreach ((int version, int start, int oldLength, int newLength) in changes) {
                if (version < fromVersion || version >= toVersion) {
                    continue;
                }
                if (position > start + oldLength || (position == start + oldLength && oldLength > 0)) {
                    position += newLength - oldLength;
                } else if (position > start || (position == start && mode == PointTrackingMode.Positive && newLength > 0)) {
                    position = mode == PointTrackingMode.Positive ? start + newLength : start;
                }
            }
            return position;
        }

        internal ITextSnapshot ApplyChanges(IReadOnlyList<(int Position, int OldLength, string Text)> edits) {
            // Edits are given against the current snapshot; apply them from the end so positions stay valid.
            string text = current.GetText();
            foreach ((int position, int oldLength, string newText) in edits.OrderByDescending(x => x.Position)) {
                text = text.Substring(0, position) + newText + text.Substring(position + oldLength);
            }
            int shift = 0;
            foreach ((int position, int oldLength, string newText) in edits.OrderBy(x => x.Position)) {
                changes.Add((current.VersionNumber, position + shift, oldLength, newText.Length));
                shift += newText.Length - oldLength;
            }
            current = new TestSnapshot(this, text, current.VersionNumber + 1);
            return current;
        }

        public ITextSnapshot Insert(int position, string text) => ApplyChanges(new[] { (position, 0, text) });
        public ITextSnapshot Delete(Span deleteSpan) => ApplyChanges(new[] { (deleteSpan.Start, deleteSpan.Length, string.Empty) });
        public ITextSnapshot Replace(Span replaceSpan, string replaceWith) => ApplyChanges(new[] { (replaceSpan.Start, replaceSpan.Length, replaceWith) });
        public ITextEdit CreateEdit() => new TestEdit(this);
        public ITextEdit CreateEdit(EditOptions options, int? reiteratedVersionNumber, object? editTag) => new TestEdit(this);
        public bool IsReadOnly(Span span) => Enumerable.Range(span.Start, Math.Max(1, span.Length)).Any(ReadOnlyPositions.Contains);
        public bool IsReadOnly(Span span, bool isEdit) => IsReadOnly(span);
        public bool IsReadOnly(int position) => ReadOnlyPositions.Contains(position);
        public bool IsReadOnly(int position, bool isEdit) => IsReadOnly(position);

        public IContentType ContentType => throw new NotSupportedException();
        public bool EditInProgress => false;
        public void ChangeContentType(IContentType newContentType, object editTag) => throw new NotSupportedException();
        public bool CheckEditAccess() => true;
        public IReadOnlyRegionEdit CreateReadOnlyRegionEdit() => throw new NotSupportedException();
        public IReadOnlyRegionEdit CreateReadOnlyRegionEdit(EditOptions options, int? reiteratedVersionNumber, object? editTag) => throw new NotSupportedException();
        public NormalizedSpanCollection GetReadOnlyExtents(Span span) => throw new NotSupportedException();
        public void TakeThreadOwnership() { }

#pragma warning disable CS0067
        public event EventHandler<SnapshotSpanEventArgs>? ReadOnlyRegionsChanged;
        public event EventHandler<TextContentChangedEventArgs>? Changed;
        public event EventHandler<TextContentChangedEventArgs>? ChangedLowPriority;
        public event EventHandler<TextContentChangedEventArgs>? ChangedHighPriority;
        public event EventHandler<TextContentChangingEventArgs>? Changing;
        public event EventHandler? PostChanged;
        public event EventHandler<ContentTypeChangedEventArgs>? ContentTypeChanged;
#pragma warning restore CS0067
    }

    sealed class TestEdit : ITextEdit {
        readonly TestTextBuffer buffer;
        readonly List<(int, int, string)> edits = new();

        public TestEdit(TestTextBuffer buffer) {
            this.buffer = buffer;
            Snapshot = buffer.CurrentSnapshot;
        }

        public ITextSnapshot Snapshot { get; }
        public bool HasEffectiveChanges => edits.Count > 0;
        public bool HasFailedChanges => false;
        public bool Canceled { get; private set; }

        public bool Insert(int position, string text) { edits.Add((position, 0, text)); return true; }
        public bool Insert(int position, char[] characterBuffer, int startIndex, int length) => Insert(position, new string(characterBuffer, startIndex, length));
        public bool Delete(Span deleteSpan) { edits.Add((deleteSpan.Start, deleteSpan.Length, string.Empty)); return true; }
        public bool Delete(int startPosition, int charsToDelete) => Delete(new Span(startPosition, charsToDelete));
        public bool Replace(Span replaceSpan, string replaceWith) { edits.Add((replaceSpan.Start, replaceSpan.Length, replaceWith)); return true; }
        public bool Replace(int startPosition, int charsToReplace, string replaceWith) => Replace(new Span(startPosition, charsToReplace), replaceWith);
        public ITextSnapshot Apply() => edits.Count == 0 ? buffer.CurrentSnapshot : buffer.ApplyChanges(edits);
        public void Cancel() => Canceled = true;
        public void Dispose() { }
    }

    sealed class TestSnapshot : ITextSnapshot {
        readonly TestTextBuffer buffer;
        readonly string text;
        readonly List<TestLine> lines = new();

        public TestSnapshot(TestTextBuffer buffer, string text, int version) {
            this.buffer = buffer;
            this.text = text;
            VersionNumber = version;
            int start = 0;
            while (true) {
                int end = start;
                while (end < text.Length && text[end] != '\r' && text[end] != '\n') {
                    end++;
                }
                int breakLength = end >= text.Length ? 0 : text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? 2 : 1;
                lines.Add(new TestLine(this, lines.Count, start, end - start, breakLength));
                if (breakLength == 0) {
                    break;
                }
                start = end + breakLength;
            }
        }

        public int VersionNumber { get; }
        public ITextBuffer TextBuffer => buffer;
        public int Length => text.Length;
        public int LineCount => lines.Count;
        public char this[int position] => text[position];
        public IEnumerable<ITextSnapshotLine> Lines => lines;
        public string GetText() => text;
        public string GetText(Span span) => text.Substring(span.Start, span.Length);
        public string GetText(int startIndex, int length) => text.Substring(startIndex, length);
        public char[] ToCharArray(int startIndex, int length) => text.ToCharArray(startIndex, length);
        public void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count) => text.CopyTo(sourceIndex, destination, destinationIndex, count);
        public ITextSnapshotLine GetLineFromLineNumber(int lineNumber) => lines[lineNumber];
        public ITextSnapshotLine GetLineFromPosition(int position) => lines.Last(x => x.Start.Position <= position);
        public int GetLineNumberFromPosition(int position) => GetLineFromPosition(position).LineNumber;
        public ITrackingPoint CreateTrackingPoint(int position, PointTrackingMode trackingMode) => new TestTrackingPoint(buffer, VersionNumber, position, trackingMode);
        public ITrackingPoint CreateTrackingPoint(int position, PointTrackingMode trackingMode, TrackingFidelityMode trackingFidelity) => CreateTrackingPoint(position, trackingMode);
        public void Write(TextWriter writer) => writer.Write(text);
        public void Write(TextWriter writer, Span span) => writer.Write(GetText(span));

        public IContentType ContentType => throw new NotSupportedException();
        public ITextVersion Version => throw new NotSupportedException();
        public ITrackingSpan CreateTrackingSpan(Span span, SpanTrackingMode trackingMode) => throw new NotSupportedException();
        public ITrackingSpan CreateTrackingSpan(Span span, SpanTrackingMode trackingMode, TrackingFidelityMode trackingFidelity) => throw new NotSupportedException();
        public ITrackingSpan CreateTrackingSpan(int start, int length, SpanTrackingMode trackingMode) => throw new NotSupportedException();
        public ITrackingSpan CreateTrackingSpan(int start, int length, SpanTrackingMode trackingMode, TrackingFidelityMode trackingFidelity) => throw new NotSupportedException();
    }

    sealed class TestLine : ITextSnapshotLine {
        readonly TestSnapshot snapshot;
        readonly int start;

        public TestLine(TestSnapshot snapshot, int lineNumber, int start, int length, int lineBreakLength) {
            this.snapshot = snapshot;
            LineNumber = lineNumber;
            this.start = start;
            Length = length;
            LineBreakLength = lineBreakLength;
        }

        public ITextSnapshot Snapshot => snapshot;
        public int LineNumber { get; }
        public int Length { get; }
        public int LineBreakLength { get; }
        public int LengthIncludingLineBreak => Length + LineBreakLength;
        public SnapshotPoint Start => new(snapshot, start);
        public SnapshotPoint End => new(snapshot, start + Length);
        public SnapshotPoint EndIncludingLineBreak => new(snapshot, start + Length + LineBreakLength);
        public SnapshotSpan Extent => new(Start, End);
        public SnapshotSpan ExtentIncludingLineBreak => new(Start, EndIncludingLineBreak);
        public string GetText() => snapshot.GetText(start, Length);
        public string GetTextIncludingLineBreak() => snapshot.GetText(start, LengthIncludingLineBreak);
        public string GetLineBreakText() => snapshot.GetText(start + Length, LineBreakLength);
    }

    sealed class TestTrackingPoint : ITrackingPoint {
        readonly TestTextBuffer buffer;
        readonly int version;
        readonly int position;

        public TestTrackingPoint(TestTextBuffer buffer, int version, int position, PointTrackingMode mode) {
            this.buffer = buffer;
            this.version = version;
            this.position = position;
            TrackingMode = mode;
        }

        public ITextBuffer TextBuffer => buffer;
        public PointTrackingMode TrackingMode { get; }
        public TrackingFidelityMode TrackingFidelity => TrackingFidelityMode.Forward;
        public int GetPosition(ITextSnapshot snapshot) => buffer.TrackPosition(position, version, ((TestSnapshot)snapshot).VersionNumber, TrackingMode);
        public SnapshotPoint GetPoint(ITextSnapshot snapshot) => new(snapshot, GetPosition(snapshot));
        public char GetCharacter(ITextSnapshot snapshot) => snapshot[GetPosition(snapshot)];
        public int GetPosition(ITextVersion version) => throw new NotSupportedException();
    }

    /// <summary>
    /// An EnvDTE.TextDocument that is only a parent for points: every member returns a default.
    /// </summary>
    public class TextDocumentProxy : DispatchProxy {
        public static EnvDTE.TextDocument Create() => DispatchProxy.Create<EnvDTE.TextDocument, TextDocumentProxy>();

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) {
            Type type = targetMethod!.ReturnType;
            return type.IsValueType && type != typeof(void) ? Activator.CreateInstance(type) : null;
        }
    }

    sealed class TestClipboard : VSText.ITextClipboard {
        public string? Text { get; set; }
        public string? GetText() => Text;
        public void SetText(string text) => Text = text;
    }
}
