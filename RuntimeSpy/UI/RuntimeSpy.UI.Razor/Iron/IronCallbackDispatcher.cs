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
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// Holds the C# actions of menu and toolbar items. JS only ever sees a numeric
    /// id per action and calls back through <see cref="InvokeAsync(long)"/>.
    /// </summary>
    /// <remarks>
    /// Actions are grouped into scopes (menu bar, toolbar, context menu), so that
    /// replacing a menu bar releases the actions of the previous one.
    /// </remarks>
    internal sealed class IronCallbackDispatcher {
        public const string MenuBarScope = "menubar";
        public const string ToolbarScope = "toolbar";
        public const string ContextMenuScope = "contextmenu";

        private readonly Dictionary<long, Func<Task>> actions = new();
        private readonly Dictionary<string, List<long>> scopes = new();
        private long nextId;

        public long Register(string scope, Func<Task> action) {
            nextId++;
            actions[nextId] = action;
            if (!scopes.TryGetValue(scope, out List<long>? ids)) {
                ids = new List<long>();
                scopes[scope] = ids;
            }
            ids.Add(nextId);
            return nextId;
        }

        public void ReleaseScope(string scope) {
            if (scopes.TryGetValue(scope, out List<long>? ids)) {
                foreach (long id in ids) {
                    actions.Remove(id);
                }
                ids.Clear();
            }
        }

        [JSInvokable("Invoke")]
        public Task InvokeAsync(long id) {
            return actions.TryGetValue(id, out Func<Task>? action) ? action() : Task.CompletedTask;
        }
    }
}
