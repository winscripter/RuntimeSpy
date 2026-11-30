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

using Microsoft.JSInterop;
using RuntimeSpy.Contracts.Application.ToolBars;
using RuntimeSpy.UI.Razor;

namespace devenv.ToolBars {
    internal sealed class ToolBarService : IToolBarService {
        private readonly Dictionary<int, ToolBarGroup> groups = new();
        private DotNetObjectReference<ToolBarService>? clickHandler;

        /// <summary>
        /// Called by iron.js FeRebuildToolbar when a toolbar button is clicked.
        /// </summary>
        /// <param name="group">The group index the item was added under.</param>
        /// <param name="index">The position of the item within its group.</param>
        [JSInvokable("OnItemClicked")]
        public void OnItemClicked(int group, int index) {
            if (groups.TryGetValue(group, out ToolBarGroup? g) && index >= 0 && index < g.Count) {
                g[index].PerformClick();
            }
        }

        public IToolBarGroup GetOrAddGroup(int index) {
            if (groups.TryGetValue(index, out ToolBarGroup? group))
                return group;
            ToolBarGroup g = new();
            groups[index] = g;
            return g;
        }

        public async Task UpdateAsync() {
            clickHandler ??= DotNetObjectReference.Create(this);
            await RsRazorApplication.Instance!.Shell.RebuildToolbarAsync(ToolBarBuilder.ConvertToolBarTreeToJson(groups), clickHandler);
        }
    }
}
