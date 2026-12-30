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

using Microsoft.VisualStudio.Text;
using System;

namespace RuntimeSpy.Text {
    /// <summary>
    /// Receives the exceptions thrown by extensions, such as event handlers of a text buffer,
    /// so that one faulty extension does not break the others.
    /// </summary>
    public sealed class ExtensionErrorHandler : IExtensionErrorHandler2 {
        readonly Action<object?, Exception, bool>? onError;

        /// <summary>
        /// Creates a handler.
        /// </summary>
        /// <param name="onError">
        /// Called with the extension (often the event handler that threw), the exception, and whether
        /// the error should be reported to the user (<see langword="true"/>, from <see cref="HandleError"/>)
        /// or only logged (<see langword="false"/>, from <see cref="LogError"/>).
        /// When <see langword="null"/>, errors are written to the console's error stream.
        /// </param>
        public ExtensionErrorHandler(Action<object?, Exception, bool>? onError = null) {
            this.onError = onError;
        }

        /// <summary>
        /// Gets a handler that writes errors to the console's error stream.
        /// </summary>
        public static ExtensionErrorHandler Default { get; } = new();

        /// <summary>
        /// Handles an error that may be reported to the user.
        /// </summary>
        /// <param name="sender">The extension that threw, if known.</param>
        /// <param name="exception">The exception.</param>
        public void HandleError(object? sender, Exception exception) => Report(sender, exception, true);

        /// <summary>
        /// Logs an error without reporting it to the user.
        /// </summary>
        /// <param name="sender">The extension that threw, if known.</param>
        /// <param name="exception">The exception.</param>
        public void LogError(object? sender, Exception exception) => Report(sender, exception, false);

        void Report(object? sender, Exception exception, bool userVisible) {
            if (onError != null) {
                onError(sender, exception, userVisible);
                return;
            }
            string source = sender is Delegate d ? d.Method.DeclaringType?.FullName + "." + d.Method.Name : sender?.GetType().FullName ?? "unknown";
            Console.Error.WriteLine("[RuntimeSpy.Text] An extension (" + source + ") threw: " + exception);
        }
    }
}
