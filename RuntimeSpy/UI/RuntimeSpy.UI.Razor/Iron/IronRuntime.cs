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

using ClassicUI;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// C# bindings for iron.js, the Visual Studio 2019 style front-end of devenv.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Register it with <see cref="IronServiceCollectionExtensions.AddIron"/> and
    /// <see cref="IronServiceCollectionExtensions.RegisterIronComponents"/> in Program.cs,
    /// inject it, and call <see cref="StartAsync"/> once before anything else.
    /// </para>
    /// <para>
    /// Razor content shown in iron surfaces (windows, tool windows, document tabs) is rendered
    /// as its own Blazor root component. It does not re-render when the component that created
    /// it re-renders, so give the content its own state, usually by showing a component with
    /// <see cref="CreateWindowAsync{TComponent}"/> rather than an inline fragment.
    /// </para>
    /// <code>
    /// IronWindow window = await iron.CreateWindowAsync&lt;MyComponent&gt;(
    ///     new IronWindowOptions { Title = "Hello", Width = 480, Height = 320 });
    /// </code>
    /// </remarks>
    public sealed class IronRuntime : IAsyncDisposable {
        private const string ModulePath = "./_content/RuntimeSpy.UI.Razor/iron.interop.js";

        private readonly IJSRuntime jsRuntime;
        private Task<IJSObjectReference>? moduleTask;
        private IronWaitDialog? activeWaitDialog;

        public IronRuntime(IJSRuntime jsRuntime) {
            this.jsRuntime = jsRuntime;
            Registry = new IronContentRegistry();
            Callbacks = new IronCallbackDispatcher();
            CallbacksReference = DotNetObjectReference.Create(Callbacks);
            Shell = new IronShell(this);
            StatusBar = new IronStatusBar(this);
            Dock = new IronDock(this);
            Documents = new IronDocumentWell(this);
        }

        public ClassicTheme ClassicTheme { get; set; } = ClassicTheme.Windows8;

        /// <summary>
        /// Gets the IDE main window: title, menu bar, toolbar.
        /// </summary>
        public IronShell Shell { get; }

        /// <summary>
        /// Gets the status bar.
        /// </summary>
        public IronStatusBar StatusBar { get; }

        /// <summary>
        /// Gets the dock with the tool windows.
        /// </summary>
        public IronDock Dock { get; }

        /// <summary>
        /// Gets the document well with the document tabs.
        /// </summary>
        public IronDocumentWell Documents { get; }

        /// <summary>
        /// Gets the messages in the bottom left corner that go away by themselves.
        /// </summary>
        public IronNotifications Notifications { get; } = new();

        internal IronContentRegistry Registry { get; }

        internal IronCallbackDispatcher Callbacks { get; }

        internal DotNetObjectReference<IronCallbackDispatcher> CallbacksReference { get; }

        /// <summary>
        /// Gets the runtime that was started last, used by static APIs such as <see cref="IronMessageBox"/>.
        /// </summary>
        public static IronRuntime? Current { get; private set; }

        /// <summary>
        /// Builds the iron UI (runs <c>FeMain</c>) unless it is already built,
        /// and makes this runtime <see cref="Current"/>.
        /// </summary>
        public async Task StartAsync() {
            await InvokeVoidAsync("start");
            Current = this;
        }

        /// <summary>
        /// Shows a message box in a (non-modal) window. <see cref="IronMessageBox"/> offers the same with WinForms-style overloads.
        /// </summary>
        /// <param name="text">The message. Line breaks are kept.</param>
        /// <param name="caption">The window title.</param>
        /// <param name="buttons">The buttons to show.</param>
        /// <param name="icon">The icon to show.</param>
        /// <param name="defaultButton">The button that has the focus at first, so that Enter presses it.</param>
        /// <returns>The button the user picked.</returns>
        public Task<IronDialogResult> ShowMessageBoxAsync(
            string text,
            string caption = "",
            IronMessageBoxButtons buttons = IronMessageBoxButtons.OK,
            IronMessageBoxIcon icon = IronMessageBoxIcon.None,
            IronMessageBoxDefaultButton defaultButton = IronMessageBoxDefaultButton.Button1) {
            return IronMessageBox.ShowCoreAsync(this, text, caption, buttons, icon, defaultButton, ClassicTheme);
        }

        /// <summary>
        /// Starts a modal wait dialog, like Visual Studio's <c>IVsThreadedWaitDialogFactory.StartWaitDialog</c>.
        /// The dialog appears once <paramref name="showDelay"/> has passed, and closes when disposed.
        /// </summary>
        /// <param name="caption">The window title.</param>
        /// <param name="progress">What the dialog shows at first.</param>
        /// <param name="showDelay">
        /// How long the work may take before the dialog appears, or <see langword="null"/> for
        /// <see cref="IronWaitDialog.DefaultShowDelay"/>. <see cref="TimeSpan.Zero"/> shows it right away.
        /// </param>
        /// <returns>The dialog. Dispose it, usually with <c>await using</c>, when the work is done.</returns>
        /// <remarks>
        /// <para>
        /// For the IDE's own work only, never for programs running in the VM. See <see cref="IronWaitDialog"/>.
        /// </para>
        /// <para>
        /// Only one wait dialog is active at a time, as in Visual Studio. Starting a new one closes
        /// the previous one if it was not disposed yet, so a forgotten dialog cannot lock the page.
        /// To change what an open dialog shows, call <see cref="IronWaitDialog.Report"/> instead.
        /// </para>
        /// </remarks>
        public IronWaitDialog StartWaitDialog(string caption, IronWaitDialogProgress progress, TimeSpan? showDelay = null) {
            IronWaitDialog? previous = activeWaitDialog;
            if (previous != null && !previous.IsDisposed) {
                Console.WriteLine(
                    $"[Iron] A wait dialog ('{previous.Progress.Message}') was replaced by a new one without being disposed. Use Report to update a dialog.");
                previous.CloseReplaced();
            }
            IronWaitDialog dialog = new(this, caption, progress, showDelay ?? IronWaitDialog.DefaultShowDelay);
            activeWaitDialog = dialog;
            return dialog;
        }

        internal void OnWaitDialogClosed(IronWaitDialog dialog) {
            if (ReferenceEquals(activeWaitDialog, dialog)) {
                activeWaitDialog = null;
            }
        }

        /// <summary>
        /// Opens a floating window showing Razor content.
        /// </summary>
        /// <param name="options">Title, size, position and style of the window.</param>
        /// <param name="content">The Razor content.</param>
        /// <returns>The window, after its content rendered for the first time.</returns>
        public Task<IronWindow> CreateWindowAsync(IronWindowOptions options, RenderFragment content) {
            return CreateWindowCoreAsync(options, _ => content);
        }

        /// <summary>
        /// Opens a floating window showing a component.
        /// </summary>
        /// <typeparam name="TComponent">The component to show.</typeparam>
        /// <param name="options">Title, size, position and style of the window.</param>
        /// <param name="parameters">Component parameters by name, or <see langword="null"/>.</param>
        /// <returns>The window, after its content rendered for the first time. See <see cref="IronContentHandle.GetComponent{TComponent}"/>.</returns>
        public Task<IronWindow> CreateWindowAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(
            IronWindowOptions options,
            IReadOnlyDictionary<string, object?>? parameters = null)
            where TComponent : IComponent {
            return CreateWindowCoreAsync(options, w => ForComponent<TComponent>(w, parameters));
        }

        /// <summary>
        /// Shows a context menu at a position in the page.
        /// </summary>
        /// <param name="x">The left position, in CSS pixels from the viewport (<c>MouseEventArgs.ClientX</c>).</param>
        /// <param name="y">The top position, in CSS pixels from the viewport (<c>MouseEventArgs.ClientY</c>).</param>
        /// <param name="items">The menu items.</param>
        public Task ShowContextMenuAsync(double x, double y, IEnumerable<IronMenuItem> items) {
            Callbacks.ReleaseScope(IronCallbackDispatcher.ContextMenuScope);
            JsonArray json = IronMenuItem.ToJson(items, Callbacks, IronCallbackDispatcher.ContextMenuScope);
            return InvokeVoidAsync("showContextMenu", x, y, json, CallbacksReference);
        }

        /// <summary>
        /// Shows a context menu right below an element, the way menu bar menus open.
        /// Useful for menu buttons inside Razor content.
        /// </summary>
        /// <param name="anchor">The element to open the menu under.</param>
        /// <param name="items">The menu items.</param>
        public Task ShowContextMenuAsync(ElementReference anchor, IEnumerable<IronMenuItem> items) {
            Callbacks.ReleaseScope(IronCallbackDispatcher.ContextMenuScope);
            JsonArray json = IronMenuItem.ToJson(items, Callbacks, IronCallbackDispatcher.ContextMenuScope);
            return InvokeVoidAsync("showContextMenuBelow", anchor, json, CallbacksReference);
        }

        /// <summary>
        /// Closes the open menu bar menu or context menu, if any.
        /// </summary>
        public Task CloseMenusAsync() {
            return InvokeVoidAsync("closeMenus");
        }

        /// <summary>
        /// Runs one of the built-in commands of iron.js, the ones its menus used to call:
        /// <c>newFile</c>, <c>openFile</c>, <c>save</c>, <c>saveAll</c>, <c>closeAllDocuments</c>,
        /// <c>exit</c>, <c>undo</c>, <c>redo</c>, <c>selectAll</c>, <c>toggleToolWindow</c> (with the
        /// tool window id), <c>toggleFullscreen</c>, <c>startDebugging</c>, <c>newFloatingWindow</c>
        /// and <c>about</c>.
        /// </summary>
        /// <param name="command">The command name.</param>
        /// <param name="args">The command's arguments, if any.</param>
        /// <remarks>
        /// <c>openFile</c> and <c>toggleFullscreen</c> need a recent user gesture, so run them from a click or key handler.
        /// </remarks>
        public Task ExecuteCommandAsync(string command, params object?[] args) {
            return InvokeVoidAsync("runCommand", command, args);
        }

        /// <summary>
        /// Shows the modal About box.
        /// </summary>
        /// <param name="name">The product name.</param>
        /// <param name="version">The version text.</param>
        /// <param name="text">The description.</param>
        public Task ShowAboutAsync(string name, string version, string text) {
            return InvokeVoidAsync("showAbout", name, version, text);
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync() {
            if (Current == this) {
                Current = null;
            }
            CallbacksReference.Dispose();
            if (moduleTask != null && moduleTask.IsCompletedSuccessfully) {
                try {
                    await moduleTask.Result.DisposeAsync();
                } catch (JSDisconnectedException) {
                }
            }
        }

        internal async Task InvokeVoidAsync(string identifier, params object?[] args) {
            IJSObjectReference module = await GetModuleAsync();
            await module.InvokeVoidAsync(identifier, args);
        }

        internal async Task<T> InvokeAsync<T>(string identifier, params object?[] args) {
            IJSObjectReference module = await GetModuleAsync();
            return await module.InvokeAsync<T>(identifier, args);
        }

        /// <summary>
        /// Registers the content of a surface, wrapped so that the handle cascades to it.
        /// </summary>
        internal void Register<THandle>(THandle handle, RenderFragment content) where THandle : IronContentHandle {
            RenderFragment inner = builder => {
                builder.OpenComponent<CascadingValue<THandle>>(0);
                builder.AddComponentParameter(1, nameof(CascadingValue<THandle>.Value), handle);
                builder.AddComponentParameter(2, nameof(CascadingValue<THandle>.IsFixed), true);
                builder.AddComponentParameter(3, nameof(CascadingValue<THandle>.ChildContent), content);
                builder.CloseComponent();
            };
            RenderFragment wrapped = builder => {
                builder.OpenComponent<CascadingValue<IronContentHandle>>(0);
                builder.AddComponentParameter(1, nameof(CascadingValue<IronContentHandle>.Value), handle);
                builder.AddComponentParameter(2, nameof(CascadingValue<IronContentHandle>.IsFixed), true);
                builder.AddComponentParameter(3, nameof(CascadingValue<IronContentHandle>.ChildContent), inner);
                builder.CloseComponent();
            };
            Registry.Add(handle.HostId, wrapped);
        }

        /// <summary>
        /// Builds content that renders <typeparamref name="TComponent"/> and captures it into <see cref="IronContentHandle.Component"/>.
        /// </summary>
        internal static RenderFragment ForComponent<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(
            IronContentHandle handle,
            IReadOnlyDictionary<string, object?>? parameters)
            where TComponent : IComponent {
            return builder => {
                builder.OpenComponent<TComponent>(0);
                if (parameters != null) {
                    foreach (KeyValuePair<string, object?> parameter in parameters) {
                        builder.AddComponentParameter(1, parameter.Key, parameter.Value);
                    }
                }
                builder.AddComponentReferenceCapture(2, component => handle.Component = (IComponent)component);
                builder.CloseComponent();
            };
        }

        internal static void ReleaseQuietly(IJSObjectReference reference) {
            _ = ReleaseAsync(reference);
        }

        private static async Task ReleaseAsync(IJSObjectReference reference) {
            try {
                await reference.DisposeAsync();
            } catch (JSDisconnectedException) {
            } catch (JSException) {
            }
        }

        private Task<IJSObjectReference> GetModuleAsync() {
            moduleTask ??= jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath).AsTask();
            return moduleTask;
        }

        private async Task<IronWindow> CreateWindowCoreAsync(IronWindowOptions options, Func<IronWindow, RenderFragment> contentFactory) {
            IronWindow window = new(this, options.Title);
            Register(window, contentFactory(window));
            try {
                IJSObjectReference api = await InvokeAsync<IJSObjectReference>(
                    "createWindow", window.HostId, options.ToJson(), window.ClosedCallback);
                window.Attach(api);
            } catch {
                window.MarkClosed();
                throw;
            }
            return window;
        }
    }
}
