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

using System.Diagnostics;

namespace RuntimeSpy.IDECore.Items {
    /// <summary>
    /// Entry of a vsdir file.
    /// </summary>
    /// <remarks>
    /// <code>
    /// RelativePath|PackageGUID|LocalizedName|SortPriority|Description|DLLPath|IconResourceID|Flags|SuggestedBaseName
    /// </code>
    /// </remarks>
    sealed class VSDIREntry {
        public VSDIREntry(string relativePath, string packageGUID, string localizedName, string sortPriority, string description, string dllPath, string iconResourceID, string flags, string suggestedBaseName) {
            RelativePath = relativePath;
            PackageGUID = packageGUID;
            LocalizedName = localizedName;
            SortPriority = sortPriority;
            Description = description;
            DllPath = dllPath;
            IconResourceID = iconResourceID;
            Flags = flags;
            SuggestedBaseName = suggestedBaseName;
        }

        public string RelativePath { get; }
        public string PackageGUID { get; }
        public string LocalizedName { get; }
        public string SortPriority { get; }
        public string Description { get; }
        public string DllPath { get; }
        public string IconResourceID { get; }
        public string Flags { get; }
        public string SuggestedBaseName { get; }

        public static VSDIREntry Parse(string src) {
            string[] splitted = src.Split('|');

            Debug.Assert(!(splitted.Length < 9), "Not enough pipe symbols");
            Debug.Assert(!(splitted.Length > 9), "Too many pipe symbols");

            return new(splitted[0], splitted[1], splitted[2], splitted[3], splitted[4], splitted[5], splitted[6], splitted[7], splitted[8]);
        }
    }
}
