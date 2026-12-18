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

using EnvDTE;
using Microsoft;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using System;

namespace RuntimeSpy.ProjectSystem.Core.VSText {
    /// <summary>
    /// <para>
    ///   An EnvDTE <see cref="TextPoint"/> over a Microsoft.VisualStudio.Text buffer.
    /// </para>
    /// <para>
    ///   As in EnvDTE, lines, columns and offsets are 1-based, and a line break counts as one character
    ///   whether it is \n or \r\n. The point follows edits made to the buffer (text inserted exactly at the
    ///   point goes after it). It never moves the caret: the caret belongs to TextSelection.
    /// </para>
    /// </summary>
    public class TextPointOnVSText : TextPoint {
        readonly ITextBuffer buffer;
        readonly ITextView? textView;
        readonly TextDocument parent;
        readonly VSTextServices services;
        ITrackingPoint trackingPoint;

        /// <summary>
        /// Creates a text point.
        /// </summary>
        /// <param name="sp">The position.</param>
        /// <param name="parent">The document.</param>
        /// <param name="textView">The view showing the buffer, or null. Used for the editor options and TryToShow.</param>
        /// <param name="services">Optional services for edit points made from this point.</param>
        public TextPointOnVSText(SnapshotPoint sp, TextDocument parent, ITextView? textView, VSTextServices? services = null) {
            buffer = sp.Snapshot.TextBuffer;
            this.parent = Requires.NotNull(parent, nameof(parent));
            this.textView = textView;
            this.services = services ?? VSTextServices.None;
            trackingPoint = CreateTrackingPoint(sp);
        }

        protected ITextBuffer Buffer => buffer;
        protected ITextView? TextView => textView;
        protected VSTextServices Services => services;

        /// <summary>
        /// The position in the current snapshot of the buffer.
        /// </summary>
        protected SnapshotPoint Point {
            get => trackingPoint.GetPoint(buffer.CurrentSnapshot);
            set => trackingPoint = CreateTrackingPoint(value.TranslateTo(buffer.CurrentSnapshot, PointTrackingMode.Negative));
        }

        static ITrackingPoint CreateTrackingPoint(SnapshotPoint point) => point.Snapshot.CreateTrackingPoint(point.Position, PointTrackingMode.Negative);

        #region Comparisons

        public bool EqualTo(TextPoint Point) => AbsoluteCharOffset == Point.AbsoluteCharOffset;

        public bool LessThan(TextPoint Point) => AbsoluteCharOffset < Point.AbsoluteCharOffset;

        public bool GreaterThan(TextPoint Point) => AbsoluteCharOffset > Point.AbsoluteCharOffset;

        #endregion

        #region Position

        public int Line => Point.GetContainingLineNumber() + 1;

        public int LineCharOffset {
            get {
                SnapshotPoint point = Point;
                return point.Position - point.GetContainingLine().Start.Position + 1;
            }
        }

        public int AbsoluteCharOffset => ToDteOffset(Point);

        /// <summary>
        /// The 1-based column on screen, with tabs expanded to the tab size of the view (4 without a view).
        /// </summary>
        public int DisplayColumn {
            get {
                SnapshotPoint point = Point;
                return GetDisplayColumn(point.GetContainingLine(), point.Position) + 1;
            }
        }

        public bool AtEndOfDocument => Point.Position == buffer.CurrentSnapshot.Length;

        public bool AtStartOfDocument => Point.Position == 0;

        public bool AtEndOfLine {
            get {
                SnapshotPoint point = Point;
                return point.Position == point.GetContainingLine().End.Position;
            }
        }

        public bool AtStartOfLine {
            get {
                SnapshotPoint point = Point;
                return point.Position == point.GetContainingLine().Start.Position;
            }
        }

        public int LineLength => Point.GetContainingLine().Length;

        #endregion

        #region Offsets and options

        /// <summary>
        /// The 1-based EnvDTE offset of a position: line breaks count as one character.
        /// </summary>
        /// <param name="point">The position.</param>
        /// <returns>The offset.</returns>
        protected static int ToDteOffset(SnapshotPoint point) {
            ITextSnapshot snapshot = point.Snapshot;
            int lineNumber = point.GetContainingLineNumber();
            int extraBreakCharacters = 0;
            for (int i = 0; i < lineNumber; i++) {
                extraBreakCharacters += Math.Max(0, snapshot.GetLineFromLineNumber(i).LineBreakLength - 1);
            }
            return point.Position - extraBreakCharacters + 1;
        }

        /// <summary>
        /// The position of a 1-based EnvDTE offset.
        /// </summary>
        /// <param name="snapshot">The snapshot.</param>
        /// <param name="offset">The offset; line breaks count as one character.</param>
        /// <returns>The position.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="offset"/> is before the start or after the end of the document.</exception>
        protected static SnapshotPoint FromDteOffset(ITextSnapshot snapshot, int offset) {
            if (offset < 1) {
                throw new ArgumentOutOfRangeException(nameof(offset));
            }
            int remaining = offset - 1;
            foreach (ITextSnapshotLine line in snapshot.Lines) {
                int lineWithBreak = line.Length + (line.LineBreakLength > 0 ? 1 : 0);
                if (remaining <= line.Length) {
                    return new SnapshotPoint(snapshot, line.Start.Position + remaining);
                }
                if (line.LineBreakLength == 0) {
                    break;
                }
                remaining -= lineWithBreak;
            }
            throw new ArgumentOutOfRangeException(nameof(offset));
        }

        /// <summary>
        /// Moves one EnvDTE character from <paramref name="point"/>, stepping over a whole \r\n at once.
        /// </summary>
        /// <param name="point">The position.</param>
        /// <param name="count">The number of characters; negative to move back. The result stays inside the document.</param>
        /// <returns>The new position.</returns>
        protected static SnapshotPoint Advance(SnapshotPoint point, int count) {
            ITextSnapshot snapshot = point.Snapshot;
            int position = point.Position;
            for (; count > 0 && position < snapshot.Length; count--) {
                ITextSnapshotLine line = snapshot.GetLineFromPosition(position);
                position = position == line.End.Position ? line.EndIncludingLineBreak.Position : position + 1;
            }
            for (; count < 0 && position > 0; count++) {
                ITextSnapshotLine line = snapshot.GetLineFromPosition(position);
                position = position == line.Start.Position ? snapshot.GetLineFromLineNumber(line.LineNumber - 1).End.Position : position - 1;
            }
            return new SnapshotPoint(snapshot, position);
        }

        protected int TabSize => GetOption(DefaultOptions.TabSizeOptionId, 4);
        protected int IndentSize => GetOption(DefaultOptions.IndentSizeOptionId, 4);
        protected bool ConvertTabsToSpaces => GetOption(DefaultOptions.ConvertTabsToSpacesOptionId, true);

        T GetOption<T>(EditorOptionKey<T> key, T fallback) {
            if (textView?.Options is not { } options) {
                return fallback;
            }
            try {
                return options.GetOptionValue(key);
            } catch (ArgumentException) {
                return fallback;
            }
        }

        /// <summary>
        /// The 0-based screen column of a position on a line, with tabs expanded.
        /// </summary>
        protected int GetDisplayColumn(ITextSnapshotLine line, int position) {
            int tabSize = Math.Max(1, TabSize);
            int column = 0;
            for (int i = line.Start.Position; i < position; i++) {
                column = line.Snapshot[i] == '\t' ? column + tabSize - column % tabSize : column + 1;
            }
            return column;
        }

        /// <summary>
        /// Converts another text point to a position in this buffer.
        /// </summary>
        /// <param name="point">A point of the same document.</param>
        /// <returns>The position.</returns>
        protected SnapshotPoint ToSnapshotPoint(TextPoint point) {
            if (point is TextPointOnVSText ours && ours.buffer == buffer) {
                return ours.Point;
            }
            return FromDteOffset(buffer.CurrentSnapshot, point.AbsoluteCharOffset);
        }

        #endregion

        #region Other members

        /// <summary>
        /// Scrolls the view so the point (and the range up to <paramref name="PointOrCount"/>) is visible.
        /// </summary>
        /// <param name="How">Where to show it.</param>
        /// <param name="PointOrCount">A TextPoint or a character count for the end of the range, or null.</param>
        /// <returns>False if there is no view.</returns>
        public bool TryToShow(vsPaneShowHow How = vsPaneShowHow.vsPaneShowCentered, object PointOrCount = null!) {
            if (textView is null || textView.IsClosed) {
                return false;
            }

            SnapshotPoint start = Point;
            SnapshotPoint end = PointOrCount switch {
                int count => Advance(start, count),
                TextPoint point => ToSnapshotPoint(point),
                _ => start,
            };
            SnapshotSpan span = start <= end ? new SnapshotSpan(start, end) : new SnapshotSpan(end, start);
            if (How == vsPaneShowHow.vsPaneShowTop) {
                textView.DisplayTextLineContainingBufferPosition(span.Start, 0, ViewRelativePosition.Top);
            } else {
                EnsureSpanVisibleOptions options = How == vsPaneShowHow.vsPaneShowCentered ? EnsureSpanVisibleOptions.AlwaysCenter : EnsureSpanVisibleOptions.None;
                textView.ViewScroller.EnsureSpanVisible(span, options);
            }
            
            return true;
        }

        public virtual EditPoint CreateEditPoint() => new EditPointOnVSText(Point, parent, textView, services);

        /// <summary>
        /// The code element at the point, from the file code model of the document's project item.
        /// </summary>
        /// <param name="Scope">The kind of element.</param>
        /// <returns>The element, or null when there is none or the document has no code model.</returns>
        public CodeElement get_CodeElement(vsCMElement Scope) {
            FileCodeModel? codeModel = parent.Parent?.ProjectItem?.FileCodeModel;
            return codeModel?.CodeElementFromPoint(this, Scope)!;
        }

        public DTE DTE => parent.DTE;

        public TextDocument Parent => parent;

        public override string ToString() => $"({Line}, {LineCharOffset})";

        #endregion
    }
}
