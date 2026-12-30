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
using RuntimeSpy.Text.Differencing;
using RuntimeSpy.Text.Storage;
using System;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// A set of text changes applied to a buffer at once, as one new version.
    /// </summary>
    /// <remarks>
    /// Every position refers to <see cref="TextBufferEdit.Snapshot"/>, the snapshot when the edit
    /// was created, no matter which changes were made before in the same edit.
    /// </remarks>
    sealed class TextEdit : TextBufferEdit, ITextEdit {
        readonly List<PendingChange> pending = new();
        readonly EditOptions options;
        readonly int? reiteratedVersionNumber;
        readonly object? editTag;

        public TextEdit(BaseBuffer buffer, TextSnapshot snapshot, EditOptions options, int? reiteratedVersionNumber, object? editTag)
            : base(buffer, snapshot) {
            this.options = options;
            this.reiteratedVersionNumber = reiteratedVersionNumber;
            this.editTag = editTag;
        }

        public bool HasEffectiveChanges => pending.Count > 0;

        public bool HasFailedChanges { get; private set; }

        public bool Insert(int position, string text) {
            CheckActive();
            Requires.NotNull(text, nameof(text));
            CheckPosition(position);
            if (Buffer.IsReadOnlyInsertion(position, isEdit: true)) {
                HasFailedChanges = true;
                return false;
            }
            Add(position, 0, text);
            return true;
        }

        public bool Insert(int position, char[] characterBuffer, int startIndex, int length) {
            Requires.NotNull(characterBuffer, nameof(characterBuffer));
            if (startIndex < 0 || length < 0 || startIndex > (characterBuffer.Length - length)) {
                throw new ArgumentOutOfRangeException(nameof(startIndex));
            }
            return Insert(position, new string(characterBuffer, startIndex, length));
        }

        public bool Delete(Span deleteSpan) {
            CheckActive();
            CheckSpan(deleteSpan);
            if (deleteSpan.IsEmpty) {
                return true;
            }
            if (Buffer.IsReadOnlyModification(deleteSpan, isEdit: true)) {
                HasFailedChanges = true;
                return false;
            }
            Add(deleteSpan.Start, deleteSpan.Length, string.Empty);
            return true;
        }

        public bool Delete(int startPosition, int charsToDelete) => Delete(new Span(startPosition, charsToDelete));

        public bool Replace(Span replaceSpan, string replaceWith) {
            CheckActive();
            Requires.NotNull(replaceWith, nameof(replaceWith));
            CheckSpan(replaceSpan);
            if (Buffer.IsReadOnlyReplacement(replaceSpan, replaceWith.Length > 0, isEdit: true)) {
                HasFailedChanges = true;
                return false;
            }
            Add(replaceSpan.Start, replaceSpan.Length, replaceWith);
            return true;
        }

        public bool Replace(int startPosition, int charsToReplace, string replaceWith) {
            return Replace(new Span(startPosition, charsToReplace), replaceWith);
        }

        protected override ITextSnapshot ApplyCore() {
            NormalizedTextChangeCollection changes = NormalizedTextChangeCollection.Create(BaseSnapshot.Rope, pending);
            if (changes.Count > 0 && options.ComputeMinimalChange) {
                changes = MinimalChange.Minimize(BaseSnapshot.Rope, changes, options.DifferenceOptions);
            }
            return Buffer.ApplyEdit(this, changes, options, reiteratedVersionNumber, editTag);
        }

        void Add(int position, int length, string text) {
            if (length == 0 && text.Length == 0) {
                return;
            }
            pending.Add(new PendingChange(position, length, TextRope.Create(text), pending.Count));
        }

        void CheckPosition(int position) {
            if (position < 0 || position > BaseSnapshot.Length) {
                throw new ArgumentOutOfRangeException(nameof(position));
            }
        }

        void CheckSpan(Span span) {
            if (span.End > BaseSnapshot.Length) {
                throw new ArgumentOutOfRangeException(nameof(span));
            }
        }
    }
}
