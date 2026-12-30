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
using Microsoft.VisualStudio.Text.Differencing;
using Microsoft.VisualStudio.Utilities;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Differencing {
    /// <summary>
    /// Picks the differencing service for a content type, so that a language can compare its
    /// texts its own way (for example by tokens).
    /// </summary>
    [System.ComponentModel.Composition.Export(typeof(ITextDifferencingSelectorService))]
    public sealed class TextDifferencingSelectorService : ITextDifferencingSelectorService {
        readonly List<KeyValuePair<string, ITextDifferencingService>> services = new();

        /// <summary>
        /// Creates the selector.
        /// </summary>
        /// <param name="defaultService">The service for content types without their own; a new <see cref="TextDifferencingService"/> when <see langword="null"/>.</param>
        [System.ComponentModel.Composition.ImportingConstructor]
        public TextDifferencingSelectorService([System.ComponentModel.Composition.Import(AllowDefault = true)] ITextDifferencingService? defaultService = null) {
            DefaultTextDifferencingService = defaultService ?? new TextDifferencingService();
        }

        /// <summary>
        /// Gets the service used for content types that have none of their own.
        /// </summary>
        public ITextDifferencingService DefaultTextDifferencingService { get; }

        /// <summary>
        /// Registers the service of a content type and of the types derived from it.
        /// </summary>
        /// <param name="contentTypeName">The content type name.</param>
        /// <param name="service">The service.</param>
        /// <remarks>Services registered later take precedence.</remarks>
        public void Register(string contentTypeName, ITextDifferencingService service) {
            Requires.NotNullOrEmpty(contentTypeName, nameof(contentTypeName));
            Requires.NotNull(service, nameof(service));
            services.Insert(0, new KeyValuePair<string, ITextDifferencingService>(contentTypeName, service));
        }

        /// <summary>
        /// Gets the service for a content type.
        /// </summary>
        /// <param name="contentType">The content type.</param>
        /// <returns>The service of the content type or of one of its bases; <see cref="DefaultTextDifferencingService"/> otherwise.</returns>
        public ITextDifferencingService GetTextDifferencingService(IContentType contentType) {
            Requires.NotNull(contentType, nameof(contentType));
            foreach (KeyValuePair<string, ITextDifferencingService> entry in services) {
                if (contentType.IsOfType(entry.Key)) {
                    return entry.Value;
                }
            }
            return DefaultTextDifferencingService;
        }
    }
}
