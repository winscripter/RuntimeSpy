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

using Microsoft;
using Microsoft.VisualStudio.Utilities;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Threading;

namespace RuntimeSpy.Text.Commanding {
    /// <summary>
    /// Runs operations on the user interface thread, right away and without a wait dialog.
    /// </summary>
    /// <remarks>
    /// The editor runs in one thread with no dialogs that wait, so an operation runs to its end in the call;
    /// it is canceled only if it cancels itself through <see cref="UIThreadOperationContext.Cancel"/>.
    /// </remarks>
    [Export(typeof(IUIThreadOperationExecutor))]
    public sealed class UIThreadOperationExecutor : IUIThreadOperationExecutor {
        /// <inheritdoc/>
        public IUIThreadOperationContext BeginExecute(string? title, string defaultDescription, bool allowCancellation, bool showProgress) {
            return new UIThreadOperationContext(defaultDescription, allowCancellation);
        }

        /// <inheritdoc/>
        public IUIThreadOperationContext BeginExecute(UIThreadOperationExecutionOptions executionOptions) {
            Requires.NotNull(executionOptions, nameof(executionOptions));
            return new UIThreadOperationContext(executionOptions.DefaultDescription, executionOptions.AllowCancellation);
        }

        /// <inheritdoc/>
        public UIThreadOperationStatus Execute(string? title, string defaultDescription, bool allowCancellation, bool showProgress, Action<IUIThreadOperationContext> action) {
            Requires.NotNull(action, nameof(action));
            using UIThreadOperationContext context = new(defaultDescription, allowCancellation);
            return Run(context, action);
        }

        /// <inheritdoc/>
        public UIThreadOperationStatus Execute(UIThreadOperationExecutionOptions executionOptions, Action<IUIThreadOperationContext> action) {
            Requires.NotNull(executionOptions, nameof(executionOptions));
            Requires.NotNull(action, nameof(action));
            using UIThreadOperationContext context = new(executionOptions.DefaultDescription, executionOptions.AllowCancellation);
            return Run(context, action);
        }

        static UIThreadOperationStatus Run(UIThreadOperationContext context, Action<IUIThreadOperationContext> action) {
            try {
                action(context);
            } catch (OperationCanceledException) when (context.UserCancellationToken.IsCancellationRequested) {
                return UIThreadOperationStatus.Canceled;
            }
            return context.UserCancellationToken.IsCancellationRequested ? UIThreadOperationStatus.Canceled : UIThreadOperationStatus.Completed;
        }
    }

    /// <summary>
    /// The context of an operation on the user interface thread: its description, cancellation and scopes.
    /// </summary>
    public sealed class UIThreadOperationContext : IUIThreadOperationContext {
        readonly CancellationTokenSource cancellation = new();
        readonly List<Scope> scopes = new();
        readonly string defaultDescription;
        readonly bool defaultAllowCancellation;

        /// <summary>
        /// Creates a context.
        /// </summary>
        /// <param name="description">The description when no scope has one.</param>
        /// <param name="allowCancellation">Whether the operation can be canceled.</param>
        public UIThreadOperationContext(string? description = null, bool allowCancellation = true) {
            defaultDescription = description ?? string.Empty;
            defaultAllowCancellation = allowCancellation;
        }

        /// <inheritdoc/>
        public CancellationToken UserCancellationToken => cancellation.Token;

        /// <inheritdoc/>
        public bool AllowCancellation => scopes.Count == 0 ? defaultAllowCancellation : scopes.All(s => s.AllowCancellation);

        /// <inheritdoc/>
        public string Description => scopes.LastOrDefault(s => !string.IsNullOrEmpty(s.Description))?.Description ?? defaultDescription;

        /// <inheritdoc/>
        public IEnumerable<IUIThreadOperationScope> Scopes => scopes.ToList();

        /// <inheritdoc/>
        public PropertyCollection Properties { get; } = new();

        /// <inheritdoc/>
        public IUIThreadOperationScope AddScope(bool allowCancellation, string description) {
            Scope scope = new(this, allowCancellation, description);
            scopes.Add(scope);
            return scope;
        }

        /// <inheritdoc/>
        public void TakeOwnership() {
        }

        /// <summary>
        /// Cancels the operation, if cancellation is allowed.
        /// </summary>
        public void Cancel() {
            if (AllowCancellation) {
                cancellation.Cancel();
            }
        }

        /// <inheritdoc/>
        public void Dispose() {
            cancellation.Dispose();
        }

        sealed class Scope : IUIThreadOperationScope {
            readonly UIThreadOperationContext owner;

            public Scope(UIThreadOperationContext owner, bool allowCancellation, string description) {
                this.owner = owner;
                AllowCancellation = allowCancellation;
                Description = description;
                Progress = new Progress<ProgressInfo>();
            }

            public bool AllowCancellation { get; set; }

            public string Description { get; set; }

            public IUIThreadOperationContext Context => owner;

            public IProgress<ProgressInfo> Progress { get; }

            public void Dispose() => owner.scopes.Remove(this);
        }
    }
}
