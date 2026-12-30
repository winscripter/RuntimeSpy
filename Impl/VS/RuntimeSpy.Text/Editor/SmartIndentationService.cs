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
using RuntimeSpy.Text.Composition;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// Asks the smart indenter of a view's content type how far to indent a line.
    /// </summary>
    /// <remarks>
    /// Indenters are exported as in Visual Studio, with <c>[ContentType]</c>; the one of the closest content
    /// type is used, and is kept in the view's properties until the view closes.
    /// </remarks>
    [Export(typeof(ISmartIndentationService))]
    public sealed class SmartIndentationService : ISmartIndentationService {
        readonly List<Lazy<ISmartIndentProvider, IProviderMetadata>> providers;
        readonly IExtensionErrorHandler errorHandler;

        /// <summary>
        /// Creates the service.
        /// </summary>
        /// <param name="smartIndentProviders">The indenter providers, with their metadata.</param>
        /// <param name="errorHandler">Receives the exceptions thrown by indenters; <see cref="ExtensionErrorHandler.Default"/> when <see langword="null"/>.</param>
        [ImportingConstructor]
        public SmartIndentationService(
            [ImportMany] IEnumerable<Lazy<ISmartIndentProvider, IProviderMetadata>> smartIndentProviders,
            [Import(AllowDefault = true)] IExtensionErrorHandler? errorHandler = null) {
            Requires.NotNull(smartIndentProviders, nameof(smartIndentProviders));
            providers = smartIndentProviders.ToList();
            this.errorHandler = errorHandler ?? ExtensionErrorHandler.Default;
        }

        /// <summary>
        /// Gets how far a line should be indented, in columns.
        /// </summary>
        /// <param name="textView">The view.</param>
        /// <param name="line">The line.</param>
        /// <returns>The indentation, or <see langword="null"/> when no indenter knows.</returns>
        public int? GetDesiredIndentation(ITextView textView, ITextSnapshotLine line) {
            Requires.NotNull(textView, nameof(textView));
            Requires.NotNull(line, nameof(line));
            ISmartIndent? indent = textView.Properties.GetOrCreateSingletonProperty(typeof(SmartIndentationService), () => new Holder(Create(textView))).Indent;
            if (indent == null) {
                return null;
            }
            try {
                return indent.GetDesiredIndentation(line);
            } catch (Exception e) {
                errorHandler.HandleError(indent, e);
                return null;
            }
        }

        ISmartIndent? Create(ITextView view) {
            Lazy<ISmartIndentProvider, IProviderMetadata>? closest = ExtensionSelection.Closest(providers, view.TextDataModel.ContentType);
            if (closest == null) {
                return null;
            }
            try {
                ISmartIndent? indent = closest.Value.CreateSmartIndent(view);
                if (indent != null) {
                    view.Closed += (sender, e) => indent.Dispose();
                }
                return indent;
            } catch (Exception e) {
                errorHandler.HandleError(closest, e);
                return null;
            }
        }

        sealed class Holder {
            public Holder(ISmartIndent? indent) {
                Indent = indent;
            }

            public ISmartIndent? Indent { get; }
        }
    }
}
