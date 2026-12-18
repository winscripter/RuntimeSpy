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

using Microsoft.VisualStudio.Shell.Interop;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Custom interface that adds additional information to the standard <see cref="EnvDTE.ProjectItem"/>.
    /// </summary>
    public interface IProjectItemEx : EnvDTE.ProjectItem {
        /// <summary>
        /// ItemID in the VSHierarchy associated with this project item.
        /// </summary>
        uint ItemID { get; }

        /// <summary>
        /// The hierarchy this project item belongs to.
        /// </summary>
        IVsHierarchy Hierarchy { get; }
    }
}
