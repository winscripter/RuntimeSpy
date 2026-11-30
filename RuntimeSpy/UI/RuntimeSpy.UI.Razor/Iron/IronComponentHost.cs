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
using Microsoft.AspNetCore.Components.Rendering;
using System.ComponentModel;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// The JS root component that iron.interop.js mounts into every iron window,
    /// tool window and document tab. Renders the content registered under <see cref="HostId"/>.
    /// </summary>
    /// <remarks>
    /// This is plumbing: it has to be public so that Blazor can register it for
    /// JavaScript, but you never use it directly. See <see cref="IronRuntime"/>.
    /// </remarks>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public sealed class IronComponentHost : ComponentBase {
        /// <summary>
        /// The identifier this component is registered under for <c>Blazor.rootComponents.add</c>.
        /// </summary>
        public const string JSIdentifier = "iron-component-host";

        [Inject]
        private IronRuntime Runtime { get; set; } = default!;

        /// <summary>
        /// The id of the content to render, as given by <see cref="IronRuntime"/>.
        /// </summary>
        [Parameter]
        public string? HostId { get; set; }

        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder) {
            if (HostId != null && Runtime.Registry.TryGet(HostId, out RenderFragment? content)) {
                builder.AddContent(0, content);
            }
        }
    }
}
