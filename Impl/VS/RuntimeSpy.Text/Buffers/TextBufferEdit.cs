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

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// Base class of the edit transactions of a <see cref="TextBuffer"/>. Only one is active at a time.
    /// </summary>
    abstract class TextBufferEdit : ITextBufferEdit {
        bool applied;
        bool disposed;

        protected TextBufferEdit(BaseBuffer buffer, TextSnapshot snapshot) {
            Buffer = buffer;
            BaseSnapshot = snapshot;
        }

        public ITextSnapshot Snapshot => BaseSnapshot;

        public bool Canceled { get; private set; }

        protected BaseBuffer Buffer { get; }

        protected TextSnapshot BaseSnapshot { get; }

        /// <summary>
        /// Gets whether the edit was neither applied nor canceled yet.
        /// </summary>
        internal bool IsActive => !applied && !Canceled && !disposed;

        public ITextSnapshot Apply() {
            CheckActive();
            applied = true;
            return ApplyCore();
        }

        public void Cancel() {
            CheckActive();
            MarkCanceled();
        }

        public void Dispose() {
            if (IsActive) {
                MarkCanceled();
            }
            disposed = true;
        }

        /// <summary>
        /// Marks the edit canceled and lets the buffer start another one, as when a Changing handler cancels it.
        /// </summary>
        internal void MarkCanceled() {
            Canceled = true;
            Buffer.EndEdit(this);
        }

        /// <summary>
        /// Commits the edit. The edit is marked applied before this runs.
        /// </summary>
        /// <returns>The current snapshot after the edit.</returns>
        protected abstract ITextSnapshot ApplyCore();

        /// <summary>
        /// Throws unless the edit can still be used.
        /// </summary>
        /// <exception cref="InvalidOperationException">The edit was applied, canceled or disposed.</exception>
        protected void CheckActive() {
            if (!IsActive) {
                throw new InvalidOperationException("The edit was already applied, canceled or disposed.");
            }
        }
    }
}
