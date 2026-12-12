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
using System.Net;
using System.Text;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm.Sitemap {
    /// <summary>
    /// Writes HTML Help sitemap files in the layout that HTML Help Workshop produces.
    /// </summary>
    public static class ChmSitemapWriter {
        /// <summary>
        /// Writes a sitemap.
        /// </summary>
        /// <param name="document">The sitemap.</param>
        /// <returns>The sitemap text.</returns>
        public static string Write(ChmSitemapDocument document) {
            StringBuilder builder = new();
            builder.Append("<!DOCTYPE HTML PUBLIC \"-//IETF//DTD HTML//EN\">\r\n");
            builder.Append("<HTML>\r\n<HEAD>\r\n<meta name=\"GENERATOR\" content=\"RuntimeSpy Help Viewer\">\r\n</HEAD><BODY>\r\n");
            if (document.Properties.Count > 0) {
                builder.Append("<OBJECT type=\"text/site properties\">\r\n");
                foreach (KeyValuePair<string, string> property in document.Properties) {
                    AppendParameter(builder, "\t", property);
                }
                builder.Append("</OBJECT>\r\n");
            }
            AppendList(builder, document.Entries, string.Empty);
            builder.Append("</BODY></HTML>\r\n");
            return builder.ToString();
        }

        static void AppendList(StringBuilder builder, List<ChmSitemapEntry> entries, string indent) {
            builder.Append(indent).Append("<UL>\r\n");
            foreach (ChmSitemapEntry entry in entries) {
                builder.Append(indent).Append("\t<LI> <OBJECT type=\"text/sitemap\">\r\n");
                foreach (KeyValuePair<string, string> parameter in entry.Parameters) {
                    AppendParameter(builder, indent + "\t\t", parameter);
                }
                builder.Append(indent).Append("\t\t</OBJECT>\r\n");
                if (entry.Children.Count > 0) {
                    AppendList(builder, entry.Children, indent + "\t");
                }
            }
            builder.Append(indent).Append("</UL>\r\n");
        }

        static void AppendParameter(StringBuilder builder, string indent, KeyValuePair<string, string> parameter) {
            builder.Append(indent)
                .Append("<param name=\"").Append(WebUtility.HtmlEncode(parameter.Key))
                .Append("\" value=\"").Append(WebUtility.HtmlEncode(parameter.Value))
                .Append("\">\r\n");
        }
    }
}
