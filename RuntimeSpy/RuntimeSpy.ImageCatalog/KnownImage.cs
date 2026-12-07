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
    public enum KnownImageFormat {
        Png,
        Bmp,
        Svg
    }

    public sealed record KnownImage(string Id) {
        const string ResourcePrefix = "RuntimeSpy.ImageCatalog.Images.";

        static Assembly Assembly => typeof(KnownImage).Assembly;

        string GetResourceName(string extension) => $"{ResourcePrefix}{Id}.{Id}.{extension}";

        Stream? GetStream(string extension) => Assembly.GetManifestResourceStream(GetResourceName(extension));

        public Stream CreateStream() => GetStream("png") ?? GetStream("bmp") ?? GetStream("svg") ?? throw new InvalidOperationException("Incorrect image id");

        public Stream? CreateSvgStream() => GetStream("svg");

        public Stream? CreateBmpStream() => GetStream("bmp");

        public Stream? CreatePngStream() => GetStream("png");
    }
}
