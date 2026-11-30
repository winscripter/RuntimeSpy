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

using Zio;

namespace devenv.Explorer {
    /// <summary>
    /// A file or folder as listed by the explorer.
    /// </summary>
    internal sealed record ExplorerItem(
        UPath Path,
        string Name,
        bool IsDirectory,
        long Size,
        DateTime Created,
        DateTime Modified,
        FileAttributes Attributes) {
        public string Icon => ExplorerPaths.GetIcon(Name, IsDirectory);

        public string TypeName => ExplorerPaths.GetTypeName(Name, IsDirectory);

        public static ExplorerItem Read(IFileSystem fs, UPath path) {
            bool isDirectory = fs.DirectoryExists(path);
            return new ExplorerItem(
                path,
                path.GetName(),
                isDirectory,
                isDirectory ? 0 : fs.GetFileLength(path),
                fs.GetCreationTime(path),
                fs.GetLastWriteTime(path),
                fs.GetAttributes(path));
        }
    }

    internal enum ExplorerSortColumn {
        Name,
        Modified,
        Type,
        Size
    }

    internal enum ExplorerViewMode {
        Details,
        LargeIcons
    }
}
