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

using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Hlp {
    /// <summary>
    /// Renders WinHelp topics as HTML.
    /// </summary>
    public static class HlpHtmlRenderer {
        const string Style =
            "body{font-family:Arial,sans-serif;font-size:10pt;margin:0;color:#000;background:#fff}" +
            ".scroll{padding:6px 10px}" +
            ".nonscroll{padding:6px 10px;background:#ffffe0;border-bottom:1px solid #c0c0c0}" +
            "p{margin:0 0 3px;white-space:pre-wrap}" +
            "a{color:#008000;text-decoration:underline}" +
            "a.popup{text-decoration:none;border-bottom:1px dotted #008000}" +
            "a.macro,a.external{color:#808080}" +
            "table{border-collapse:collapse}td{vertical-align:top;padding:0 8px 0 0}" +
            ".picture{display:inline-block;border:1px dashed #a0a0a0;color:#808080;padding:1px 4px;font-size:8pt}";

        /// <summary>
        /// Gets the path of a topic, as used by <see cref="HlpHelpDocument"/>.
        /// </summary>
        /// <param name="topicIndex">The topic index.</param>
        /// <returns>The path.</returns>
        public static string GetTopicPath(int topicIndex) => "topic/" + topicIndex.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Renders a topic.
        /// </summary>
        /// <param name="file">The help file, for fonts.</param>
        /// <param name="topic">The topic.</param>
        /// <returns>A complete HTML document.</returns>
        public static string Render(HlpFile file, HlpTopic topic) {
            StringBuilder html = new();
            html.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>")
                .Append(WebUtility.HtmlEncode(topic.Title))
                .Append("</title><style>").Append(Style).Append("</style></head><body>");

            List<HlpParagraph> nonScrolling = topic.Paragraphs.FindAll(p => p.IsNonScrolling);
            List<HlpParagraph> scrolling = topic.Paragraphs.FindAll(p => !p.IsNonScrolling);
            if (nonScrolling.Count > 0) {
                html.Append("<div class=\"nonscroll\">");
                AppendParagraphs(html, file, nonScrolling);
                html.Append("</div>");
            }
            html.Append("<div class=\"scroll\">");
            AppendParagraphs(html, file, scrolling);
            html.Append("</div></body></html>");
            return html.ToString();
        }

        static void AppendParagraphs(StringBuilder html, HlpFile file, List<HlpParagraph> paragraphs) {
            int previousColumn = -1;
            bool inTable = false;
            foreach (HlpParagraph paragraph in paragraphs) {
                if (paragraph.TableColumn is int column) {
                    // Cells carry only their column number: a lower column than the last one starts a new row.
                    if (!inTable) {
                        html.Append("<table><tr><td>");
                        inTable = true;
                    } else if (column < previousColumn) {
                        html.Append("</td></tr><tr><td>");
                    } else if (column > previousColumn) {
                        html.Append("</td><td>");
                    }
                    previousColumn = column;
                } else if (inTable) {
                    html.Append("</td></tr></table>");
                    inTable = false;
                    previousColumn = -1;
                }
                AppendParagraph(html, file, paragraph);
            }
            if (inTable) {
                html.Append("</td></tr></table>");
            }
        }

        static void AppendParagraph(StringBuilder html, HlpFile file, HlpParagraph paragraph) {
            html.Append("<p");
            if (paragraph.Alignment != HlpAlignment.Left) {
                html.Append(" style=\"text-align:").Append(paragraph.Alignment == HlpAlignment.Center ? "center" : "right").Append('"');
            }
            html.Append('>');
            if (paragraph.Runs.Count == 0) {
                html.Append("&nbsp;");
            }
            foreach (HlpRun run in paragraph.Runs) {
                bool linked = run.Link != null;
                if (linked) {
                    AppendLinkStart(html, run.Link!);
                }
                html.Append("<span style=\"").Append(GetFontStyle(file, run.FontIndex)).Append("\">");
                if (run.PictureNumber is int picture) {
                    html.Append("<span class=\"picture\">")
                        .Append(picture >= 0 ? "picture " + picture.ToString(CultureInfo.InvariantCulture) : "picture")
                        .Append("</span>");
                } else {
                    html.Append(WebUtility.HtmlEncode(run.Text).Replace("\n", "<br>").Replace("\t", "&emsp;"));
                }
                html.Append("</span>");
                if (linked) {
                    html.Append("</a>");
                }
            }
            html.Append("</p>");
        }

        static void AppendLinkStart(StringBuilder html, HlpLink link) {
            if (link.Kind == HlpLinkKind.Macro) {
                html.Append("<a class=\"macro\" title=\"").Append(WebUtility.HtmlEncode(link.Macro ?? string.Empty)).Append("\">");
            } else if (link.TargetTopicIndex is int target) {
                html.Append("<a").Append(link.Kind == HlpLinkKind.Popup ? " class=\"popup\"" : string.Empty)
                    .Append(" href=\"").Append(GetTopicPath(target)).Append("\">");
            } else {
                string title = link.ExternalFile != null ? "In " + link.ExternalFile : "Unknown topic";
                html.Append("<a class=\"external\" title=\"").Append(WebUtility.HtmlEncode(title)).Append("\">");
            }
        }

        static string GetFontStyle(HlpFile file, int fontIndex) {
            if ((fontIndex < 0) || (fontIndex >= file.Fonts.Count)) {
                return string.Empty;
            }
            HlpFont font = file.Fonts[fontIndex];
            StringBuilder style = new();
            string family = font.Family == 1 ? "monospace" : font.Family == 2 ? "serif" : "sans-serif";
            style.Append("font-family:'").Append(font.FaceName.Replace("'", string.Empty).Replace("\"", string.Empty)).Append("',").Append(family).Append(';');
            if (font.HalfPoints > 0) {
                style.Append("font-size:").Append((font.HalfPoints / 2.0).ToString(CultureInfo.InvariantCulture)).Append("pt;");
            }
            if (font.Bold) {
                style.Append("font-weight:bold;");
            }
            if (font.Italic) {
                style.Append("font-style:italic;");
            }
            if (font.Underline || font.StrikeOut) {
                style.Append("text-decoration:").Append(font.Underline ? "underline " : string.Empty).Append(font.StrikeOut ? "line-through" : string.Empty).Append(';');
            }
            if (font.SmallCaps) {
                style.Append("font-variant:small-caps;");
            }
            if (font.Color != 0) {
                style.Append("color:#").Append(font.Color.ToString("X6", CultureInfo.InvariantCulture)).Append(';');
            }
            return style.ToString();
        }
    }
}
