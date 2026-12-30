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
using Microsoft.VisualStudio.Text.Differencing;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Projection;
using RuntimeSpy.Text.Buffers;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;

namespace RuntimeSpy.Text.DifferenceBuffers {
    /// <summary>
    /// Creates difference buffers.
    /// </summary>
    [Export(typeof(IDifferenceBufferFactoryService))]
    [Export(typeof(IDifferenceBufferFactoryService2))]
    [Export(typeof(IDifferenceBufferFactoryService3))]
    public sealed class DifferenceBufferFactoryService : IDifferenceBufferFactoryService2, IDifferenceBufferFactoryService3 {
        readonly ITextBufferFactoryService textBufferFactory;

        /// <summary>
        /// Creates the factory.
        /// </summary>
        /// <param name="projectionFactory">Creates the inline buffers and the read-only projections.</param>
        /// <param name="differencingSelector">Picks the differencing service of the right buffer's content type.</param>
        /// <param name="optionsFactory">Gives the options of the difference buffers.</param>
        /// <param name="textBufferFactory">Creates the empty buffer of an empty left side.</param>
        [ImportingConstructor]
        public DifferenceBufferFactoryService(
            IProjectionBufferFactoryService projectionFactory,
            ITextDifferencingSelectorService differencingSelector,
            IEditorOptionsFactoryService optionsFactory,
            ITextBufferFactoryService textBufferFactory) {
            ProjectionFactory = projectionFactory ?? throw new ArgumentNullException(nameof(projectionFactory));
            DifferencingSelector = differencingSelector ?? throw new ArgumentNullException(nameof(differencingSelector));
            OptionsFactory = optionsFactory ?? throw new ArgumentNullException(nameof(optionsFactory));
            this.textBufferFactory = textBufferFactory ?? throw new ArgumentNullException(nameof(textBufferFactory));
        }

        internal IProjectionBufferFactoryService ProjectionFactory { get; }

        internal ITextDifferencingSelectorService DifferencingSelector { get; }

        internal IEditorOptionsFactoryService OptionsFactory { get; }

        /// <summary>
        /// Creates a difference buffer comparing lines and words, with a read-only left side and an editable right side.
        /// </summary>
        /// <param name="leftBaseBuffer">The left (old) buffer.</param>
        /// <param name="rightBaseBuffer">The right (new) buffer.</param>
        /// <returns>The difference buffer.</returns>
        public IDifferenceBuffer CreateDifferenceBuffer(ITextBuffer leftBaseBuffer, ITextBuffer rightBaseBuffer) {
            return CreateDifferenceBuffer(leftBaseBuffer, rightBaseBuffer, new StringDifferenceOptions(StringDifferenceTypes.Line | StringDifferenceTypes.Word, 0, false), false, true, false);
        }

        /// <summary>
        /// Creates a difference buffer.
        /// </summary>
        /// <param name="leftBaseBuffer">The left (old) buffer; may be <see langword="null"/> when it is wrapped.</param>
        /// <param name="rightBaseBuffer">The right (new) buffer.</param>
        /// <param name="options">How to compare.</param>
        /// <param name="disableEditing">Whether the right and inline buffers may not be edited.</param>
        /// <param name="wrapLeftBuffer">Whether to show the left buffer through a read-only projection.</param>
        /// <param name="wrapRightBuffer">Whether to show the right buffer through a read-only projection, when editing is disabled.</param>
        /// <returns>The difference buffer.</returns>
        public IDifferenceBuffer CreateDifferenceBuffer(ITextBuffer? leftBaseBuffer, ITextBuffer rightBaseBuffer, StringDifferenceOptions options, bool disableEditing, bool wrapLeftBuffer, bool wrapRightBuffer) {
            return CreateDifferenceBuffer(leftBaseBuffer, rightBaseBuffer, options, disableEditing, wrapLeftBuffer, wrapRightBuffer, true);
        }

        /// <summary>
        /// Creates a difference buffer.
        /// </summary>
        /// <param name="leftBaseBuffer">The left (old) buffer; may be <see langword="null"/> when it is wrapped or not fixed.</param>
        /// <param name="rightBaseBuffer">The right (new) buffer.</param>
        /// <param name="options">How to compare.</param>
        /// <param name="disableEditing">Whether the right and inline buffers may not be edited.</param>
        /// <param name="wrapLeftBuffer">Whether to show the left buffer through a read-only projection.</param>
        /// <param name="wrapRightBuffer">Whether to show the right buffer through a read-only projection, when editing is disabled.</param>
        /// <param name="fixedBaseLeftBuffer">Whether the left side always shows the same buffer; see <see cref="DifferenceBuffer.InnerLeftDataModel"/>.</param>
        /// <returns>The difference buffer.</returns>
        public IDifferenceBuffer2 CreateDifferenceBuffer(ITextBuffer? leftBaseBuffer, ITextBuffer rightBaseBuffer, StringDifferenceOptions options, bool disableEditing, bool wrapLeftBuffer, bool wrapRightBuffer, bool fixedBaseLeftBuffer) {
            Requires.NotNull(rightBaseBuffer, nameof(rightBaseBuffer));
            return CreateDifferenceBuffer(leftBaseBuffer == null ? null : new TextDataModel(leftBaseBuffer), new TextDataModel(rightBaseBuffer), options, disableEditing, wrapLeftBuffer, wrapRightBuffer, fixedBaseLeftBuffer);
        }

        /// <summary>
        /// Creates a difference buffer from data models.
        /// </summary>
        /// <param name="innerLeftDataModel">The left (old) side; may be <see langword="null"/> when it is wrapped or not fixed.</param>
        /// <param name="rightDataModel">The right (new) side.</param>
        /// <param name="options">How to compare.</param>
        /// <param name="disableEditing">Whether the right and inline buffers may not be edited.</param>
        /// <param name="wrapLeftBuffer">Whether to show the left buffer through a read-only projection.</param>
        /// <param name="wrapRightBuffer">Whether to show the right buffer through a read-only projection, when editing is disabled.</param>
        /// <param name="fixedBaseLeftBuffer">Whether the left side always shows the same buffer.</param>
        /// <returns>The difference buffer.</returns>
        /// <exception cref="ArgumentException">The left side is missing although it is neither wrapped nor changeable.</exception>
        public IDifferenceBuffer2 CreateDifferenceBuffer(
            ITextDataModel? innerLeftDataModel,
            ITextDataModel rightDataModel,
            StringDifferenceOptions options,
            bool disableEditing,
            bool wrapLeftBuffer,
            bool wrapRightBuffer,
            bool fixedBaseLeftBuffer) {
            Requires.NotNull(rightDataModel, nameof(rightDataModel));
            if (innerLeftDataModel == null && !wrapLeftBuffer && fixedBaseLeftBuffer) {
                throw new ArgumentException("Without a left buffer, the left side must be wrapped or changeable.", nameof(innerLeftDataModel));
            }
            return new DifferenceBuffer(this, innerLeftDataModel, rightDataModel, options, disableEditing, wrapLeftBuffer, wrapRightBuffer, fixedBaseLeftBuffer, null, null, null);
        }

        /// <summary>
        /// Creates a difference buffer that compares given edit buffers, for a viewer that shows only parts of the data models.
        /// </summary>
        /// <param name="innerLeftDataModel">The left (old) side, or <see langword="null"/>.</param>
        /// <param name="rightDataModel">The right (new) side.</param>
        /// <param name="options">How to compare.</param>
        /// <param name="disableEditing">Whether the right and inline buffers may not be edited. The caller makes <paramref name="rightEditBuffer"/> read-only.</param>
        /// <param name="leftEditBuffer">The buffer the viewer shows on the left, which is compared.</param>
        /// <param name="updateLeftProjection">Updates <paramref name="leftEditBuffer"/> when the left data model changes.</param>
        /// <param name="rightEditBuffer">The buffer the viewer shows on the right, which is compared.</param>
        /// <param name="fixedBaseLeftBuffer">Whether the left side always shows the same buffer.</param>
        /// <returns>The difference buffer.</returns>
        public IDifferenceBuffer2 CreateDifferenceBuffer(
            ITextDataModel? innerLeftDataModel,
            ITextDataModel rightDataModel,
            StringDifferenceOptions options,
            bool disableEditing,
            IProjectionBuffer leftEditBuffer,
            Action<IProjectionBuffer, IDifferenceBuffer2, ITextDataModel>? updateLeftProjection,
            IProjectionBuffer rightEditBuffer,
            bool fixedBaseLeftBuffer) {
            Requires.NotNull(rightDataModel, nameof(rightDataModel));
            Requires.NotNull(leftEditBuffer, nameof(leftEditBuffer));
            Requires.NotNull(rightEditBuffer, nameof(rightEditBuffer));
            return new DifferenceBuffer(this, innerLeftDataModel, rightDataModel, options, disableEditing, false, false, fixedBaseLeftBuffer, leftEditBuffer, updateLeftProjection, rightEditBuffer);
        }

        /// <summary>
        /// Gets the difference buffer a projection buffer belongs to: its inline buffer, or one of its read-only projections.
        /// </summary>
        /// <param name="projectionBuffer">The projection buffer.</param>
        /// <returns>The difference buffer, or <see langword="null"/>.</returns>
        public IDifferenceBuffer? TryGetDifferenceBuffer(IProjectionBufferBase projectionBuffer) {
            Requires.NotNull(projectionBuffer, nameof(projectionBuffer));
            return projectionBuffer.Properties.TryGetProperty(typeof(IDifferenceBuffer), out IDifferenceBuffer buffer) ? buffer : null;
        }

        /// <summary>
        /// Creates a read-only projection of a whole buffer, or an empty read-only buffer.
        /// </summary>
        internal IProjectionBuffer WrapReadOnly(ITextBuffer? buffer) {
            List<object> spans = new();
            if (buffer != null) {
                spans.Add(buffer.CurrentSnapshot.CreateTrackingSpan(0, buffer.CurrentSnapshot.Length, SpanTrackingMode.EdgeInclusive));
            } else {
                spans.Add(textBufferFactory.CreateTextBuffer().CurrentSnapshot.CreateTrackingSpan(0, 0, SpanTrackingMode.EdgeInclusive));
            }
            IProjectionBuffer projection = ProjectionFactory.CreateProjectionBuffer(null, spans, ProjectionBufferOptions.None, buffer?.ContentType ?? ProjectionFactory.ProjectionContentType);
            using (IReadOnlyRegionEdit edit = projection.CreateReadOnlyRegionEdit()) {
                edit.CreateReadOnlyRegion(new Span(0, projection.CurrentSnapshot.Length), SpanTrackingMode.EdgeInclusive, EdgeInsertionMode.Deny);
                edit.Apply();
            }
            return projection;
        }
    }
}
