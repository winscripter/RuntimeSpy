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

using Microsoft.AspNetCore.Components;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// Maps host ids to the Razor content that an <see cref="IronComponentHost"/> renders.
    /// </summary>
    internal sealed class IronContentRegistry {
        private readonly Dictionary<string, RenderFragment> fragments = new();
        private long nextId;

        public string NewHostId() {
            nextId++;
            return "iron-host-" + nextId.ToString(CultureInfo.InvariantCulture);
        }

        public void Add(string hostId, RenderFragment content) {
            fragments[hostId] = content;
        }

        public bool TryGet(string hostId, [NotNullWhen(true)] out RenderFragment? content) {
            return fragments.TryGetValue(hostId, out content);
        }

        public void Remove(string hostId) {
            fragments.Remove(hostId);
        }
    }
}
