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
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Editor.Commanding;
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Text.Outlining;
using RuntimeSpy.Text.Composition;
using RuntimeSpy.Text.Editor;

namespace RuntimeSpy.Text.Razor {
    /// <summary>
    /// Makes text views shown with CodeMirror, from the editor's composition.
    /// </summary>
    /// <remarks>
    /// Make one for the application, usually as a singleton service, and show the views it makes with
    /// <see cref="CodeMirrorEditor"/>:
    /// <code>
    /// TextEditorComposition composition = await TextEditorComposition.CreateAsync(assemblies);
    /// TextEditorHost host = new(composition);
    /// CodeMirrorTextView view = host.CreateTextView(buffer);
    /// </code>
    /// </remarks>
    public sealed class TextEditorHost {
        /// <summary>
        /// Creates the host.
        /// </summary>
        /// <param name="composition">The composition of the editor and its extensions.</param>
        public TextEditorHost(TextEditorComposition composition) {
            Composition = composition ?? throw new ArgumentNullException(nameof(composition));
            ViewFactory = composition.GetService<TextViewFactory>();
            Operations = composition.GetService<IEditorOperationsFactoryService>();
            Commands = composition.GetService<IEditorCommandHandlerServiceFactory>();
            Classifiers = composition.GetService<IViewClassifierAggregatorService>();
            Outlining = composition.GetService<IOutliningManagerService>();
            UndoProvider = TryGet<ITextBufferUndoManagerProvider>(composition);
            Clipboard = composition.GetService<IEditorOperationsFactoryService>() is EditorOperationsFactoryService ours ? ours.Clipboard : InMemoryEditorClipboard.Shared;
        }

        /// <summary>
        /// Gets the composition of the editor.
        /// </summary>
        public TextEditorComposition Composition { get; }

        /// <summary>
        /// Gets the factory that makes the views and tells listeners about them.
        /// </summary>
        public TextViewFactory ViewFactory { get; }

        /// <summary>
        /// Gets the factory of editor operations.
        /// </summary>
        public IEditorOperationsFactoryService Operations { get; }

        /// <summary>
        /// Gets the factory of command handler services.
        /// </summary>
        public IEditorCommandHandlerServiceFactory Commands { get; }

        /// <summary>
        /// Gets the service of view classifiers, which color the text.
        /// </summary>
        public IViewClassifierAggregatorService Classifiers { get; }

        /// <summary>
        /// Gets the service of outlining managers, which fold the text.
        /// </summary>
        public IOutliningManagerService Outlining { get; }

        /// <summary>
        /// Gets the provider of undo histories, if the composition has one.
        /// </summary>
        public ITextBufferUndoManagerProvider? UndoProvider { get; }

        /// <summary>
        /// Gets the clipboard the editor operations use.
        /// </summary>
        public IEditorClipboard Clipboard { get; }

        /// <summary>
        /// Creates a view of a buffer, to show with <see cref="CodeMirrorEditor"/>.
        /// </summary>
        /// <param name="textBuffer">The buffer.</param>
        /// <param name="roles">The roles of the view; <see cref="TextViewFactory.DefaultRoles"/> when <see langword="null"/>.</param>
        /// <param name="parentOptions">The options the view's options inherit from; the global options when <see langword="null"/>.</param>
        /// <returns>The view. Close it when done.</returns>
        public CodeMirrorTextView CreateTextView(ITextBuffer textBuffer, ITextViewRoleSet? roles = null, IEditorOptions? parentOptions = null) {
            return ViewFactory.CreateTextView(textBuffer, roles, parentOptions, (services, model, viewRoles, options) => new CodeMirrorTextView(this, services, model, viewRoles, options));
        }

        static T? TryGet<T>(TextEditorComposition composition) where T : class {
            try {
                return composition.GetService<T>();
            } catch (Exception) {
                return null;
            }
        }
    }
}
