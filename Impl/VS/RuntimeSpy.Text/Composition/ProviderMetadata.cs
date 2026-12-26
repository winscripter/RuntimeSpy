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
using Microsoft.VisualStudio.Text.Tagging;
using Microsoft.VisualStudio.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace RuntimeSpy.Text.Composition {
    /// <summary>
    /// Metadata of an extension given directly, or read from the attributes of its type, for use without MEF.
    /// </summary>
    public sealed class ProviderMetadata : IProviderMetadata {
        /// <summary>
        /// Gets or sets the content types.
        /// </summary>
        public IEnumerable<string>? ContentTypes { get; set; }

        /// <summary>
        /// Gets or sets the tag types.
        /// </summary>
        public IEnumerable<Type>? TagTypes { get; set; }

        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Gets or sets the names of the extensions this one comes before.
        /// </summary>
        public IEnumerable<string>? Before { get; set; }

        /// <summary>
        /// Gets or sets the names of the extensions this one comes after.
        /// </summary>
        public IEnumerable<string>? After { get; set; }

        /// <summary>
        /// Gets or sets the base definitions.
        /// </summary>
        public IEnumerable<string>? BaseDefinition { get; set; }

        /// <summary>
        /// Gets or sets the text view roles.
        /// </summary>
        public IEnumerable<string>? TextViewRoles { get; set; }

        /// <summary>
        /// Reads the metadata from the standard Visual Studio attributes of a type.
        /// </summary>
        /// <param name="type">The type of the extension.</param>
        /// <returns>The metadata.</returns>
        public static ProviderMetadata FromAttributes(Type type) {
            Requires.NotNull(type, nameof(type));
            return FromAttributes(type.GetCustomAttributes(inherit: true).OfType<Attribute>());
        }

        /// <summary>
        /// Reads the metadata from attributes.
        /// </summary>
        /// <param name="attributes">The attributes, such as those of a member that is exported.</param>
        /// <returns>The metadata.</returns>
        public static ProviderMetadata FromAttributes(IEnumerable<Attribute> attributes) {
            List<string> contentTypes = new();
            List<Type> tagTypes = new();
            List<string> before = new();
            List<string> after = new();
            List<string> bases = new();
            List<string> roles = new();
            string? name = null;
            foreach (Attribute attribute in attributes) {
                switch (attribute) {
                    case ContentTypeAttribute contentType:
                        contentTypes.Add(contentType.ContentTypes);
                        break;
                    case TagTypeAttribute tagType:
                        tagTypes.Add(tagType.TagTypes);
                        break;
                    case NameAttribute named:
                        name = named.Name;
                        break;
                    case OrderAttribute order:
                        if (order.Before != null) {
                            before.Add(order.Before);
                        }
                        if (order.After != null) {
                            after.Add(order.After);
                        }
                        break;
                    case BaseDefinitionAttribute baseDefinition:
                        bases.Add(baseDefinition.BaseDefinition);
                        break;
                    case TextViewRoleAttribute role:
                        roles.Add(role.TextViewRoles);
                        break;
                }
            }
            return new ProviderMetadata {
                ContentTypes = contentTypes.Count == 0 ? null : contentTypes,
                TagTypes = tagTypes.Count == 0 ? null : tagTypes,
                Name = name,
                Before = before.Count == 0 ? null : before,
                After = after.Count == 0 ? null : after,
                BaseDefinition = bases.Count == 0 ? null : bases,
                TextViewRoles = roles.Count == 0 ? null : roles,
            };
        }

        /// <summary>
        /// Wraps an extension instance as an import, with the metadata of its type's attributes.
        /// </summary>
        /// <typeparam name="T">The contract, such as <see cref="ITaggerProvider"/>.</typeparam>
        /// <param name="instance">The extension.</param>
        /// <returns>The import.</returns>
        public static Lazy<T, IProviderMetadata> Import<T>(T instance) where T : class {
            Requires.NotNull(instance, nameof(instance));
            return new Lazy<T, IProviderMetadata>(() => instance, FromAttributes(instance.GetType()));
        }

        /// <summary>
        /// Wraps an extension instance as an import, with given metadata.
        /// </summary>
        /// <typeparam name="T">The contract, such as <see cref="ITaggerProvider"/>.</typeparam>
        /// <param name="instance">The extension.</param>
        /// <param name="metadata">Its metadata.</param>
        /// <returns>The import.</returns>
        public static Lazy<T, IProviderMetadata> Import<T>(T instance, IProviderMetadata metadata) where T : class {
            Requires.NotNull(instance, nameof(instance));
            Requires.NotNull(metadata, nameof(metadata));
            return new Lazy<T, IProviderMetadata>(() => instance, metadata);
        }

        /// <summary>
        /// Reads the metadata of an exported member, such as a static field exporting a definition.
        /// </summary>
        /// <param name="member">The member.</param>
        /// <returns>The metadata.</returns>
        public static ProviderMetadata FromAttributes(MemberInfo member) {
            Requires.NotNull(member, nameof(member));
            return FromAttributes(member.GetCustomAttributes(inherit: true).OfType<Attribute>());
        }
    }
}
