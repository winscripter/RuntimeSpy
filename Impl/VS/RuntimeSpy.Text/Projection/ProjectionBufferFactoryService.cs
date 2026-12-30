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
using Microsoft.VisualStudio.Text.Projection;
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Buffers;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;

namespace RuntimeSpy.Text.Projection {
    /// <summary>
    /// Creates projection buffers and elision buffers.
    /// </summary>
    [Export(typeof(IProjectionBufferFactoryService))]
    public sealed class ProjectionBufferFactoryService : IProjectionBufferFactoryService {
        /// <summary>
        /// The name of the default content type of projection buffers, <c>projection</c>.
        /// </summary>
        public const string ProjectionContentTypeName = "projection";

        readonly TextBufferFactoryService textBufferFactory;

        /// <summary>
        /// Creates the factory.
        /// </summary>
        /// <param name="textBufferFactory">Creates the buffers of literal source spans, and gives the error handler and file system to use.</param>
        /// <param name="contentTypeRegistry">The registry to take the <c>projection</c> content type from. It is added if missing.</param>
        [ImportingConstructor]
        public ProjectionBufferFactoryService(TextBufferFactoryService textBufferFactory, IContentTypeRegistryService contentTypeRegistry) {
            this.textBufferFactory = textBufferFactory ?? throw new ArgumentNullException(nameof(textBufferFactory));
            Requires.NotNull(contentTypeRegistry, nameof(contentTypeRegistry));
            ProjectionContentType = TextBufferFactoryService.GetOrAddContentType(contentTypeRegistry, ProjectionContentTypeName);
        }

        /// <summary>
        /// Raised after a projection or elision buffer was created.
        /// </summary>
        public event EventHandler<TextBufferCreatedEventArgs>? ProjectionBufferCreated;

        /// <summary>
        /// Gets the <c>projection</c> content type, the default one of projection and elision buffers.
        /// </summary>
        public IContentType ProjectionContentType { get; }

        /// <summary>
        /// Creates a projection buffer with the <c>projection</c> content type.
        /// </summary>
        /// <param name="projectionEditResolver">Decides where ambiguous edits go, or <see langword="null"/>.</param>
        /// <param name="sourceSpans">The source spans: <see cref="ITrackingSpan"/> objects and strings.</param>
        /// <param name="options">The options of the buffer.</param>
        /// <returns>The buffer.</returns>
        public IProjectionBuffer CreateProjectionBuffer(IProjectionEditResolver? projectionEditResolver, IList<object> sourceSpans, ProjectionBufferOptions options) {
            return CreateProjectionBuffer(projectionEditResolver, sourceSpans, options, ProjectionContentType);
        }

        /// <summary>
        /// Creates a projection buffer.
        /// </summary>
        /// <param name="projectionEditResolver">Decides where ambiguous edits go, or <see langword="null"/>.</param>
        /// <param name="sourceSpans">The source spans: <see cref="ITrackingSpan"/> objects and strings.</param>
        /// <param name="options">The options of the buffer.</param>
        /// <param name="contentType">The content type of the buffer.</param>
        /// <returns>The buffer.</returns>
        public IProjectionBuffer CreateProjectionBuffer(IProjectionEditResolver? projectionEditResolver, IList<object> sourceSpans, ProjectionBufferOptions options, IContentType contentType) {
            Requires.NotNull(sourceSpans, nameof(sourceSpans));
            Requires.NotNull(contentType, nameof(contentType));
            ProjectionBuffer buffer = new(
                projectionEditResolver,
                sourceSpans,
                options,
                contentType,
                text => textBufferFactory.CreateTextBuffer(text, textBufferFactory.InertContentType),
                textBufferFactory.ErrorHandler,
                textBufferFactory.FileSystem);
            return Created(buffer);
        }

        /// <summary>
        /// Creates an elision buffer with the <c>projection</c> content type.
        /// </summary>
        /// <param name="projectionEditResolver">Decides where ambiguous edits go, or <see langword="null"/>.</param>
        /// <param name="exposedSpans">The spans of the source buffer that are exposed at first. At least one, to tell the source buffer.</param>
        /// <param name="options">The options of the buffer.</param>
        /// <returns>The buffer.</returns>
        public IElisionBuffer CreateElisionBuffer(IProjectionEditResolver? projectionEditResolver, NormalizedSnapshotSpanCollection exposedSpans, ElisionBufferOptions options) {
            return CreateElisionBuffer(projectionEditResolver, exposedSpans, options, ProjectionContentType);
        }

        /// <summary>
        /// Creates an elision buffer.
        /// </summary>
        /// <param name="projectionEditResolver">Decides where ambiguous edits go, or <see langword="null"/>.</param>
        /// <param name="exposedSpans">The spans of the source buffer that are exposed at first. At least one, to tell the source buffer.</param>
        /// <param name="options">The options of the buffer.</param>
        /// <param name="contentType">The content type of the buffer.</param>
        /// <returns>The buffer.</returns>
        public IElisionBuffer CreateElisionBuffer(IProjectionEditResolver? projectionEditResolver, NormalizedSnapshotSpanCollection exposedSpans, ElisionBufferOptions options, IContentType contentType) {
            Requires.NotNull(contentType, nameof(contentType));
            ElisionBuffer buffer = new(projectionEditResolver, exposedSpans, options, contentType, textBufferFactory.ErrorHandler, textBufferFactory.FileSystem);
            return Created(buffer);
        }

        T Created<T>(T buffer) where T : ITextBuffer {
            EventHandler<TextBufferCreatedEventArgs>? created = ProjectionBufferCreated;
            if (created != null) {
                TextBufferCreatedEventArgs args = new(buffer);
                foreach (EventHandler<TextBufferCreatedEventArgs> handler in created.GetInvocationList()) {
                    try {
                        handler(this, args);
                    } catch (Exception e) {
                        textBufferFactory.ErrorHandler.HandleError(handler, e);
                    }
                }
            }
            return buffer;
        }
    }
}
