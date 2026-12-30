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

using System.Xml;
using System.Xml.Linq;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// A part of the documentation of a type or member.
    /// </summary>
    /// <param name="Title">What it is about, such as "Returns". Empty for the summary.</param>
    /// <param name="Text">The text, without XML.</param>
    public sealed record DocumentationSection(StyledText Title, StyledText Text);

    /// <summary>
    /// Turns XML documentation into text to read.
    /// </summary>
    static class DocumentationText {
        /// <param name="xml">The XML inside the member element, or null.</param>
        /// <param name="links">The names of what it refers to, by ID.</param>
        /// <returns>The parts that say something, in the order to show them.</returns>
        public static IReadOnlyList<DocumentationSection> Read(string? xml, IReadOnlyDictionary<string, StyledText> links) {
            if (string.IsNullOrWhiteSpace(xml)) {
                return [];
            }
            XElement root;
            try {
                root = XElement.Parse($"<doc>{xml}</doc>", LoadOptions.PreserveWhitespace);
            } catch (XmlException) {
                return [];
            }

            List<DocumentationSection> sections = [];
            Add("summary", _ => new StyledText(""));
            Add("typeparam", NameOf);
            Add("param", NameOf);
            Add("returns", _ => new StyledText("Returns"));
            Add("value", _ => new StyledText("Value"));
            Add("exception", x => LinkOf((string?)x.Attribute("cref") ?? "Exception", links));
            return sections;

            void Add(string element, Func<XElement, StyledText> title) {
                foreach (XElement x in root.Elements(element)) {
                    StyledText text = TextOf(x, links);
                    if (text.Text.Length > 0) {
                        sections.Add(new DocumentationSection(title(x), text));
                    }
                }
            }
        }

        static StyledText NameOf(XElement element) {
            StyledTextBuilder text = new();
            text.Append((string?)element.Attribute("name"), AsmClasses.PARAMETER);
            return text.ToText();
        }

        static StyledText LinkOf(string id, IReadOnlyDictionary<string, StyledText> links) {
            return links.TryGetValue(id, out StyledText? link) ? link : new StyledText(ShortName(id));
        }

        static StyledText TextOf(XElement element, IReadOnlyDictionary<string, StyledText> links) {
            StyledTextBuilder text = new();
            Append(element);
            text.TrimEnd(' ', '\t', '\r', '\n');
            return text.ToText();

            void Append(XElement parent) {
                foreach (XNode node in parent.Nodes()) {
                    if (node is XText content) {
                        AppendWords(content.Value);
                    } else if (node is XElement x) {
                        switch (x.Name.LocalName) {
                            case "see" or "seealso" when x.IsEmpty || x.Value.Length == 0:
                                if ((string?)x.Attribute("cref") is string cref) {
                                    text.Append(LinkOf(cref, links));
                                } else if ((string?)x.Attribute("langword") is string keyword) {
                                    text.Append(keyword, AsmClasses.KEYWORD);
                                } else {
                                    text.Append((string?)x.Attribute("href"));
                                }
                                break;
                            case "paramref" or "typeparamref":
                                text.Append(NameOf(x));
                                break;
                            case "br":
                                AppendLine();
                                break;
                            case "para" or "list":
                                AppendLine();
                                Append(x);
                                AppendLine();
                                break;
                            case "item" or "listheader":
                                AppendLine();
                                text.Append("• ");
                                Append(x);
                                break;
                            case "term" when x.ElementsAfterSelf("description").Any():
                                Append(x);
                                text.Append(": ");
                                break;
                            case "code":
                                AppendLine();
                                text.Append(x.Value.Trim('\r', '\n'));
                                AppendLine();
                                break;
                            default:
                                Append(x);
                                break;
                        }
                    }
                }
            }

            // Line breaks and indentation in the XML mean nothing.
            void AppendWords(string value) {
                foreach (char ch in value) {
                    if (!char.IsWhiteSpace(ch)) {
                        text.Append(ch);
                    } else if (!char.IsWhiteSpace(text.Last)) {
                        text.Append(' ');
                    }
                }
            }

            void AppendLine() {
                text.TrimEnd(' ');
                if (text.Last != '\n') {
                    text.Append('\n');
                }
            }
        }

        /// <summary>
        /// Shortens an ID: "M:System.String.Format(System.String)" becomes "String.Format", and "T:System.String" becomes "String".
        /// </summary>
        internal static string ShortName(string id) {
            bool isMember = id.Length > 2 && id[1] == ':' && id[0] is not ('T' or 'N' or '!');
            string name = id.Length > 2 && id[1] == ':' ? id[2..] : id;
            int parameters = name.IndexOf('(');
            string[] parts = (parameters < 0 ? name : name[..parameters]).Split('.');
            for (int i = 0; i < parts.Length; i++) {
                int arity = parts[i].IndexOf('`');
                parts[i] = arity < 0 ? parts[i] : parts[i][..arity];
            }
            if (!isMember || parts.Length < 2) {
                return parts[^1];
            }
            return parts[^1] is "#ctor" or "#cctor" ? parts[^2] : $"{parts[^2]}.{parts[^1]}";
        }
    }
}
