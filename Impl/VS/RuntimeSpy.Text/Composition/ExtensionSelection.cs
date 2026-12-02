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

using Microsoft.VisualStudio.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.Text.Composition {
    /// <summary>
    /// Picks the extensions that apply to a content type, and orders them.
    /// </summary>
    public static class ExtensionSelection {
        /// <summary>
        /// The content type every content type is of, as in Visual Studio: <c>any</c>.
        /// </summary>
        public const string AnyContentType = "any";

        /// <summary>
        /// Determines whether a content type is, or derives from, a named one. Names are compared
        /// case-insensitively, as in Visual Studio, and every content type is of <c>any</c>.
        /// </summary>
        /// <param name="contentType">The content type.</param>
        /// <param name="name">The name.</param>
        /// <returns>Whether it is of that type.</returns>
        public static bool IsOfType(IContentType contentType, string name) => Distance(contentType, name) >= 0;

        /// <summary>
        /// Gets how far a named content type is up the bases of a content type: 0 for itself, 1 for a direct base, and so on.
        /// </summary>
        /// <param name="contentType">The content type.</param>
        /// <param name="name">The name.</param>
        /// <returns>The distance, or -1 when the content type is not of that type.</returns>
        public static int Distance(IContentType contentType, string name) {
            if (string.Equals(name, AnyContentType, StringComparison.OrdinalIgnoreCase)) {
                return int.MaxValue / 2;
            }
            Queue<(IContentType Type, int Depth)> queue = new();
            HashSet<IContentType> seen = new();
            queue.Enqueue((contentType, 0));
            while (queue.Count > 0) {
                (IContentType type, int depth) = queue.Dequeue();
                if (!seen.Add(type)) {
                    continue;
                }
                if (string.Equals(type.TypeName, name, StringComparison.OrdinalIgnoreCase)) {
                    return depth;
                }
                foreach (IContentType baseType in type.BaseTypes) {
                    queue.Enqueue((baseType, depth + 1));
                }
            }
            return -1;
        }

        /// <summary>
        /// Gets how well an extension applies to a content type: the distance to the closest content type it declares.
        /// </summary>
        /// <param name="metadata">The extension's metadata. An extension without content types applies to none.</param>
        /// <param name="contentType">The content type.</param>
        /// <returns>The distance, or -1 when the extension does not apply.</returns>
        public static int Match(IProviderMetadata metadata, IContentType contentType) {
            int best = -1;
            foreach (string name in metadata.ContentTypes ?? Enumerable.Empty<string>()) {
                int distance = Distance(contentType, name);
                if (distance >= 0 && (best < 0 || distance < best)) {
                    best = distance;
                }
            }
            return best;
        }

        /// <summary>
        /// Gets the extensions that apply to a content type, in their declared order.
        /// </summary>
        /// <typeparam name="T">The contract.</typeparam>
        /// <param name="extensions">The extensions.</param>
        /// <param name="contentType">The content type.</param>
        /// <returns>The applicable extensions, ordered by <c>[Order]</c>.</returns>
        public static IList<Lazy<T, IProviderMetadata>> Applicable<T>(IEnumerable<Lazy<T, IProviderMetadata>> extensions, IContentType contentType) where T : class {
            return Order(extensions.Where(e => Match(e.Metadata, contentType) >= 0));
        }

        /// <summary>
        /// Gets the extension that applies most closely to a content type; among equals, the first in declared order.
        /// </summary>
        /// <typeparam name="T">The contract.</typeparam>
        /// <param name="extensions">The extensions.</param>
        /// <param name="contentType">The content type.</param>
        /// <returns>The extension, or <see langword="null"/> when none applies.</returns>
        public static Lazy<T, IProviderMetadata>? Closest<T>(IEnumerable<Lazy<T, IProviderMetadata>> extensions, IContentType contentType) where T : class {
            Lazy<T, IProviderMetadata>? best = null;
            int bestDistance = int.MaxValue;
            foreach (Lazy<T, IProviderMetadata> extension in Order(extensions)) {
                int distance = Match(extension.Metadata, contentType);
                if (distance >= 0 && distance < bestDistance) {
                    best = extension;
                    bestDistance = distance;
                }
            }
            return best;
        }

        /// <summary>
        /// Orders extensions by their <c>[Name]</c> and <c>[Order]</c> attributes, keeping the given order otherwise.
        /// </summary>
        /// <typeparam name="T">The contract.</typeparam>
        /// <param name="extensions">The extensions.</param>
        /// <returns>The ordered extensions.</returns>
        public static IList<Lazy<T, IProviderMetadata>> Order<T>(IEnumerable<Lazy<T, IProviderMetadata>> extensions) where T : class {
            List<Lazy<T, IProviderMetadata>> list = extensions.ToList();
            if (!list.Any(e => e.Metadata.Before != null || e.Metadata.After != null)) {
                return list;
            }
            Dictionary<Lazy<T, Orderable>, Lazy<T, IProviderMetadata>> back = new();
            List<Lazy<T, Orderable>> orderable = new(list.Count);
            for (int i = 0; i < list.Count; i++) {
                Lazy<T, IProviderMetadata> original = list[i];
                Lazy<T, Orderable> wrapped = new(() => original.Value, new Orderable(original.Metadata, i));
                back[wrapped] = original;
                orderable.Add(wrapped);
            }
            return Orderer.Order(orderable).Select(o => back[o]).ToList();
        }

        /// <summary>
        /// Adapts the metadata to what <see cref="Orderer"/> needs. Unnamed extensions get a unique name.
        /// </summary>
        sealed class Orderable : IOrderable {
            public Orderable(IProviderMetadata metadata, int index) {
                Name = metadata.Name ?? "unnamed-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
                Before = metadata.Before ?? Enumerable.Empty<string>();
                After = metadata.After ?? Enumerable.Empty<string>();
            }

            public string Name { get; }

            public IEnumerable<string> Before { get; }

            public IEnumerable<string> After { get; }
        }
    }
}
