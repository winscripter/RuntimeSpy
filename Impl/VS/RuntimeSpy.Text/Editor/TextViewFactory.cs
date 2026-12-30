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
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Projection;
using RuntimeSpy.Text.Buffers;
using RuntimeSpy.Text.Composition;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// Creates text views, whatever user interface shows them: makes their view models, and tells the
    /// creation and connection listeners about them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The view model comes from the <see cref="ITextViewModelProvider"/> of the closest content type, if one
    /// gives a model. Otherwise, a view with the <see cref="PredefinedTextViewRoles.Structured"/> role shows
    /// an elision buffer over its data buffer, so that outlining can hide text, and other views show the data
    /// buffer itself.
    /// </para>
    /// <para>
    /// Creation listeners and connection listeners apply by <c>[ContentType]</c> and <c>[TextViewRole]</c>.
    /// Connection listeners hear about the buffers of the view's buffer graph when the view is created, when
    /// buffers join or leave the graph or change content type, and when the view closes.
    /// </para>
    /// </remarks>
    [Export(typeof(TextViewFactory))]
    public sealed class TextViewFactory {
        readonly List<Lazy<ITextViewModelProvider, IProviderMetadata>> modelProviders;
        readonly List<Lazy<ITextViewCreationListener, IProviderMetadata>> creationListeners;
        readonly List<Lazy<ITextViewConnectionListener, IProviderMetadata>> connectionListeners;

        /// <summary>
        /// Creates the factory.
        /// </summary>
        /// <param name="services">The services the views use.</param>
        /// <param name="viewModelProviders">The view model providers, with their metadata.</param>
        /// <param name="textViewCreationListeners">The creation listeners, with their metadata.</param>
        /// <param name="textViewConnectionListeners">The connection listeners, with their metadata.</param>
        [ImportingConstructor]
        public TextViewFactory(
            TextViewServices services,
            [ImportMany] IEnumerable<Lazy<ITextViewModelProvider, IProviderMetadata>> viewModelProviders,
            [ImportMany] IEnumerable<Lazy<ITextViewCreationListener, IProviderMetadata>> textViewCreationListeners,
            [ImportMany] IEnumerable<Lazy<ITextViewConnectionListener, IProviderMetadata>> textViewConnectionListeners) {
            Services = services ?? throw new ArgumentNullException(nameof(services));
            modelProviders = viewModelProviders.ToList();
            creationListeners = ExtensionSelection.Order(textViewCreationListeners).ToList();
            connectionListeners = ExtensionSelection.Order(textViewConnectionListeners).ToList();
        }

        /// <summary>
        /// Gets the services the views use.
        /// </summary>
        public TextViewServices Services { get; }

        /// <summary>
        /// Gets the roles a view has when none are given: <see cref="TextViewRoleSet.Default"/>.
        /// </summary>
        public ITextViewRoleSet DefaultRoles => TextViewRoleSet.Default;

        /// <summary>
        /// Creates a set of roles.
        /// </summary>
        /// <param name="roles">The roles.</param>
        /// <returns>The set.</returns>
        public ITextViewRoleSet CreateTextViewRoleSet(params string[] roles) => new TextViewRoleSet(roles ?? Array.Empty<string>());

        /// <summary>
        /// Creates a set of roles.
        /// </summary>
        /// <param name="roles">The roles.</param>
        /// <returns>The set.</returns>
        public ITextViewRoleSet CreateTextViewRoleSet(IEnumerable<string> roles) => new TextViewRoleSet(roles ?? Array.Empty<string>());

        /// <summary>
        /// Makes the view model of a view.
        /// </summary>
        /// <param name="dataModel">The data the view shows.</param>
        /// <param name="roles">The roles of the view.</param>
        /// <returns>The view model.</returns>
        public ITextViewModel CreateTextViewModel(ITextDataModel dataModel, ITextViewRoleSet roles) {
            Requires.NotNull(dataModel, nameof(dataModel));
            Requires.NotNull(roles, nameof(roles));
            foreach (Lazy<ITextViewModelProvider, IProviderMetadata> provider in ExtensionSelection.Applicable(modelProviders, dataModel.ContentType)
                .OrderBy(p => ExtensionSelection.Match(p.Metadata, dataModel.ContentType))) {
                if (!RolesApply(provider.Metadata, roles)) {
                    continue;
                }
                try {
                    ITextViewModel? model = provider.Value.CreateTextViewModel(dataModel, roles);
                    if (model != null) {
                        return model;
                    }
                } catch (Exception e) {
                    Services.ErrorHandler.HandleError(provider, e);
                }
            }
            ITextBuffer data = dataModel.DataBuffer;
            if (roles.Contains(PredefinedTextViewRoles.Structured)) {
                ITextSnapshot snapshot = data.CurrentSnapshot;
                IElisionBuffer elision = Services.ProjectionFactory.CreateElisionBuffer(
                    null, new NormalizedSnapshotSpanCollection(new SnapshotSpan(snapshot, 0, snapshot.Length)), ElisionBufferOptions.None);
                return new TextViewModel(dataModel, data, elision);
            }
            return new TextViewModel(dataModel, data, data);
        }

        /// <summary>
        /// Creates a view of a buffer.
        /// </summary>
        /// <typeparam name="TView">The view of the user interface.</typeparam>
        /// <param name="textBuffer">The buffer.</param>
        /// <param name="roles">The roles of the view; <see cref="DefaultRoles"/> when <see langword="null"/>.</param>
        /// <param name="parentOptions">The options the view's options inherit from; the global options when <see langword="null"/>.</param>
        /// <param name="construct">Constructs the view from the services and its view model.</param>
        /// <returns>The view, which the listeners have been told about.</returns>
        public TView CreateTextView<TView>(ITextBuffer textBuffer, ITextViewRoleSet? roles, IEditorOptions? parentOptions, Func<TextViewServices, ITextViewModel, ITextViewRoleSet, IEditorOptions?, TView> construct) where TView : TextViewBase {
            Requires.NotNull(textBuffer, nameof(textBuffer));
            return CreateTextView(new TextDataModel(textBuffer), roles, parentOptions, construct);
        }

        /// <summary>
        /// Creates a view of a data model.
        /// </summary>
        /// <typeparam name="TView">The view of the user interface.</typeparam>
        /// <param name="dataModel">The data the view shows.</param>
        /// <param name="roles">The roles of the view; <see cref="DefaultRoles"/> when <see langword="null"/>.</param>
        /// <param name="parentOptions">The options the view's options inherit from; the global options when <see langword="null"/>.</param>
        /// <param name="construct">Constructs the view from the services and its view model.</param>
        /// <returns>The view, which the listeners have been told about.</returns>
        public TView CreateTextView<TView>(ITextDataModel dataModel, ITextViewRoleSet? roles, IEditorOptions? parentOptions, Func<TextViewServices, ITextViewModel, ITextViewRoleSet, IEditorOptions?, TView> construct) where TView : TextViewBase {
            Requires.NotNull(dataModel, nameof(dataModel));
            Requires.NotNull(construct, nameof(construct));
            ITextViewRoleSet viewRoles = roles ?? DefaultRoles;
            ITextViewModel model = CreateTextViewModel(dataModel, viewRoles);
            TView view = construct(Services, model, viewRoles, parentOptions);
            Attach(view);
            return view;
        }

        /// <summary>
        /// Tells the listeners about a view that was made without <see cref="CreateTextView{TView}(ITextDataModel, ITextViewRoleSet?, IEditorOptions?, Func{TextViewServices, ITextViewModel, ITextViewRoleSet, IEditorOptions?, TView})"/>.
        /// </summary>
        /// <param name="view">The view.</param>
        public void Attach(ITextView view) {
            Requires.NotNull(view, nameof(view));
            ConnectionTracker tracker = new(this, view);
            tracker.Connect(view.BufferGraph.GetTextBuffers(_ => true), ConnectionReason.TextViewLifetime);
            foreach (Lazy<ITextViewCreationListener, IProviderMetadata> listener in creationListeners) {
                if (ExtensionSelection.Match(listener.Metadata, view.TextDataModel.ContentType) < 0 || !RolesApply(listener.Metadata, view.Roles)) {
                    continue;
                }
                try {
                    listener.Value.TextViewCreated(view);
                } catch (Exception e) {
                    Services.ErrorHandler.HandleError(listener, e);
                }
            }
        }

        static bool RolesApply(IProviderMetadata metadata, ITextViewRoleSet roles) {
            IEnumerable<string>? wanted = metadata.TextViewRoles;
            return wanted == null || !wanted.Any() || roles.ContainsAny(wanted);
        }

        /// <summary>
        /// Tells the connection listeners of a view about its buffers, for as long as the view is open.
        /// </summary>
        sealed class ConnectionTracker {
            readonly TextViewFactory factory;
            readonly ITextView view;

            public ConnectionTracker(TextViewFactory factory, ITextView view) {
                this.factory = factory;
                this.view = view;
                view.BufferGraph.GraphBuffersChanged += OnGraphBuffersChanged;
                view.BufferGraph.GraphBufferContentTypeChanged += OnContentTypeChanged;
                view.Closed += OnClosed;
            }

            public void Connect(IEnumerable<ITextBuffer> buffers, ConnectionReason reason) => Notify(buffers, reason, connect: true, contentTypeOverride: null);

            void Notify(IEnumerable<ITextBuffer> buffers, ConnectionReason reason, bool connect, Microsoft.VisualStudio.Utilities.IContentType? contentTypeOverride) {
                List<ITextBuffer> list = buffers.ToList();
                if (list.Count == 0) {
                    return;
                }
                foreach (Lazy<ITextViewConnectionListener, IProviderMetadata> listener in factory.connectionListeners) {
                    if (!RolesApply(listener.Metadata, view.Roles)) {
                        continue;
                    }
                    List<ITextBuffer> matching = list.Where(b => ExtensionSelection.Match(listener.Metadata, contentTypeOverride ?? b.ContentType) >= 0).ToList();
                    if (matching.Count == 0) {
                        continue;
                    }
                    try {
                        if (connect) {
                            listener.Value.SubjectBuffersConnected(view, reason, matching);
                        } else {
                            listener.Value.SubjectBuffersDisconnected(view, reason, matching);
                        }
                    } catch (Exception e) {
                        factory.Services.ErrorHandler.HandleError(listener, e);
                    }
                }
            }

            void OnGraphBuffersChanged(object? sender, GraphBuffersChangedEventArgs e) {
                Notify(e.RemovedBuffers, ConnectionReason.BufferGraphChange, connect: false, null);
                Notify(e.AddedBuffers, ConnectionReason.BufferGraphChange, connect: true, null);
            }

            void OnContentTypeChanged(object? sender, GraphBufferContentTypeChangedEventArgs e) {
                ITextBuffer[] buffer = { e.TextBuffer };
                Notify(buffer, ConnectionReason.ContentTypeChange, connect: false, e.BeforeContentType);
                Notify(buffer, ConnectionReason.ContentTypeChange, connect: true, e.AfterContentType);
            }

            void OnClosed(object? sender, EventArgs e) {
                view.Closed -= OnClosed;
                view.BufferGraph.GraphBuffersChanged -= OnGraphBuffersChanged;
                view.BufferGraph.GraphBufferContentTypeChanged -= OnContentTypeChanged;
                Notify(view.BufferGraph.GetTextBuffers(_ => true), ConnectionReason.TextViewLifetime, connect: false, null);
            }
        }
    }
}
