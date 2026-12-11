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

namespace RuntimeSpy.Contracts.ProjectSystem {
    /// <summary>
    /// Reads and writes files stored for the project.
    /// </summary>
    public abstract class Project {
        /// <summary>
        /// <para>
        /// Any main project file(s).
        /// </para>
        /// <para>
        /// For folders, this is empty.
        /// </para>
        /// <para>
        /// For C#, VB, C++, and such projects, it's the path to the csproj, vbproj, vcxproj
        /// file (respectively).
        /// </para>
        /// <para>
        /// For shared projects, this is the path to the shproj and projitems files.
        /// </para>
        /// </summary>
        public abstract string[]? MainProjectFiles { get; set; }

        /// <summary>
        /// Base folder in VM.
        /// </summary>
        public abstract string? BaseFolder { get; set; }

        /// <summary>
        /// The corresponding file-system.
        /// </summary>
        public abstract IFileSystem FileSystem { get; }

        /// <summary>
        /// Directory for <see cref="BaseFolder"/>.
        /// </summary>
        public abstract DirectoryEntry? BaseDirectory { get; set; }

        /// <summary>
        /// Tries to rename the project.
        /// </summary>
        /// <param name="newName">
        /// New project name
        /// </param>
        /// <param name="modifyFolder">
        /// Whether to also rename the folder.
        /// </param>
        /// <param name="modifyProjectFile">
        /// Whether to rename its corresponding project file(s).
        /// </param>
        /// <param name="otherSettings">
        /// Custom settings specific to the project.
        /// </param>
        /// <returns>
        /// Whether it could be renamed.
        /// </returns>
        public abstract bool TryRename(string newName, bool modifyFolder, bool modifyProjectFile, object? otherSettings = null);

        public abstract void Refresh();
    }
}
