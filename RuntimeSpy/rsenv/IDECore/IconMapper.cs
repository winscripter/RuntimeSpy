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

using RuntimeSpy.ImageCatalog;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.IDECore {
    /// <summary>
    /// Maps file extensions to their icons.
    /// </summary>
    public static class IconMapper {
        /// <summary>
        /// I had to get creative.
        /// </summary>
        static readonly Dictionary<string, string> yeahUmmThisTableWillProbablyGetMassiveInTheFuture = new(StringComparer.InvariantCultureIgnoreCase) {
            // Text Files
            { "txt", KnownImages.TextFile.GetWebDataUri() },        // text file
            { "log", KnownImages.TextFile.GetWebDataUri() },        // software log
            { "dic", KnownImages.TextFile.GetWebDataUri() },        // dictionary


            // Image Files
            { "png", KnownImages.Image.GetWebDataUri() },
            { "bmp", KnownImages.Image.GetWebDataUri() },
            { "jpg", KnownImages.Image.GetWebDataUri() },
            { "jpeg", KnownImages.Image.GetWebDataUri() },
            { "tiff", KnownImages.Image.GetWebDataUri() },
            { "tga", KnownImages.Image.GetWebDataUri() },
            { "jxr", KnownImages.Image.GetWebDataUri() },
            { "jls", KnownImages.Image.GetWebDataUri() },


            // Code Files
            { "cs", KnownImages.CSFile.GetWebDataUri() },
            { "csx", KnownImages.CSFile.GetWebDataUri() },

            { "c", KnownImages.CPPFile.GetWebDataUri() },
            { "cpp", KnownImages.CPPFile.GetWebDataUri() },
            { "cxx", KnownImages.CPPFile.GetWebDataUri() },
            { "cc", KnownImages.CPPFile.GetWebDataUri() },
            { "c++", KnownImages.CPPFile.GetWebDataUri() },
            { "h", KnownImages.CPPFile.GetWebDataUri() },
            { "hpp", KnownImages.CPPFile.GetWebDataUri() },
            { "hh", KnownImages.CPPFile.GetWebDataUri() },
            { "h++", KnownImages.CPPFile.GetWebDataUri() },
            { "hxx", KnownImages.CPPFile.GetWebDataUri() },
            { "idl", KnownImages.CPPFile.GetWebDataUri() },
            { "inl", KnownImages.CPPFile.GetWebDataUri() },

            { "xml", KnownImages.XMLFile.GetWebDataUri() },
            { "xsd", KnownImages.XMLFile.GetWebDataUri() },
            { "xslt", KnownImages.XMLFile.GetWebDataUri() },
        };

        public static string? GetIconForExtensionString(string? fileExtension) {
            TryGetIconForExtensionString(fileExtension, out string? icon);
            return icon;
        }

        public static bool TryGetIconForExtensionString(string? fileExtension, [NotNullWhen(true)] out string? icon) {
            if (fileExtension is null) {
                icon = null;
                return false;
            }
            yeahUmmThisTableWillProbablyGetMassiveInTheFuture.TryGetValue(fileExtension, out icon);
            return icon is not null;
        }
    }
}
