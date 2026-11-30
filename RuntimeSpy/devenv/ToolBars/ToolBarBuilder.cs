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

using RuntimeSpy.Contracts.Application.ToolBars;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json.Nodes;

namespace devenv.ToolBars {
    internal static class ToolBarBuilder {
        public static JsonArray ConvertToolBarTreeToJson(Dictionary<int, ToolBarGroup> byGroupToolBarItems) {
            ImmutableSortedDictionary<int, ToolBarGroup> sorted = byGroupToolBarItems.ToImmutableSortedDictionary();
            JsonArray root = [];
            foreach (KeyValuePair<int, ToolBarGroup> group in sorted) {
                JsonArray groupBuilder = [];
                for (int i = 0; i < group.Value.Count; i++) {
                    ToolBarItem itemWithinGroup = group.Value[i];
                    JsonObject objForItem = new() {
                        ["icon"] = itemWithinGroup.Icon,
                        ["label"] = itemWithinGroup.ExpandName ? itemWithinGroup.Name : null,
                        ["toolTip"] = itemWithinGroup.Name,
                        // Lets a click find its way back to the item (ToolBarService.OnItemClicked).
                        ["group"] = group.Key,
                        ["index"] = i
                    };
                    groupBuilder.Add(objForItem);
                }
                root.Add(groupBuilder);
            }
            return root;
        }
    }
}
