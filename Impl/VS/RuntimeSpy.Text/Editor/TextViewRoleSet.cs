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
using Microsoft.VisualStudio.Text.Editor;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// The roles of a text view, such as <see cref="PredefinedTextViewRoles.Editable"/>. Compared case-insensitively.
    /// </summary>
    public sealed class TextViewRoleSet : ITextViewRoleSet {
        readonly HashSet<string> roles;

        /// <summary>
        /// Creates a set of roles.
        /// </summary>
        /// <param name="roles">The roles.</param>
        public TextViewRoleSet(IEnumerable<string> roles) {
            Requires.NotNull(roles, nameof(roles));
            this.roles = new HashSet<string>(roles.Where(r => r != null), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Gets the roles of a document editor in Visual Studio: analyzable, document, editable, interactive,
        /// primary document, structured and zoomable.
        /// </summary>
        public static TextViewRoleSet Default { get; } = new(new[] {
            PredefinedTextViewRoles.Analyzable,
            PredefinedTextViewRoles.Document,
            PredefinedTextViewRoles.Editable,
            PredefinedTextViewRoles.Interactive,
            PredefinedTextViewRoles.PrimaryDocument,
            PredefinedTextViewRoles.Structured,
            PredefinedTextViewRoles.Zoomable,
        });

        /// <summary>
        /// Gets the empty set.
        /// </summary>
        public static TextViewRoleSet Empty { get; } = new(Array.Empty<string>());

        /// <summary>
        /// Determines whether the set has a role.
        /// </summary>
        /// <param name="textViewRole">The role.</param>
        /// <returns>Whether the role is in the set.</returns>
        public bool Contains(string textViewRole) => textViewRole != null && roles.Contains(textViewRole);

        /// <summary>
        /// Determines whether the set has all of some roles.
        /// </summary>
        /// <param name="textViewRoles">The roles.</param>
        /// <returns>Whether every role is in the set.</returns>
        public bool ContainsAll(IEnumerable<string> textViewRoles) {
            Requires.NotNull(textViewRoles, nameof(textViewRoles));
            return textViewRoles.All(Contains);
        }

        /// <summary>
        /// Determines whether the set has any of some roles.
        /// </summary>
        /// <param name="textViewRoles">The roles.</param>
        /// <returns>Whether a role is in the set.</returns>
        public bool ContainsAny(IEnumerable<string> textViewRoles) {
            Requires.NotNull(textViewRoles, nameof(textViewRoles));
            return textViewRoles.Any(Contains);
        }

        /// <summary>
        /// Creates the union of this set and another.
        /// </summary>
        /// <param name="roleSet">The other set.</param>
        /// <returns>A new set.</returns>
        public ITextViewRoleSet UnionWith(ITextViewRoleSet roleSet) {
            Requires.NotNull(roleSet, nameof(roleSet));
            return new TextViewRoleSet(roles.Concat(roleSet));
        }

        /// <summary>
        /// Enumerates the roles.
        /// </summary>
        /// <returns>The enumerator.</returns>
        public IEnumerator<string> GetEnumerator() => roles.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>
        /// Gets the roles, comma separated, for the debugger.
        /// </summary>
        /// <returns>The roles.</returns>
        public override string ToString() => string.Join(",", roles.OrderBy(r => r, StringComparer.OrdinalIgnoreCase));
    }
}
