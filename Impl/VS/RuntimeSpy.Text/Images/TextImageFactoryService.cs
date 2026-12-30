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
using RuntimeSpy.Text.Storage;
using System.ComponentModel.Composition;
using System.IO;

namespace RuntimeSpy.Text.Images {
    /// <summary>
    /// Creates text images that are not part of any buffer.
    /// </summary>
    [Export(typeof(ITextImageFactoryService))]
    public sealed class TextImageFactoryService : ITextImageFactoryService {
        /// <summary>
        /// Creates an image of a string.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The image. Its <see cref="ITextImage.Version"/> is <see langword="null"/>.</returns>
        public ITextImage CreateTextImage(string text) {
            Requires.NotNull(text, nameof(text));
            return new TextImage(TextRope.Create(text), null);
        }

        /// <summary>
        /// Creates an image of the rest of a reader.
        /// </summary>
        /// <param name="reader">The reader. It is read to its end but not disposed.</param>
        /// <param name="length">The expected length, used only as a hint.</param>
        /// <returns>The image. Its <see cref="ITextImage.Version"/> is <see langword="null"/>.</returns>
        public ITextImage CreateTextImage(TextReader reader, long length) {
            Requires.NotNull(reader, nameof(reader));
            return new TextImage(TextRope.Create(reader, out _), null);
        }
    }
}
