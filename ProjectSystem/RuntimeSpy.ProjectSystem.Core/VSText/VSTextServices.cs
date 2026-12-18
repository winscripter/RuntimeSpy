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
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.VSText {
    /// <summary>
    /// <para>
    ///   The IDE's text clipboard. It is synchronous, so EnvDTE calls such as EditPoint.Copy can use it; the
    ///   host may mirror it to the browser clipboard in the background (the browser one is asynchronous and
    ///   needs permission).
    /// </para>
    /// </summary>
    public interface ITextClipboard {
        /// <summary>
        /// The text on the clipboard, or null when it holds no text.
        /// </summary>
        /// <returns>The text, or null.</returns>
        string? GetText();

        /// <summary>
        /// Puts text on the clipboard.
        /// </summary>
        /// <param name="text">The text.</param>
        void SetText(string text);
    }

    /// <summary>
    /// Optional services text points and edit points use. Each one that is missing turns off only the edit
    /// point members that need it.
    /// </summary>
    public sealed class VSTextServices {
        /// <summary>
        /// No services.
        /// </summary>
        public static VSTextServices None { get; } = new();

        /// <summary>
        /// The clipboard, for Copy, Cut and Paste.
        /// </summary>
        public ITextClipboard? Clipboard { get; init; }

        /// <summary>
        /// The file system, for InsertFromFile.
        /// </summary>
        public IFileSystem? FileSystem { get; init; }

        /// <summary>
        /// The smart indentation of the language, for SmartFormat and the Autoformat option of ReplaceText.
        /// Without it, SmartFormat leaves the text alone, as Visual Studio does for plain text.
        /// </summary>
        public ISmartIndentationService? SmartIndentation { get; init; }
    }

    /// <summary>
    /// A range of text, as returned in the Tags of EditPoint.FindPattern.
    /// </summary>
    sealed class TextRangeOnVSText : TextRange {
        public TextRangeOnVSText(TextRanges collection, EditPoint startPoint, EditPoint endPoint) {
            Collection = collection;
            StartPoint = startPoint;
            EndPoint = endPoint;
        }

        public DTE DTE => Collection.DTE;
        public TextRanges Collection { get; }
        public EditPoint StartPoint { get; }
        public EditPoint EndPoint { get; }
    }

    /// <summary>
    /// A list of text ranges.
    /// </summary>
    sealed class TextRangesOnVSText : TextRanges {
        readonly List<TextRange> ranges = new();

        public TextRangesOnVSText(TextDocument parent) => Parent = parent;

        internal void Add(TextRange range) => ranges.Add(range);

        /// <summary>
        /// Gets a range by its 1-based index.
        /// </summary>
        /// <param name="index">The 1-based index.</param>
        /// <returns>The range.</returns>
        /// <exception cref="ArgumentException"><paramref name="index"/> is not a valid index.</exception>
        public TextRange Item(object index) {
            if (index is int i && i >= 1 && i <= ranges.Count) {
                return ranges[i - 1];
            }
            throw new ArgumentException($"There is no text range {index}", nameof(index));
        }

        public IEnumerator GetEnumerator() => ranges.GetEnumerator();
        public DTE DTE => Parent.DTE;
        public TextDocument Parent { get; }
        public int Count => ranges.Count;
    }

    /// <summary>
    /// The unnamed bookmarks of a text buffer (EditPoint.SetBookmark and friends). They are kept in the
    /// buffer's properties, so every edit point of the buffer sees the same ones, and they follow edits.
    /// </summary>
    sealed class EditPointBookmarks {
        readonly List<ITrackingPoint> lines = new();

        public static EditPointBookmarks Of(ITextBuffer buffer) => buffer.Properties.GetOrCreateSingletonProperty(() => new EditPointBookmarks());

        /// <summary>
        /// The bookmarked line numbers (0-based) in <paramref name="snapshot"/>, sorted and without duplicates.
        /// </summary>
        public IReadOnlyList<int> LineNumbers(ITextSnapshot snapshot) {
            return lines.Select(x => x.GetPoint(snapshot).GetContainingLineNumber()).Distinct().OrderBy(x => x).ToList();
        }

        public void Set(SnapshotPoint lineStart) {
            if (!LineNumbers(lineStart.Snapshot).Contains(lineStart.GetContainingLineNumber())) {
                lines.Add(lineStart.Snapshot.CreateTrackingPoint(lineStart.GetContainingLine().Start.Position, PointTrackingMode.Negative));
            }
        }

        public void Clear(SnapshotPoint point) {
            int line = point.GetContainingLineNumber();
            lines.RemoveAll(x => x.GetPoint(point.Snapshot).GetContainingLineNumber() == line);
        }
    }
}
