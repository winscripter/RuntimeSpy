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

using Microsoft.VisualStudio.Text.Differencing;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;
using System.ComponentModel.Composition;

namespace RuntimeSpy.Text.DifferenceBuffers {
    /// <summary>
    /// Defines <see cref="DifferenceBufferOptions.IgnoreWhiteSpaceBehaviorId"/>: which white space line comparisons ignore. None by default.
    /// </summary>
    [Export(typeof(EditorOptionDefinition))]
    [Name("Diff/Buffer/IgnoreWhiteSpaceBehavior")]
    public sealed class IgnoreWhiteSpaceBehaviorOption : DifferenceBufferOption<IgnoreWhiteSpaceBehavior> {
        /// <inheritdoc/>
        public override IgnoreWhiteSpaceBehavior Default => IgnoreWhiteSpaceBehavior.None;

        /// <inheritdoc/>
        public override EditorOptionKey<IgnoreWhiteSpaceBehavior> Key => DifferenceBufferOptions.IgnoreWhiteSpaceBehaviorId;
    }

    /// <summary>
    /// Defines <see cref="DifferenceBufferOptions.IgnoreCaseId"/>: whether line comparisons ignore case. Off by default.
    /// </summary>
    [Export(typeof(EditorOptionDefinition))]
    [Name("Diff/Buffer/IgnoreCase")]
    public sealed class IgnoreCaseOption : DifferenceBufferOption<bool> {
        /// <inheritdoc/>
        public override bool Default => false;

        /// <inheritdoc/>
        public override EditorOptionKey<bool> Key => DifferenceBufferOptions.IgnoreCaseId;
    }
}
