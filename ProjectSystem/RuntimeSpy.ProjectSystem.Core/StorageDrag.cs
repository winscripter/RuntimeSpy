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

using System;
using System.Collections.Generic;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// The files and folders of the virtual disk that are being dragged. File Explorer sets this, and the
    /// place they are dropped on reads it, as the browser only carries text from one to the other.
    /// </summary>
    public static class StorageDrag {
        /// <summary>
        /// What is being dragged. Empty when nothing is.
        /// </summary>
        public static IReadOnlyList<UPath> Paths { get; set; } = Array.Empty<UPath>();
    }

    /// <summary>
    /// A file from the user's computer that was dropped on the IDE.
    /// </summary>
    /// <param name="Name">The name, without a folder.</param>
    /// <param name="Contents">What is in it.</param>
    public sealed record DroppedFile(string Name, byte[] Contents);
}
