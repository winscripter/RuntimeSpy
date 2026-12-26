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
using Microsoft.VisualStudio.Commanding;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Editor.Commanding;
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Composition;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;

namespace RuntimeSpy.Text.Commanding {
    /// <summary>
    /// Gives text views their command handler services.
    /// </summary>
    /// <remarks>
    /// Command handlers are exported as in Visual Studio: <c>[Export(typeof(ICommandHandler))]</c> with
    /// <c>[Name]</c>, <c>[ContentType]</c>, <c>[TextViewRole]</c> and <c>[Order]</c>. The buffers a command goes to
    /// come from the <see cref="ICommandingTextBufferResolverProvider"/> of the content type of the view's edit
    /// buffer, or else are the buffers under the caret, the edit buffer first.
    /// </remarks>
    [Export(typeof(IEditorCommandHandlerServiceFactory))]
    public sealed class EditorCommandHandlerServiceFactory : IEditorCommandHandlerServiceFactory {
        readonly List<Lazy<ICommandHandler, IProviderMetadata>> handlers;
        readonly List<Lazy<ICommandingTextBufferResolverProvider, IProviderMetadata>> resolvers;

        /// <summary>
        /// Creates the factory.
        /// </summary>
        /// <param name="commandHandlers">The command handlers, with their metadata.</param>
        /// <param name="bufferResolvers">The buffer resolver providers, with their metadata.</param>
        /// <param name="operationExecutor">Gives commands their execution context; a <see cref="UIThreadOperationExecutor"/> when <see langword="null"/>.</param>
        /// <param name="errorHandler">Receives the exceptions thrown by handlers; <see cref="ExtensionErrorHandler.Default"/> when <see langword="null"/>.</param>
        [ImportingConstructor]
        public EditorCommandHandlerServiceFactory(
            [ImportMany] IEnumerable<Lazy<ICommandHandler, IProviderMetadata>> commandHandlers,
            [ImportMany] IEnumerable<Lazy<ICommandingTextBufferResolverProvider, IProviderMetadata>> bufferResolvers,
            [Import(AllowDefault = true)] IUIThreadOperationExecutor? operationExecutor = null,
            [Import(AllowDefault = true)] IExtensionErrorHandler? errorHandler = null) {
            Requires.NotNull(commandHandlers, nameof(commandHandlers));
            Requires.NotNull(bufferResolvers, nameof(bufferResolvers));
            handlers = ExtensionSelection.Order(commandHandlers).ToList();
            resolvers = bufferResolvers.ToList();
            OperationExecutor = operationExecutor ?? new UIThreadOperationExecutor();
            ErrorHandler = errorHandler ?? ExtensionErrorHandler.Default;
        }

        internal IUIThreadOperationExecutor OperationExecutor { get; }

        internal IExtensionErrorHandler ErrorHandler { get; }

        /// <summary>
        /// Gets the command handler service of a view.
        /// </summary>
        /// <param name="textView">The view.</param>
        /// <returns>The service, which sends commands to the buffers under the caret.</returns>
        public IEditorCommandHandlerService GetService(ITextView textView) => GetService(textView, null);

        /// <summary>
        /// Gets the command handler service of a view that sends commands to one buffer.
        /// </summary>
        /// <param name="textView">The view.</param>
        /// <param name="subjectBuffer">The buffer, or <see langword="null"/> for the buffers under the caret.</param>
        /// <returns>The service.</returns>
        public IEditorCommandHandlerService GetService(ITextView textView, ITextBuffer? subjectBuffer) {
            Requires.NotNull(textView, nameof(textView));
            ICommandingTextBufferResolver resolver = subjectBuffer != null ? new FixedBufferResolver(subjectBuffer) : CreateResolver(textView);
            return new EditorCommandHandlerService(this, textView, resolver);
        }

        /// <summary>
        /// Gets the handlers that apply to a buffer of a view, in order.
        /// </summary>
        internal IEnumerable<Lazy<ICommandHandler, IProviderMetadata>> HandlersFor(ITextView view, ITextBuffer buffer) {
            foreach (Lazy<ICommandHandler, IProviderMetadata> handler in handlers) {
                if (ExtensionSelection.Match(handler.Metadata, buffer.ContentType) < 0) {
                    continue;
                }
                IEnumerable<string>? roles = handler.Metadata.TextViewRoles;
                if (roles != null && roles.Any() && !view.Roles.ContainsAny(roles)) {
                    continue;
                }
                yield return handler;
            }
        }

        ICommandingTextBufferResolver CreateResolver(ITextView view) {
            Lazy<ICommandingTextBufferResolverProvider, IProviderMetadata>? provider = ExtensionSelection.Closest(resolvers, view.TextBuffer.ContentType);
            if (provider != null) {
                try {
                    ICommandingTextBufferResolver? resolver = provider.Value.CreateResolver(view);
                    if (resolver != null) {
                        return resolver;
                    }
                } catch (Exception e) {
                    ErrorHandler.HandleError(provider, e);
                }
            }
            return new CaretBufferResolver(view);
        }

        sealed class FixedBufferResolver : ICommandingTextBufferResolver {
            readonly ITextBuffer buffer;

            public FixedBufferResolver(ITextBuffer buffer) {
                this.buffer = buffer;
            }

            public IEnumerable<ITextBuffer> ResolveBuffersForCommand<TArgs>() where TArgs : EditorCommandArgs => new[] { buffer };
        }
    }

    /// <summary>
    /// Sends commands to the buffers under a view's caret: the edit buffer, then the buffers it is projected from.
    /// </summary>
    public sealed class CaretBufferResolver : ICommandingTextBufferResolver {
        readonly ITextView view;

        /// <summary>
        /// Creates the resolver.
        /// </summary>
        /// <param name="view">The view.</param>
        public CaretBufferResolver(ITextView view) {
            this.view = view ?? throw new ArgumentNullException(nameof(view));
        }

        /// <inheritdoc/>
        public IEnumerable<ITextBuffer> ResolveBuffersForCommand<TArgs>() where TArgs : EditorCommandArgs {
            SnapshotPoint caret = view.Caret.Position.BufferPosition;
            List<ITextBuffer> result = new() { view.TextBuffer };
            foreach (ITextBuffer buffer in view.BufferGraph.GetTextBuffers(b => !ReferenceEquals(b, view.TextBuffer) && !ReferenceEquals(b, view.TextViewModel.VisualBuffer))) {
                if (view.BufferGraph.MapDownToBuffer(caret, PointTrackingMode.Positive, buffer, PositionAffinity.Successor).HasValue) {
                    result.Add(buffer);
                }
            }
            return result;
        }
    }

    /// <summary>
    /// Runs the command handlers of a view's buffers, in a chain that ends in the caller's own handling.
    /// </summary>
    /// <remarks>
    /// For each buffer the resolver gives, the handlers of its content type run in order: a simple handler
    /// passes the command on by returning <see langword="false"/>, a chained one by calling its next handler.
    /// After the last handler comes the caller's <c>nextCommandHandler</c>. A handler that throws is reported
    /// and passed over.
    /// </remarks>
    sealed class EditorCommandHandlerService : IEditorCommandHandlerService {
        readonly EditorCommandHandlerServiceFactory factory;
        readonly ITextView view;
        readonly ICommandingTextBufferResolver resolver;

        public EditorCommandHandlerService(EditorCommandHandlerServiceFactory factory, ITextView view, ICommandingTextBufferResolver resolver) {
            this.factory = factory;
            this.view = view;
            this.resolver = resolver;
        }

        public CommandState GetCommandState<T>(Func<ITextView, ITextBuffer, T?> argsFactory, Func<CommandState>? nextCommandHandler) where T : EditorCommandArgs {
            Requires.NotNull(argsFactory, nameof(argsFactory));
            if (view.IsClosed) {
                return CommandState.Unavailable;
            }
            List<(object Handler, T Args)> chain = Chain(argsFactory);
            return State(chain, 0, nextCommandHandler);
        }

        public void Execute<T>(Func<ITextView, ITextBuffer, T?> argsFactory, Action? nextCommandHandler) where T : EditorCommandArgs {
            Requires.NotNull(argsFactory, nameof(argsFactory));
            if (view.IsClosed) {
                return;
            }
            List<(object Handler, T Args)> chain = Chain(argsFactory);
            if (chain.Count == 0) {
                nextCommandHandler?.Invoke();
                return;
            }
            using IUIThreadOperationContext operation = factory.OperationExecutor.BeginExecute(null, string.Empty, allowCancellation: true, showProgress: false);
            CommandExecutionContext context = new(operation);
            Run(chain, 0, nextCommandHandler, context);
        }

        List<(object Handler, T Args)> Chain<T>(Func<ITextView, ITextBuffer, T?> argsFactory) where T : EditorCommandArgs {
            List<(object, T)> chain = new();
            foreach (ITextBuffer buffer in resolver.ResolveBuffersForCommand<T>()) {
                T? args = null;
                foreach (Lazy<ICommandHandler, IProviderMetadata> lazy in factory.HandlersFor(view, buffer)) {
                    object handler;
                    try {
                        handler = lazy.Value;
                    } catch (Exception e) {
                        factory.ErrorHandler.HandleError(lazy, e);
                        continue;
                    }
                    if (handler is not ICommandHandler<T> && handler is not IChainedCommandHandler<T>) {
                        continue;
                    }
                    args ??= argsFactory(view, buffer);
                    if (args == null) {
                        break;
                    }
                    chain.Add((handler, args));
                }
            }
            return chain;
        }

        CommandState State<T>(List<(object Handler, T Args)> chain, int index, Func<CommandState>? last) where T : EditorCommandArgs {
            if (index >= chain.Count) {
                return last?.Invoke() ?? CommandState.Unspecified;
            }
            (object handler, T args) = chain[index];
            try {
                if (handler is IChainedCommandHandler<T> chained) {
                    return chained.GetCommandState(args, () => State(chain, index + 1, last));
                }
                CommandState state = ((ICommandHandler<T>)handler).GetCommandState(args);
                if (state.IsUnspecified) {
                    return State(chain, index + 1, last);
                }
                return state;
            } catch (Exception e) {
                factory.ErrorHandler.HandleError(handler, e);
                return State(chain, index + 1, last);
            }
        }

        void Run<T>(List<(object Handler, T Args)> chain, int index, Action? last, CommandExecutionContext context) where T : EditorCommandArgs {
            if (index >= chain.Count) {
                last?.Invoke();
                return;
            }
            if (context.OperationContext.UserCancellationToken.IsCancellationRequested) {
                return;
            }
            (object handler, T args) = chain[index];
            bool passed = false;
            void Next() {
                if (!passed) {
                    passed = true;
                    Run(chain, index + 1, last, context);
                }
            }
            try {
                if (handler is IChainedCommandHandler<T> chained) {
                    chained.ExecuteCommand(args, Next, context);
                    return;
                }
                if (!((ICommandHandler<T>)handler).ExecuteCommand(args, context)) {
                    Next();
                }
            } catch (OperationCanceledException) when (context.OperationContext.UserCancellationToken.IsCancellationRequested) {
            } catch (Exception e) {
                factory.ErrorHandler.HandleError(handler, e);
                Next();
            }
        }
    }
}
