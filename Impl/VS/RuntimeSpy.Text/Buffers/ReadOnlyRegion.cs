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

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// A span of a buffer that edits may not change.
    /// </summary>
    sealed class ReadOnlyRegion : IReadOnlyRegion {
        public ReadOnlyRegion(BaseBuffer buffer, ITrackingSpan span, EdgeInsertionMode edgeInsertionMode, DynamicReadOnlyRegionQuery? queryCallback) {
            Buffer = buffer;
            Span = span;
            EdgeInsertionMode = edgeInsertionMode;
            QueryCallback = queryCallback;
        }

        public BaseBuffer Buffer { get; }

        public EdgeInsertionMode EdgeInsertionMode { get; }

        public ITrackingSpan Span { get; }

        public DynamicReadOnlyRegionQuery? QueryCallback { get; }

        /// <summary>
        /// Determines whether the region is in effect.
        /// </summary>
        /// <param name="isEdit">Whether an edit is being attempted, rather than a query.</param>
        /// <returns>Whether the region is in effect.</returns>
        public bool IsInEffect(bool isEdit) => QueryCallback == null || QueryCallback(isEdit);

        public override string ToString() => "ReadOnly " + Span.ToString() + " " + EdgeInsertionMode.ToString();
    }
}
