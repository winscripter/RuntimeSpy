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

using System.Reflection;

namespace RuntimeSpy.ImageCatalog {
    /// <summary>
    /// Groups a set of image files.
    /// </summary>
    public sealed class ImageFiles {
        readonly Assembly assembly;
        readonly string? png, bmp, svg;

        public ImageFiles(Assembly assembly, string? png, string? bmp, string? svg) {
            this.assembly = assembly;
            this.png = png;
            this.bmp = bmp;
            this.svg = svg;
        }

        public string? Png => png;

        public string? Bmp => bmp;

        public string? Svg => svg;

        public string GetPngBase64() {
            return GetBase64(Png);
        }

        public string GetBmpBase64() {
            return GetBase64(Bmp);
        }

        public string GetSvgBase64() {
            return GetBase64(Svg);
        }

        public string GetBase64() {
            return Svg is not null
                ? GetBase64(Svg)
                : Png is not null
                    ? GetBase64(Png)
                    : Bmp is not null
                        ? GetBase64(Bmp)
                        : throw new InvalidOperationException("No file format is supported for this image");
        }

        /// <summary>
        /// Returns a web-compatible Data URI in the following format:
        /// <code>
        /// data:&lt;MIME_TYPE&gt;;base64,&lt;BASE64_DATA&gt;
        /// </code>
        /// </summary>
        /// <returns>A Base64-encoded Data URI.</returns>
        public string GetWebDataUri() {
            return Svg is not null
                ? "data:image/svg+xml;base64," + GetBase64(Svg)
                : Png is not null
                    ? "data:image/png;base64," + GetBase64(Png)
                    : Bmp is not null
                        ? "data:image/bmp;base64," + GetBase64(Bmp)
                        : throw new InvalidOperationException("No file format is supported for this image");
        }

        string GetBase64(string? path) {
            if (path == null)
                throw new InvalidOperationException("Such a file format doesn't exist");

            using Stream stream = assembly.GetManifestResourceStream(path) ?? throw new InvalidOperationException("Failed to load resource");
            // NOTE: All images are very small in file size, usually <= 1KB per file, so
            // copying it to memory is perfectly fine and actually faster than any other
            // approach (e.g. chunked)
            using MemoryStream ms = new();
            stream.CopyTo(ms);
            byte[] bytes = ms.ToArray();

            return Convert.ToBase64String(bytes);
        }
    }
}
