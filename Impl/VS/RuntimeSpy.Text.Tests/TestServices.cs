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
using RuntimeSpy.Text.Buffers;
using RuntimeSpy.Text.ContentTypes;
using RuntimeSpy.Text.Projection;
using System;
using System.Collections.Generic;

namespace RuntimeSpy.Text.Tests {
    /// <summary>
    /// Creates the services a test needs, and collects the errors event handlers threw.
    /// </summary>
    sealed class TestServices {
        public TestServices() {
            ErrorHandler = new ExtensionErrorHandler((sender, e, visible) => Errors.Add(e));
            ContentTypeRegistryService registry = new();
            BufferFactory = new TextBufferFactoryService(registry, ErrorHandler);
            ProjectionFactory = new ProjectionBufferFactoryService(BufferFactory, registry);
            GraphFactory = new BufferGraphFactoryService(ErrorHandler);
        }

        public ProjectionBufferFactoryService ProjectionFactory { get; }

        public BufferGraphFactoryService GraphFactory { get; }

        /// <summary>
        /// Gets the exceptions that event handlers threw. Tests assert it stays empty.
        /// </summary>
        public List<Exception> Errors { get; } = new();

        public ExtensionErrorHandler ErrorHandler { get; }

        public TextBufferFactoryService BufferFactory { get; }

        public ITextBuffer CreateBuffer(string text) => BufferFactory.CreateTextBuffer(text, BufferFactory.PlaintextContentType);
    }
}
