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

using System.Collections.Generic;

namespace RuntimeSpy.Contracts.Application.SaveChanges {
    /// <summary>
    /// A single node in the save changes tree.
    /// </summary>
    public sealed class SaveChangesNode {
        /// <summary>
        /// Initializes a new instance of the <see cref="SaveChangesNode"/> class.
        /// </summary>
        /// <param name="file">Name of the file or directory. Must not include relative/full paths or slashes/dots.</param>
        /// <param name="isDirty">Whether the file has unsaved changes.</param>
        /// <param name="children">Any child nodes if this node is a directory.</param>
        public SaveChangesNode(string? file, bool isDirty, IEnumerable<SaveChangesNode> children) {
            File = file;
            IsDirty = isDirty;
            Children = children;
        }

        /// <summary>
        /// Name of the file or directory.
        /// </summary>
        public string? File { get; }

        /// <summary>
        /// Whether the file has unsaved changes.
        /// </summary>
        public bool IsDirty { get; }

        /// <summary>
        /// Any child nodes if this is a directory.
        /// </summary>
        public IEnumerable<SaveChangesNode> Children { get; }
    }

    /// <summary>
    /// Save changes tree.
    /// </summary>
    public class SaveChangesTree {
        /// <summary>
        /// Root nodes.
        /// </summary>
        public List<SaveChangesNode> RootNodes { get; } = new();
    }
}
