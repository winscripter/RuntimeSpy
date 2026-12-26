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
using System.IO;
using Zio;

namespace RuntimeSpy.IDECore.Items {
    // TODO: We could support an AssociatedNewFileItem which provides the icon via the DllPath property.
    // DllPath specifies a path containing the icon resource.
    /// <summary>
    /// This implementation of <see cref="INewFileItem"/> infers the name and icon properties purely off of the
    /// file name.
    /// </summary>
    sealed class UnassociatedNewFileItem : INewFileItem {
        readonly FileEntry file;

        public UnassociatedNewFileItem(FileEntry file) => this.file = file;

        public string Path {
            get {
                return file.FullName;
            }
        }

        public string Name {
            get {
                return file.NameWithoutExtension;
            }
        }

        public string Icon {
            get {
                if (!IconMapper.TryGetIconForExtensionString(file.ExtensionWithDot?[1..], out string? icon))
                    return KnownImages.BinaryFile.GetWebDataUri();
                return icon;
            }
        }

        public Stream OpenReadOnlyStream() => file.Open(FileMode.Open, FileAccess.Read, FileShare.Read);
    }
}
