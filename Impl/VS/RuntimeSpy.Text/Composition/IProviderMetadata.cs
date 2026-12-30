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

using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace RuntimeSpy.Text.Composition {
    /// <summary>
    /// The metadata of the extensions the editor imports (tagger, classifier and navigator providers,
    /// option and classification type definitions), as the standard Visual Studio attributes declare it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every key has a default, so an export only needs the attributes that matter to it:
    /// <c>[ContentType]</c> gives <see cref="ContentTypes"/>, <c>[TagType]</c> gives <see cref="TagTypes"/>,
    /// <c>[Name]</c> gives <see cref="Name"/>, <c>[Order]</c> gives <see cref="Before"/> and <see cref="After"/>,
    /// and <c>[BaseDefinition]</c> gives <see cref="BaseDefinition"/>.
    /// </para>
    /// <para>
    /// Without MEF, <see cref="ProviderMetadata.FromAttributes(Type)"/> reads the same attributes from a type.
    /// </para>
    /// </remarks>
    public interface IProviderMetadata {
        /// <summary>
        /// Gets the content types the extension applies to, from <c>[ContentType]</c>.
        /// </summary>
        [DefaultValue(null)]
        IEnumerable<string>? ContentTypes { get; }

        /// <summary>
        /// Gets the tag types a tagger provider produces, from <c>[TagType]</c>.
        /// </summary>
        [DefaultValue(null)]
        IEnumerable<Type>? TagTypes { get; }

        /// <summary>
        /// Gets the name, from <c>[Name]</c>.
        /// </summary>
        [DefaultValue(null)]
        string? Name { get; }

        /// <summary>
        /// Gets the names of the extensions this one comes before, from <c>[Order(Before = ...)]</c>.
        /// </summary>
        [DefaultValue(null)]
        IEnumerable<string>? Before { get; }

        /// <summary>
        /// Gets the names of the extensions this one comes after, from <c>[Order(After = ...)]</c>.
        /// </summary>
        [DefaultValue(null)]
        IEnumerable<string>? After { get; }

        /// <summary>
        /// Gets the base definitions, from <c>[BaseDefinition]</c>, such as the base classification types of a classification type.
        /// </summary>
        [DefaultValue(null)]
        IEnumerable<string>? BaseDefinition { get; }

        /// <summary>
        /// Gets the text view roles the extension applies to, from <c>[TextViewRole]</c>.
        /// </summary>
        [DefaultValue(null)]
        IEnumerable<string>? TextViewRoles { get; }
    }
}
