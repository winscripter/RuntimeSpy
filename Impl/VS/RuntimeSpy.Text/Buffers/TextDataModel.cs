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
using Microsoft.VisualStudio.Utilities;
using System;

namespace RuntimeSpy.Text.Buffers {
    /// <summary>
    /// The buffers behind an editor: the one of the document, and the one shown, which is the document's
    /// buffer or a projection of it.
    /// </summary>
    /// <remarks>The content type of the model is the content type of the document buffer, and follows it.</remarks>
    public sealed class TextDataModel : ITextDataModel {
        /// <summary>
        /// Creates a model that shows its document buffer as is.
        /// </summary>
        /// <param name="documentBuffer">The buffer of the document.</param>
        public TextDataModel(ITextBuffer documentBuffer)
            : this(documentBuffer, documentBuffer) {
        }

        /// <summary>
        /// Creates a model.
        /// </summary>
        /// <param name="documentBuffer">The buffer of the document.</param>
        /// <param name="dataBuffer">The buffer to show: the document buffer, or a projection buffer whose ultimate source it is.</param>
        public TextDataModel(ITextBuffer documentBuffer, ITextBuffer dataBuffer) {
            Requires.NotNull(documentBuffer, nameof(documentBuffer));
            Requires.NotNull(dataBuffer, nameof(dataBuffer));
            DocumentBuffer = documentBuffer;
            DataBuffer = dataBuffer;
            documentBuffer.ContentTypeChanged += OnContentTypeChanged;
        }

        /// <summary>
        /// Raised when the content type of the document buffer changed.
        /// </summary>
        public event EventHandler<TextDataModelContentTypeChangedEventArgs>? ContentTypeChanged;

        /// <summary>
        /// Gets the content type of the document buffer.
        /// </summary>
        public IContentType ContentType => DocumentBuffer.ContentType;

        /// <summary>
        /// Gets the buffer of the document.
        /// </summary>
        public ITextBuffer DocumentBuffer { get; }

        /// <summary>
        /// Gets the buffer to show.
        /// </summary>
        public ITextBuffer DataBuffer { get; }

        void OnContentTypeChanged(object? sender, ContentTypeChangedEventArgs e) {
            ContentTypeChanged?.Invoke(this, new TextDataModelContentTypeChangedEventArgs(e.BeforeContentType, e.AfterContentType));
        }
    }
}
