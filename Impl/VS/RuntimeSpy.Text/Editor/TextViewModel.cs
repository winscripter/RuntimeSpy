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
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Projection;
using Microsoft.VisualStudio.Utilities;
using System;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// The buffers a text view works with: the data buffer of its model, the edit buffer that its caret,
    /// selection and edits are in, and the visual buffer that it shows.
    /// </summary>
    /// <remarks>
    /// With outlining, the visual buffer is an elision buffer over the edit buffer, which hides collapsed
    /// regions; otherwise it is the edit buffer itself.
    /// </remarks>
    public sealed class TextViewModel : ITextViewModel {
        /// <summary>
        /// Creates a model.
        /// </summary>
        /// <param name="dataModel">The data model.</param>
        /// <param name="editBuffer">The buffer that is edited: the data buffer or a projection of it.</param>
        /// <param name="visualBuffer">The buffer that is shown: the edit buffer, or an elision buffer over it.</param>
        public TextViewModel(ITextDataModel dataModel, ITextBuffer editBuffer, ITextBuffer visualBuffer) {
            DataModel = dataModel ?? throw new ArgumentNullException(nameof(dataModel));
            EditBuffer = editBuffer ?? throw new ArgumentNullException(nameof(editBuffer));
            VisualBuffer = visualBuffer ?? throw new ArgumentNullException(nameof(visualBuffer));
            Requires.Argument(
                ReferenceEquals(visualBuffer, editBuffer) || (visualBuffer is IElisionBuffer elision && ReferenceEquals(elision.SourceBuffer, editBuffer)),
                nameof(visualBuffer),
                "The visual buffer must be the edit buffer or an elision buffer over it.");
        }

        /// <summary>
        /// Gets the properties of the model.
        /// </summary>
        public PropertyCollection Properties { get; } = new();

        /// <summary>
        /// Gets the data model.
        /// </summary>
        public ITextDataModel DataModel { get; }

        /// <summary>
        /// Gets the data buffer of the data model.
        /// </summary>
        public ITextBuffer DataBuffer => DataModel.DataBuffer;

        /// <summary>
        /// Gets the buffer that is edited.
        /// </summary>
        public ITextBuffer EditBuffer { get; }

        /// <summary>
        /// Gets the buffer that is shown.
        /// </summary>
        public ITextBuffer VisualBuffer { get; }

        /// <summary>
        /// Maps a point of the edit buffer to the visual buffer; a hidden point maps to the nearest shown one.
        /// </summary>
        /// <param name="editBufferPoint">A point of the edit buffer.</param>
        /// <returns>The point in the current snapshot of the visual buffer.</returns>
        public SnapshotPoint GetNearestPointInVisualBuffer(SnapshotPoint editBufferPoint) {
            CheckEditPoint(editBufferPoint);
            if (VisualBuffer is IElisionBuffer elision) {
                IElisionSnapshot visual = elision.CurrentSnapshot;
                return visual.MapFromSourceSnapshotToNearest(editBufferPoint.TranslateTo(visual.SourceSnapshot, PointTrackingMode.Positive));
            }
            return editBufferPoint.TranslateTo(VisualBuffer.CurrentSnapshot, PointTrackingMode.Positive);
        }

        /// <summary>
        /// Maps a point of the edit buffer to a snapshot of the visual buffer; a hidden point maps to the nearest shown one.
        /// </summary>
        /// <param name="editBufferPoint">A point of the edit buffer.</param>
        /// <param name="targetVisualSnapshot">A snapshot of the visual buffer.</param>
        /// <param name="trackingMode">How to track the point to that snapshot.</param>
        /// <returns>The point in <paramref name="targetVisualSnapshot"/>.</returns>
        public SnapshotPoint GetNearestPointInVisualSnapshot(SnapshotPoint editBufferPoint, ITextSnapshot targetVisualSnapshot, PointTrackingMode trackingMode) {
            Requires.NotNull(targetVisualSnapshot, nameof(targetVisualSnapshot));
            return GetNearestPointInVisualBuffer(editBufferPoint).TranslateTo(targetVisualSnapshot, trackingMode);
        }

        /// <summary>
        /// Determines whether a point of the edit buffer is shown.
        /// </summary>
        /// <param name="editBufferPoint">A point of the edit buffer.</param>
        /// <param name="affinity">Which side to look at on the edge of hidden text.</param>
        /// <returns>Whether the point is in the visual buffer.</returns>
        public bool IsPointInVisualBuffer(SnapshotPoint editBufferPoint, PositionAffinity affinity) {
            CheckEditPoint(editBufferPoint);
            if (VisualBuffer is IElisionBuffer elision) {
                IElisionSnapshot visual = elision.CurrentSnapshot;
                return visual.MapFromSourceSnapshot(editBufferPoint.TranslateTo(visual.SourceSnapshot, PointTrackingMode.Positive), affinity).HasValue;
            }
            return true;
        }

        /// <summary>
        /// Maps a point of the visual buffer to the edit buffer.
        /// </summary>
        /// <param name="visualPoint">A point of the visual buffer.</param>
        /// <param name="affinity">Which side to map to on the edge of hidden text.</param>
        /// <returns>The point in the edit buffer snapshot the visual snapshot shows.</returns>
        public SnapshotPoint MapToEditBuffer(SnapshotPoint visualPoint, PositionAffinity affinity) {
            if (visualPoint.Snapshot is IElisionSnapshot visual) {
                return visual.SpanCount == 0 ? new SnapshotPoint(visual.SourceSnapshot, 0) : visual.MapToSourceSnapshot(visualPoint.Position, affinity);
            }
            return visualPoint;
        }

        /// <summary>
        /// Releases the model. The buffers stay as they are.
        /// </summary>
        public void Dispose() {
        }

        void CheckEditPoint(SnapshotPoint point) {
            Requires.Argument(point.Snapshot != null && ReferenceEquals(point.Snapshot.TextBuffer, EditBuffer), nameof(point), "The point is not in the edit buffer.");
        }
    }
}
