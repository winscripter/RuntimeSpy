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
using Microsoft.JSInterop;
using System;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// Base class for every iron surface that shows Razor content: <see cref="IronWindow"/>,
    /// <see cref="IronToolWindow"/> and <see cref="IronDocumentTab"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The handle is cascaded to the content, both as <see cref="IronContentHandle"/> and as
    /// its concrete type, so a component can reach the surface it lives in:
    /// <code>
    /// [CascadingParameter] public IronWindow? Window { get; set; }
    /// </code>
    /// </para>
    /// <para>
    /// Operations on a closed handle do nothing, since the user can close a surface
    /// at any time while code is still talking to it.
    /// </para>
    /// </remarks>
    public abstract class IronContentHandle {
        private readonly DotNetObjectReference<IronClosedCallback> closedCallback;

        private protected IronContentHandle(IronRuntime runtime, string title) {
            Runtime = runtime;
            HostId = runtime.Registry.NewHostId();
            Title = title;
            closedCallback = DotNetObjectReference.Create(new IronClosedCallback(MarkClosed, OnCloseRequested));
        }

        internal IronRuntime Runtime { get; }

        internal string HostId { get; }

        internal DotNetObjectReference<IronClosedCallback> ClosedCallback => closedCallback;

        /// <summary>
        /// Gets the title shown in the header or tab.
        /// </summary>
        public string Title { get; private protected set; }

        /// <summary>
        /// Gets whether the surface was closed and its Razor content disposed.
        /// </summary>
        public bool IsClosed { get; private set; }

        /// <summary>
        /// Gets the component instance, when the content was created from a component type
        /// (for example with <see cref="IronRuntime.CreateWindowAsync{TComponent}"/>).
        /// </summary>
        public IComponent? Component { get; internal set; }

        /// <summary>
        /// Raised once, when the surface is closed, from either C# or the iron UI.
        /// </summary>
        public event EventHandler? Closed;

        /// <summary>
        /// Gets <see cref="Component"/> as <typeparamref name="TComponent"/>.
        /// </summary>
        /// <typeparam name="TComponent">The component type the content was created from.</typeparam>
        /// <returns>The component instance.</returns>
        /// <exception cref="InvalidOperationException">The content is not a <typeparamref name="TComponent"/>.</exception>
        public TComponent GetComponent<TComponent>() where TComponent : class, IComponent {
            if (Component is TComponent component) {
                return component;
            }
            throw new InvalidOperationException(
                $"The content of '{Title}' is not a {typeof(TComponent).Name} (it is {Component?.GetType().Name ?? "not a captured component"}).");
        }

        internal void MarkClosed() {
            if (IsClosed) {
                return;
            }
            IsClosed = true;
            Runtime.Registry.Remove(HostId);
            closedCallback.Dispose();
            OnClosed();
            Closed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Lets derived handles release their own state before <see cref="Closed"/> is raised.
        /// </summary>
        private protected virtual void OnClosed() {
        }

        /// <summary>
        /// Called when the user tried to close a surface whose close guard is on, so it stayed open.
        /// </summary>
        private protected virtual void OnCloseRequested() {
        }
    }
}
