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
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// Shows a message box in the iron shell, like WinForms' <c>MessageBox</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Unlike WinForms, the box is an ordinary floating window, not a modal one: the rest of
    /// the IDE stays usable while it is open. A program that shows message boxes in a loop
    /// would otherwise lock the user out of the whole site.
    /// </para>
    /// <para>
    /// The browser cannot block a thread while waiting for the user, so every method is
    /// asynchronous and its task completes with the button the user picked:
    /// <code>
    /// IronDialogResult r = await IronMessageBox.ShowAsync(
    ///     "Save changes to Program.cs?", "RuntimeSpy",
    ///     IronMessageBoxButtons.YesNoCancel, IronMessageBoxIcon.Question);
    /// </code>
    /// </para>
    /// <para>
    /// As in WinForms, Escape and the X button pick Cancel when there is a Cancel button
    /// (OK for <see cref="IronMessageBoxButtons.OK"/>). With <see cref="IronMessageBoxButtons.YesNo"/>
    /// and <see cref="IronMessageBoxButtons.AbortRetryIgnore"/> the box has no X button, and Escape does nothing.
    /// </para>
    /// <para>
    /// The static methods use <see cref="IronRuntime.Current"/>, the runtime that was last started.
    /// To use a specific runtime, call <see cref="IronRuntime.ShowMessageBoxAsync"/>.
    /// </para>
    /// </remarks>
    public static class IronMessageBox {
        /// <summary>
        /// Shows a message box with an OK button.
        /// </summary>
        /// <param name="text">The message. Line breaks are kept.</param>
        /// <returns>The button the user picked.</returns>
        public static Task<IronDialogResult> ShowAsync(string text) {
            return ShowAsync(text, "");
        }

        /// <summary>
        /// Shows a message box with an OK button.
        /// </summary>
        /// <param name="text">The message. Line breaks are kept.</param>
        /// <param name="caption">The window title.</param>
        /// <returns>The button the user picked.</returns>
        public static Task<IronDialogResult> ShowAsync(string text, string caption) {
            return ShowAsync(text, caption, IronMessageBoxButtons.OK);
        }

        /// <summary>
        /// Shows a message box.
        /// </summary>
        /// <param name="text">The message. Line breaks are kept.</param>
        /// <param name="caption">The window title.</param>
        /// <param name="buttons">The buttons to show.</param>
        /// <returns>The button the user picked.</returns>
        public static Task<IronDialogResult> ShowAsync(string text, string caption, IronMessageBoxButtons buttons) {
            return ShowAsync(text, caption, buttons, IronMessageBoxIcon.None);
        }

        /// <summary>
        /// Shows a message box.
        /// </summary>
        /// <param name="text">The message. Line breaks are kept.</param>
        /// <param name="caption">The window title.</param>
        /// <param name="buttons">The buttons to show.</param>
        /// <param name="icon">The icon to show.</param>
        /// <returns>The button the user picked.</returns>
        public static Task<IronDialogResult> ShowAsync(string text, string caption, IronMessageBoxButtons buttons, IronMessageBoxIcon icon) {
            return ShowAsync(text, caption, buttons, icon, IronMessageBoxDefaultButton.Button1);
        }

        /// <summary>
        /// Shows a message box.
        /// </summary>
        /// <param name="text">The message. Line breaks are kept.</param>
        /// <param name="caption">The window title.</param>
        /// <param name="buttons">The buttons to show.</param>
        /// <param name="icon">The icon to show.</param>
        /// <param name="defaultButton">The button that has the focus at first, so that Enter presses it.</param>
        /// <returns>The button the user picked.</returns>
        /// <exception cref="InvalidOperationException">No <see cref="IronRuntime"/> was started yet.</exception>
        public static Task<IronDialogResult> ShowAsync(
            string text,
            string caption,
            IronMessageBoxButtons buttons,
            IronMessageBoxIcon icon,
            IronMessageBoxDefaultButton defaultButton) {
            IronRuntime? runtime = IronRuntime.Current;
            if (runtime == null) {
                throw new InvalidOperationException("IronMessageBox needs a started IronRuntime. Call IronRuntime.StartAsync first.");
            }
            return runtime.ShowMessageBoxAsync(text, caption, buttons, icon, defaultButton);
        }

        internal static async Task<IronDialogResult> ShowCoreAsync(
            IronRuntime runtime,
            string text,
            string caption,
            IronMessageBoxButtons buttons,
            IronMessageBoxIcon icon,
            IronMessageBoxDefaultButton defaultButton,
            ClassicTheme theme) {
            IronDialogResult cancelResult = GetCancelResult(buttons);
            TaskCompletionSource<IronDialogResult> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Action<IronDialogResult> onResult = r => result.TrySetResult(r);

            IronWindowOptions options = new() {
                Title = caption,
                // Deliberately not modal, see the remarks on this class.
                CanMinimize = false,
                CanMaximize = false,
                CanClose = cancelResult != IronDialogResult.None,
                SizeToContent = true
            };
            Dictionary<string, object?> parameters = new() {
                [nameof(IronMessageBoxView.Text)] = text,
                [nameof(IronMessageBoxView.Buttons)] = buttons,
                [nameof(IronMessageBoxView.Icon)] = icon,
                [nameof(IronMessageBoxView.DefaultButton)] = defaultButton,
                [nameof(IronMessageBoxView.OnResult)] = onResult
            };

            IronWindow window = await runtime.CreateWindowAsync<IronMessageBoxView>(options, parameters);
            // The X button. A button click sets the result before closing, so this is a no-op then.
            window.Closed += (_, _) => result.TrySetResult(cancelResult);
            if (window.IsClosed) {
                result.TrySetResult(cancelResult);
            }

            var soundServer = SoundServer.Binding.SoundServer.Instance;
            if (soundServer.Settings.IsEnabled && soundServer.Settings.Target is not null) {
                await soundServer.TryPlayAsync((int)theme, icon switch {
                    IronMessageBoxIcon.Error => "error",
                    IronMessageBoxIcon.Warning => "warning",
                    IronMessageBoxIcon.Information => "info",
                    _ => null
                });
            }

            return await result.Task;
        }

        internal static IronDialogResult[] GetResults(IronMessageBoxButtons buttons) {
            return buttons switch {
                IronMessageBoxButtons.OKCancel => new[] { IronDialogResult.OK, IronDialogResult.Cancel },
                IronMessageBoxButtons.AbortRetryIgnore => new[] { IronDialogResult.Abort, IronDialogResult.Retry, IronDialogResult.Ignore },
                IronMessageBoxButtons.YesNoCancel => new[] { IronDialogResult.Yes, IronDialogResult.No, IronDialogResult.Cancel },
                IronMessageBoxButtons.YesNo => new[] { IronDialogResult.Yes, IronDialogResult.No },
                IronMessageBoxButtons.RetryCancel => new[] { IronDialogResult.Retry, IronDialogResult.Cancel },
                IronMessageBoxButtons.CancelTryContinue => new[] { IronDialogResult.Cancel, IronDialogResult.TryAgain, IronDialogResult.Continue },
                _ => new[] { IronDialogResult.OK }
            };
        }

        /// <summary>
        /// Gets what Escape and the X button pick, or <see cref="IronDialogResult.None"/> if the box
        /// cannot be dismissed without picking a button.
        /// </summary>
        internal static IronDialogResult GetCancelResult(IronMessageBoxButtons buttons) {
            return buttons switch {
                IronMessageBoxButtons.OK => IronDialogResult.OK,
                IronMessageBoxButtons.AbortRetryIgnore => IronDialogResult.None,
                IronMessageBoxButtons.YesNo => IronDialogResult.None,
                _ => IronDialogResult.Cancel
            };
        }

        internal static string GetLabel(IronDialogResult result) {
            return result switch {
                IronDialogResult.OK => "OK",
                IronDialogResult.Cancel => "Cancel",
                IronDialogResult.Abort => "Abort",
                IronDialogResult.Retry => "Retry",
                IronDialogResult.Ignore => "Ignore",
                IronDialogResult.Yes => "Yes",
                IronDialogResult.No => "No",
                IronDialogResult.TryAgain => "Try Again",
                IronDialogResult.Continue => "Continue",
                _ => result.ToString()
            };
        }
    }
}
