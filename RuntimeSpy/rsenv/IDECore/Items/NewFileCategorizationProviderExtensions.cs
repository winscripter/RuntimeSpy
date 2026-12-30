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

namespace RuntimeSpy.IDECore.Items {
    public static class NewFileCategorizationProviderExtensions {
        public static IEnumerable<INewFileItem> GetAllItems(this INewFileCategorizationProvider provider) {
            foreach (var node in provider.Tree.RootNodes) {
                foreach (var item in EnumerateAll(node))
                    yield return item;
            }

            IEnumerable<INewFileItem> EnumerateAll(NewFileCategorizationTree.Node node) {
                foreach (INewFileItem groupedNode in provider.GetItemsForCategory(node.Name)) {
                    yield return groupedNode;
                }

                foreach (var anyChildNode in node.Children) {
                    foreach (var item in EnumerateAll(anyChildNode))
                        yield return item;
                }
            }
        }
    }
}
