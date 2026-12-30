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

using System;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// What a copied piece of text was cut from: a whole line, a box, or a stream of text.
    /// </summary>
    public enum EditorClipboardKind {
        /// <summary>
        /// A stream of text.
        /// </summary>
        Stream,

        /// <summary>
        /// Whole lines, copied with no selection: pasted above the caret's line.
        /// </summary>
        Line,

        /// <summary>
        /// The lines of a box selection: pasted as a box.
        /// </summary>
        Box,
    }

    /// <summary>
    /// The clipboard that editor operations cut, copy and paste with.
    /// </summary>
    /// <remarks>
    /// The clipboard must answer right away, so a host whose system clipboard is asynchronous, like a
    /// browser's, keeps a copy here and brings it up to date when it can.
    /// </remarks>
    public interface IEditorClipboard {
        /// <summary>
        /// Gets the text on the clipboard, or <see langword="null"/> when there is none.
        /// </summary>
        string? Text { get; }

        /// <summary>
        /// Gets what the text on the clipboard was cut from.
        /// </summary>
        EditorClipboardKind Kind { get; }

        /// <summary>
        /// Puts text on the clipboard.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="kind">What it was cut from.</param>
        void SetText(string text, EditorClipboardKind kind);
    }

    /// <summary>
    /// A clipboard that keeps its text in memory: the one editor operations use when the host exports none.
    /// </summary>
    public sealed class InMemoryEditorClipboard : IEditorClipboard {
        /// <summary>
        /// Gets the clipboard shared by the views of a host that exports none.
        /// </summary>
        public static InMemoryEditorClipboard Shared { get; } = new();

        /// <summary>
        /// Raised after text is put on the clipboard.
        /// </summary>
        public event EventHandler? Changed;

        /// <inheritdoc/>
        public string? Text { get; private set; }

        /// <inheritdoc/>
        public EditorClipboardKind Kind { get; private set; }

        /// <inheritdoc/>
        public void SetText(string text, EditorClipboardKind kind) {
            Text = text ?? throw new ArgumentNullException(nameof(text));
            Kind = kind;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
