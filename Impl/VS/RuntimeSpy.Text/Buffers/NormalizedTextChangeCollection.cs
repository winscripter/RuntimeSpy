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
using RuntimeSpy.Text.Storage;
using System;
using System.Collections;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// The changes between two versions: sorted by position, and never overlapping or touching.
    /// </summary>
    /// <remarks>
    /// The collection is read-only; the <see cref="IList{T}"/> methods that would modify it throw
    /// <see cref="NotSupportedException"/>.
    /// </remarks>
    public sealed class NormalizedTextChangeCollection : INormalizedTextChangeCollection, IReadOnlyList<ITextChange> {
        /// <summary>
        /// The collection without changes, used by versions that only change the content type.
        /// </summary>
        public static readonly NormalizedTextChangeCollection Empty = new(Array.Empty<TextChange>());

        readonly TextChange[] changes;

        NormalizedTextChangeCollection(TextChange[] changes) {
            this.changes = changes;
            foreach (TextChange change in changes) {
                if (change.LineCountDelta != 0) {
                    IncludesLineChanges = true;
                    break;
                }
            }
        }

        /// <summary>
        /// Gets whether a change adds or removes lines.
        /// </summary>
        public bool IncludesLineChanges { get; }

        /// <summary>
        /// Gets the number of changes.
        /// </summary>
        public int Count => changes.Length;

        /// <summary>
        /// Gets whether the collection is read-only, which it always is.
        /// </summary>
        public bool IsReadOnly => true;

        /// <summary>
        /// Gets a change.
        /// </summary>
        /// <param name="index">The index of the change.</param>
        /// <returns>The change.</returns>
        /// <exception cref="NotSupportedException">The setter is used.</exception>
        public ITextChange this[int index] {
            get => changes[index];
            set => throw new NotSupportedException();
        }

        /// <summary>
        /// Normalizes the changes of an edit.
        /// </summary>
        /// <param name="oldText">The text the changes apply to.</param>
        /// <param name="pending">The changes, in the order they were made. Positions refer to <paramref name="oldText"/>.</param>
        /// <returns>The normalized changes.</returns>
        /// <remarks>
        /// Changes that overlap or touch are merged into one; their new texts are joined in the
        /// order the changes were made, so that several insertions at one position keep their order.
        /// Changes that neither remove nor insert text are dropped.
        /// </remarks>
        internal static NormalizedTextChangeCollection Create(TextRope oldText, IReadOnlyList<PendingChange> pending) {
            if (pending.Count == 0) {
                return Empty;
            }
            PendingChange[] sorted = new PendingChange[pending.Count];
            for (int i = 0; i < sorted.Length; i++) {
                sorted[i] = pending[i];
            }
            // Ties keep the order the changes were made in.
            Array.Sort(sorted, static (a, b) => a.Position != b.Position ? a.Position.CompareTo(b.Position) : a.Sequence.CompareTo(b.Sequence));

            List<TextChange> result = new(sorted.Length);
            int delta = 0;
            int start = sorted[0].Position;
            int end = sorted[0].End;
            TextRope text = sorted[0].Text;
            for (int i = 1; i <= sorted.Length; i++) {
                if (i < sorted.Length && sorted[i].Position <= end) {
                    end = Math.Max(end, sorted[i].End);
                    text = TextRope.Concat(text, sorted[i].Text);
                    continue;
                }
                if (end > start || text.Length > 0) {
                    TextRope removed = oldText.Substring(start, end - start);
                    result.Add(new TextChange(start, removed, start + delta, text));
                    delta += text.Length - (end - start);
                }
                if (i < sorted.Length) {
                    start = sorted[i].Position;
                    end = sorted[i].End;
                    text = sorted[i].Text;
                }
            }
            return result.Count == 0 ? Empty : new NormalizedTextChangeCollection(result.ToArray());
        }

        /// <summary>
        /// Applies the changes to a text.
        /// </summary>
        /// <param name="oldText">The text the changes were made on.</param>
        /// <returns>The changed text.</returns>
        internal TextRope Apply(TextRope oldText) {
            TextRope result = TextRope.Empty;
            int copied = 0;
            foreach (TextChange change in changes) {
                result = TextRope.Concat(result, oldText.Substring(copied, change.OldPosition - copied));
                result = TextRope.Concat(result, change.NewRope);
                copied = change.OldEnd;
            }
            return TextRope.Concat(result, oldText.Substring(copied, oldText.Length - copied));
        }

        /// <summary>
        /// Finds a change.
        /// </summary>
        /// <param name="item">The change.</param>
        /// <returns>Its index, or -1.</returns>
        public int IndexOf(ITextChange item) => Array.IndexOf(changes, item);

        /// <summary>
        /// Determines whether the collection holds a change.
        /// </summary>
        /// <param name="item">The change.</param>
        /// <returns>Whether it is in the collection.</returns>
        public bool Contains(ITextChange item) => IndexOf(item) >= 0;

        /// <summary>
        /// Copies the changes to an array.
        /// </summary>
        /// <param name="array">The array.</param>
        /// <param name="arrayIndex">Where to start in <paramref name="array"/>.</param>
        public void CopyTo(ITextChange[] array, int arrayIndex) => Array.Copy(changes, 0, array, arrayIndex, changes.Length);

        /// <summary>
        /// Enumerates the changes in order.
        /// </summary>
        /// <returns>The enumerator.</returns>
        public IEnumerator<ITextChange> GetEnumerator() => ((IEnumerable<ITextChange>)changes).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => changes.GetEnumerator();

        void IList<ITextChange>.Insert(int index, ITextChange item) => throw new NotSupportedException();

        void IList<ITextChange>.RemoveAt(int index) => throw new NotSupportedException();

        void ICollection<ITextChange>.Add(ITextChange item) => throw new NotSupportedException();

        void ICollection<ITextChange>.Clear() => throw new NotSupportedException();

        bool ICollection<ITextChange>.Remove(ITextChange item) => throw new NotSupportedException();
    }

    /// <summary>
    /// A change as made through an edit, before normalization.
    /// </summary>
    readonly struct PendingChange {
        public PendingChange(int position, int length, TextRope text, int sequence) {
            Position = position;
            Length = length;
            Text = text;
            Sequence = sequence;
        }

        public int Position { get; }

        public int Length { get; }

        public int End => Position + Length;

        public TextRope Text { get; }

        public int Sequence { get; }
    }
}
