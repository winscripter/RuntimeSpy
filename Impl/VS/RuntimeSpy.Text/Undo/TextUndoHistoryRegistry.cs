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
using Microsoft.VisualStudio.Text.Operations;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace RuntimeSpy.Text.Undo {
    /// <summary>
    /// Ties undo histories to the objects they belong to, such as text buffers.
    /// </summary>
    /// <remarks>
    /// The registry does not keep the objects alive: a history goes away with the last of its objects.
    /// </remarks>
    [Export(typeof(ITextUndoHistoryRegistry))]
    public sealed class TextUndoHistoryRegistry : ITextUndoHistoryRegistry {
        readonly ConditionalWeakTable<object, ITextUndoHistory> histories = new();

        /// <summary>
        /// Gets the history of an object, creating it first if needed.
        /// </summary>
        /// <param name="context">The object, such as a text buffer.</param>
        /// <returns>The history.</returns>
        public ITextUndoHistory RegisterHistory(object context) {
            Requires.NotNull(context, nameof(context));
            return histories.GetValue(context, _ => new TextUndoHistory());
        }

        /// <summary>
        /// Gets the history of an object.
        /// </summary>
        /// <param name="context">The object.</param>
        /// <returns>The history.</returns>
        /// <exception cref="KeyNotFoundException">The object has no history.</exception>
        public ITextUndoHistory GetHistory(object context) {
            return TryGetHistory(context, out ITextUndoHistory? history) ? history : throw new KeyNotFoundException("The object has no undo history.");
        }

        /// <summary>
        /// Gets the history of an object, if it has one.
        /// </summary>
        /// <param name="context">The object.</param>
        /// <param name="history">Set to the history.</param>
        /// <returns>Whether the object has a history.</returns>
        public bool TryGetHistory(object context, [NotNullWhen(true)] out ITextUndoHistory? history) {
            Requires.NotNull(context, nameof(context));
            return histories.TryGetValue(context, out history);
        }

        /// <summary>
        /// Ties an existing history to another object, so that both share it.
        /// </summary>
        /// <param name="context">The object.</param>
        /// <param name="history">The history.</param>
        /// <exception cref="InvalidOperationException">The object already has a history.</exception>
        public void AttachHistory(object context, ITextUndoHistory history) {
            Requires.NotNull(context, nameof(context));
            Requires.NotNull(history, nameof(history));
            if (!histories.TryAdd(context, history)) {
                throw new InvalidOperationException("The object already has an undo history.");
            }
        }

        /// <summary>
        /// Unties a history from every object it belongs to.
        /// </summary>
        /// <param name="history">The history.</param>
        public void RemoveHistory(ITextUndoHistory history) {
            Requires.NotNull(history, nameof(history));
            List<object> owners = new();
            foreach (KeyValuePair<object, ITextUndoHistory> entry in histories) {
                if (ReferenceEquals(entry.Value, history)) {
                    owners.Add(entry.Key);
                }
            }
            foreach (object owner in owners) {
                histories.Remove(owner);
            }
        }
    }
}
