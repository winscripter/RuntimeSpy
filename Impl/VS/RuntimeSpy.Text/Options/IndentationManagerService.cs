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
using System;
using System.ComponentModel.Composition;

namespace RuntimeSpy.Text.Options {
    /// <summary>
    /// Tells how to indent a buffer, from the editor options of the buffer.
    /// </summary>
    [Export(typeof(IIndentationManagerService))]
    public sealed class IndentationManagerService : IIndentationManagerService {
        readonly IEditorOptionsFactoryService optionsFactory;

        /// <summary>
        /// Creates the service.
        /// </summary>
        /// <param name="optionsFactory">Gives the options of buffers.</param>
        [ImportingConstructor]
        public IndentationManagerService(IEditorOptionsFactoryService optionsFactory) {
            this.optionsFactory = optionsFactory ?? throw new ArgumentNullException(nameof(optionsFactory));
        }

        /// <summary>
        /// Gets how a buffer is indented.
        /// </summary>
        /// <param name="buffer">The buffer.</param>
        /// <param name="explicitFormat">Whether the user asked to format, rather than formatting as a side effect.</param>
        /// <param name="convertTabsToSpaces">Set to whether to indent with spaces.</param>
        /// <param name="tabSize">Set to the width of a tab.</param>
        /// <param name="indentSize">Set to the width of one level of indentation.</param>
        public void GetIndentation(ITextBuffer buffer, bool explicitFormat, out bool convertTabsToSpaces, out int tabSize, out int indentSize) {
            IEditorOptions options = Options(buffer);
            convertTabsToSpaces = options.GetOptionValue(DefaultOptions.ConvertTabsToSpacesOptionId);
            tabSize = options.GetOptionValue(DefaultOptions.TabSizeOptionId);
            indentSize = options.GetOptionValue(DefaultOptions.IndentSizeOptionId);
        }

        /// <summary>
        /// Gets whether a buffer is indented with spaces.
        /// </summary>
        /// <param name="buffer">The buffer.</param>
        /// <param name="explicitFormat">Whether the user asked to format.</param>
        /// <returns>Whether to indent with spaces.</returns>
        public bool UseSpacesForWhitespace(ITextBuffer buffer, bool explicitFormat) => Options(buffer).GetOptionValue(DefaultOptions.ConvertTabsToSpacesOptionId);

        /// <summary>
        /// Gets the width of a tab in a buffer.
        /// </summary>
        /// <param name="buffer">The buffer.</param>
        /// <param name="explicitFormat">Whether the user asked to format.</param>
        /// <returns>The tab size.</returns>
        public int GetTabSize(ITextBuffer buffer, bool explicitFormat) => Options(buffer).GetOptionValue(DefaultOptions.TabSizeOptionId);

        /// <summary>
        /// Gets the width of one level of indentation in a buffer.
        /// </summary>
        /// <param name="buffer">The buffer.</param>
        /// <param name="explicitFormat">Whether the user asked to format.</param>
        /// <returns>The indent size.</returns>
        public int GetIndentSize(ITextBuffer buffer, bool explicitFormat) => Options(buffer).GetOptionValue(DefaultOptions.IndentSizeOptionId);

        IEditorOptions Options(ITextBuffer buffer) {
            Requires.NotNull(buffer, nameof(buffer));
            return optionsFactory.GetOptions(buffer);
        }
    }
}
