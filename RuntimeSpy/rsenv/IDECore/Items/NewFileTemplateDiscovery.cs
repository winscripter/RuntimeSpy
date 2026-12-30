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

namespace RuntimeSpy.IDECore.Items {
    /// <summary>
    /// Loads all new file items.  This is internal stuff.
    /// </summary>
    static class NewFileTemplateDiscovery {
        const string NEW_FILE_ITEMS = "C:\\Program Files\\RuntimeSpy\\1.0\\Common7\\IDE\\NewFileItems";

        public static IEnumerable<INewFileItem> LoadAllTemplates(IFileSystem fs) {
            foreach (FileEntry file in fs.EnumerateFileEntries(NEW_FILE_ITEMS)) {
                string? itsExtension = file.ExtensionWithDot;

                if (itsExtension is null)
                    continue;   // skip templates without an extension

                if (itsExtension.Equals(".vstemplate", StringComparison.InvariantCultureIgnoreCase))
                    continue;   // not supported

                bool isVSDIR = itsExtension.Equals(".vsdir", StringComparison.InvariantCultureIgnoreCase);
                if (isVSDIR) {
                    // TODO: support vsdir
                    continue;       // not supported
                }

                yield return new UnassociatedNewFileItem(file);
            }
        }
    }
}
