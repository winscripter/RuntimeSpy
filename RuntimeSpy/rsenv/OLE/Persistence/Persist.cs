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

using Microsoft.VisualStudio.OLE.Interop;
using RuntimeSpy.COM;
using System;

namespace RuntimeSpy.OLE.Persistence {
    /// <summary>
    /// Base implementation of the <see cref="IPersist"/> interface.
    /// </summary>
    public class Persist : IPersist {
        bool haveClassID;
        Guid classID;

        /// <summary>
        /// Marks this class as a class containing a class ID and sets the class ID.
        /// </summary>
        /// <param name="classID">Class ID.</param>
        protected void SetClassID(Guid classID) {
            haveClassID = true;
            this.classID = classID;
        }
        
        /// <summary>
        /// True if the class id is present.
        /// </summary>
        protected bool ContainsClassID => haveClassID;

        /// <summary>
        /// Gets the class id.
        /// </summary>
        protected Guid ClassID => classID;

        /// <summary>
        /// Sets the class id if present.
        /// </summary>
        /// <param name="pClassID">The output class id.</param>
        /// <returns>S_OK if class id is present. S_FALSE if it is not present.</returns>
        /// <remarks>
        /// Set class id with <see cref="SetClassID(Guid)"/>.
        /// </remarks>
        public int GetClassID(out Guid pClassID) {
            if (haveClassID) {
                pClassID = classID;
                return HRESULT.S_OK;
            }
            pClassID = Guid.Empty;
            return HRESULT.S_FALSE;
        }
    }
}
