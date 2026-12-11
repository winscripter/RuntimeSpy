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

using RuntimeSpy.Contracts.ProjectSystem;
using RuntimeSpy.ImageCatalog;
using RuntimeSpy.ProjectSystem.Core.Resources;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Default handler, whose purpose is to show the default "nothing was found" when there's nothing found with the search query in the solution explorer.
    /// </summary>
    class DefaultSearchEmpty : ISolutionExplorerSearchEmpty {
        readonly HierarchyItem defaultRootItem;

        public DefaultSearchEmpty() {
            defaultRootItem = new TheItem();
        }

        public HierarchyItem? EmptyResults() {
            return defaultRootItem;
        }

        sealed class TheItem : HierarchyItem {
            public TheItem() : base(Strings.SolutionExplorer_NoQuery) {
                isAlwaysExpanded = true;
                isExpanded = true;
                isRenameable = false;
                Icon = KnownImages.StatusAlert.GetWebDataUri();
            }
        }
    }
}
