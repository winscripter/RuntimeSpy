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
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Text.Projection;
using System;
using System.ComponentModel.Composition;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// The services every text view uses.
    /// </summary>
    [Export(typeof(TextViewServices))]
    public sealed class TextViewServices {
        /// <summary>
        /// Creates the services.
        /// </summary>
        /// <param name="bufferGraphFactory">Creates the buffer graphs of views.</param>
        /// <param name="optionsFactory">Gives views their options.</param>
        /// <param name="navigatorSelector">Gives the word navigation of buffers.</param>
        /// <param name="projectionFactory">Creates the elision buffers that outlining hides text in.</param>
        /// <param name="errorHandler">Receives exceptions of event handlers; <see cref="ExtensionErrorHandler.Default"/> when <see langword="null"/>.</param>
        [ImportingConstructor]
        public TextViewServices(
            IBufferGraphFactoryService bufferGraphFactory,
            IEditorOptionsFactoryService optionsFactory,
            ITextStructureNavigatorSelectorService navigatorSelector,
            IProjectionBufferFactoryService projectionFactory,
            [Import(AllowDefault = true)] IExtensionErrorHandler? errorHandler = null) {
            BufferGraphFactory = bufferGraphFactory ?? throw new ArgumentNullException(nameof(bufferGraphFactory));
            OptionsFactory = optionsFactory ?? throw new ArgumentNullException(nameof(optionsFactory));
            NavigatorSelector = navigatorSelector ?? throw new ArgumentNullException(nameof(navigatorSelector));
            ProjectionFactory = projectionFactory ?? throw new ArgumentNullException(nameof(projectionFactory));
            ErrorHandler = errorHandler ?? ExtensionErrorHandler.Default;
        }

        /// <summary>
        /// Gets the factory of buffer graphs.
        /// </summary>
        public IBufferGraphFactoryService BufferGraphFactory { get; }

        /// <summary>
        /// Gets the factory of editor options.
        /// </summary>
        public IEditorOptionsFactoryService OptionsFactory { get; }

        /// <summary>
        /// Gets the selector of text structure navigators.
        /// </summary>
        public ITextStructureNavigatorSelectorService NavigatorSelector { get; }

        /// <summary>
        /// Gets the factory of projection and elision buffers.
        /// </summary>
        public IProjectionBufferFactoryService ProjectionFactory { get; }

        /// <summary>
        /// Gets the handler of extension errors.
        /// </summary>
        public IExtensionErrorHandler ErrorHandler { get; }
    }
}
