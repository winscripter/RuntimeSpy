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
using System.Threading;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// A modal "please wait" dialog with a progress bar and an optional Cancel button,
    /// like Visual Studio's threaded wait dialog. Start one with <see cref="IronRuntime.StartWaitDialog"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// As in Visual Studio, the dialog only appears once the work has taken longer than the
    /// show delay, so quick operations never flash a dialog. Disposing it closes it.
    /// <code>
    /// await using IronWaitDialog wait = iron.StartWaitDialog("RuntimeSpy",
    ///     new IronWaitDialogProgress("Loading solution...", IsCancelable: true, TotalSteps: files.Count));
    /// for (int i = 0; i &lt; files.Count; i++) {
    ///     wait.CancellationToken.ThrowIfCancellationRequested();
    ///     wait.Report(wait.Progress with { ProgressText = files[i], CurrentStep = i });
    ///     await LoadAsync(files[i], wait.CancellationToken);
    /// }
    /// </code>
    /// </para>
    /// <para>
    /// Cancel only requests cancellation through <see cref="CancellationToken"/>. The dialog stays
    /// open, showing "Cancelling...", until the work notices and the dialog is disposed.
    /// </para>
    /// <para>
    /// The dialog is modal and has no X button: it blocks the IDE until disposed. That makes it
    /// for the IDE's own work only. Never let a program running in the VM open one, or a program
    /// could lock the user out of the site. Use <see cref="IronMessageBox"/>-style plain windows for that.
    /// </para>
    /// </remarks>
    public sealed class IronWaitDialog : IProgress<IronWaitDialogProgress>, IAsyncDisposable {
        /// <summary>
        /// The show delay used when none is given, the same 2 seconds Visual Studio commonly uses.
        /// </summary>
        public static readonly TimeSpan DefaultShowDelay = TimeSpan.FromSeconds(2);

        private readonly IronRuntime runtime;
        private readonly CancellationTokenSource cancellation = new();
        private readonly CancellationTokenSource showDelay = new();
        private readonly Task showTask;
        private IronWindow? window;
        private bool changedStatusBar;
        private bool disposed;

        internal IronWaitDialog(IronRuntime runtime, string caption, IronWaitDialogProgress progress, TimeSpan delay) {
            this.runtime = runtime;
            Caption = caption;
            Progress = progress;
            UpdateStatusBar(null, progress);
            showTask = ShowAfterDelayAsync(delay);
        }

        /// <summary>
        /// Gets the window title.
        /// </summary>
        public string Caption { get; }

        /// <summary>
        /// Gets what the dialog currently shows.
        /// </summary>
        public IronWaitDialogProgress Progress { get; private set; }

        /// <summary>
        /// Gets a token that is canceled when the user clicks Cancel.
        /// </summary>
        public CancellationToken CancellationToken => cancellation.Token;

        /// <summary>
        /// Gets whether the user clicked Cancel.
        /// </summary>
        public bool IsCancellationRequested => cancellation.IsCancellationRequested;

        /// <summary>
        /// Gets whether the dialog is on screen. It is not during the show delay, nor after disposal.
        /// </summary>
        public bool IsVisible => window != null && !window.IsClosed;

        /// <summary>
        /// Raised when <see cref="Progress"/> or the cancellation state changes, so the view re-renders.
        /// </summary>
        internal event Action? Changed;

        /// <summary>
        /// Updates what the dialog shows. Does nothing once disposed.
        /// </summary>
        /// <param name="value">The new state.</param>
        public void Report(IronWaitDialogProgress value) {
            if (disposed) {
                return;
            }
            IronWaitDialogProgress previous = Progress;
            Progress = value;
            UpdateStatusBar(previous, value);
            Changed?.Invoke();
        }

        /// <summary>
        /// Closes the dialog, or makes sure it never appears if the show delay has not passed yet.
        /// </summary>
        public ValueTask DisposeAsync() {
            return CloseAsync(resetStatusBar: true);
        }

        internal bool IsDisposed => disposed;

        /// <summary>
        /// Closes a dialog that a newer one replaces (see <see cref="IronRuntime.StartWaitDialog"/>).
        /// The status bar is left alone, since the newer dialog may already have set it.
        /// </summary>
        internal void CloseReplaced() {
            _ = CloseReplacedAsync();
        }

        private async Task CloseReplacedAsync() {
            try {
                await CloseAsync(resetStatusBar: false);
            } catch (JSException) {
            }
        }

        private async ValueTask CloseAsync(bool resetStatusBar) {
            if (disposed) {
                return;
            }
            disposed = true;
            runtime.OnWaitDialogClosed(this);
            showDelay.Cancel();
            try {
                await showTask;
            } catch (JSException) {
                // Showing failed. There is nothing left to close.
            }
            if (window != null) {
                await window.CloseAsync();
                window = null;
            }
            if (resetStatusBar && changedStatusBar) {
                await runtime.StatusBar.SetTextAsync("Ready");
            }
        }

        /// <summary>
        /// Called by the view's Cancel button.
        /// </summary>
        internal void RequestCancel() {
            if (disposed || !Progress.IsCancelable || cancellation.IsCancellationRequested) {
                return;
            }
            cancellation.Cancel();
            Changed?.Invoke();
        }

        private async Task ShowAfterDelayAsync(TimeSpan delay) {
            if (delay > TimeSpan.Zero) {
                try {
                    await Task.Delay(delay, showDelay.Token);
                } catch (OperationCanceledException) {
                    return;
                }
            }
            if (disposed) {
                return;
            }
            IronWindowOptions options = new() {
                Title = Caption,
                IsModal = false,
                CanClose = false,
                SizeToContent = true
            };
            Dictionary<string, object?> parameters = new() {
                [nameof(IronWaitDialogView.Dialog)] = this
            };
            IronWindow created = await runtime.CreateWindowAsync<IronWaitDialogView>(options, parameters);
            if (disposed) {
                // Disposed while the window was being created.
                await created.CloseAsync();
                return;
            }
            window = created;
        }

        private void UpdateStatusBar(IronWaitDialogProgress? previous, IronWaitDialogProgress current) {
            if (current.StatusBarText != null && current.StatusBarText != previous?.StatusBarText) {
                changedStatusBar = true;
                _ = SetStatusBarQuietlyAsync(current.StatusBarText);
            }
        }

        private async Task SetStatusBarQuietlyAsync(string text) {
            try {
                await runtime.StatusBar.SetTextAsync(text);
            } catch (JSException) {
                // The status bar is cosmetic; never fail the work because of it.
            }
        }
    }
}
