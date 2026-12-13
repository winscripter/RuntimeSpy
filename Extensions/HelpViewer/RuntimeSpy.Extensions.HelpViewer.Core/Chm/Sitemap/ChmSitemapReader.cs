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
using System.Net;
using System.Text.RegularExpressions;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm.Sitemap {
    /// <summary>
    /// Parses HTML Help sitemap files (<c>.hhc</c> and <c>.hhk</c>). These are loose HTML, so the parser
    /// only follows the <c>UL</c>, <c>OBJECT</c> and <c>param</c> tags and ignores everything else.
    /// </summary>
    public static class ChmSitemapReader {
        static readonly Regex TagPattern = new(@"<\s*(/?)\s*([A-Za-z]+)([^>]*)>", RegexOptions.CultureInvariant);
        static readonly Regex AttributePattern = new(@"([A-Za-z_:][-A-Za-z0-9_:.]*)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))", RegexOptions.CultureInvariant);

        /// <summary>
        /// Parses a sitemap.
        /// </summary>
        /// <param name="html">The sitemap text.</param>
        /// <returns>The parsed sitemap.</returns>
        public static ChmSitemapDocument Parse(string html) {
            ChmSitemapDocument document = new();
            Stack<List<ChmSitemapEntry>> levels = new();
            List<ChmSitemapEntry> current = document.Entries;
            ChmSitemapEntry? last = null;
            ChmSitemapEntry? openObject = null;
            bool inProperties = false;

            foreach (Match tag in TagPattern.Matches(html)) {
                bool closing = tag.Groups[1].Length != 0;
                string name = tag.Groups[2].Value.ToUpperInvariant();
                switch (name) {
                    case "UL":
                        if (closing) {
                            if (levels.Count > 0) {
                                current = levels.Pop();
                            }
                            last = null;
                        } else {
                            levels.Push(current);
                            if (last != null) {
                                current = last.Children;
                            }
                            last = null;
                        }
                        break;
                    case "OBJECT":
                        if (closing) {
                            if (openObject != null) {
                                current.Add(openObject);
                                last = openObject;
                            }
                            openObject = null;
                            inProperties = false;
                        } else {
                            string? type = GetAttribute(tag.Groups[3].Value, "type");
                            if (string.Equals(type, "text/sitemap", StringComparison.OrdinalIgnoreCase)) {
                                openObject = new ChmSitemapEntry();
                            } else if (string.Equals(type, "text/site properties", StringComparison.OrdinalIgnoreCase)) {
                                inProperties = true;
                            }
                        }
                        break;
                    case "PARAM":
                        if (closing) {
                            break;
                        }
                        string? parameterName = GetAttribute(tag.Groups[3].Value, "name");
                        string value = GetAttribute(tag.Groups[3].Value, "value") ?? string.Empty;
                        if (parameterName == null) {
                            break;
                        }
                        KeyValuePair<string, string> parameter = new(parameterName, value);
                        if (openObject != null) {
                            openObject.Parameters.Add(parameter);
                        } else if (inProperties) {
                            document.Properties.Add(parameter);
                        }
                        break;
                }
            }
            return document;
        }

        static string? GetAttribute(string attributes, string name) {
            foreach (Match attribute in AttributePattern.Matches(attributes)) {
                if (attribute.Groups[1].Value.Equals(name, StringComparison.OrdinalIgnoreCase)) {
                    string raw = attribute.Groups[2].Success ? attribute.Groups[2].Value
                        : attribute.Groups[3].Success ? attribute.Groups[3].Value
                        : attribute.Groups[4].Value;
                    return WebUtility.HtmlDecode(raw);
                }
            }
            return null;
        }
    }
}
