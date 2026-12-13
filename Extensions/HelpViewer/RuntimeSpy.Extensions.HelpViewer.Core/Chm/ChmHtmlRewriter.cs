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
using System.IO;
using System.Net;
using System.Text.RegularExpressions;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm {
    /// <summary>
    /// Makes a CHM page safe and self-contained for display in a sandboxed frame: removes scripts,
    /// embedded objects and event handlers, and inlines images and style sheets as data URIs.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Help pages come from arbitrary files, so they are treated as untrusted. The viewer also shows them
    /// in a frame that is not allowed to run scripts; this rewriting is a second line of defence and
    /// makes the page render without network or host file access.
    /// </para>
    /// </remarks>
    static class ChmHtmlRewriter {
        const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex DangerousElements = new(@"<\s*(script|object|applet|embed|iframe|frame|frameset|noscript)\b[^>]*>.*?<\s*/\s*\1\s*>|<\s*(script|object|applet|embed|iframe|frame|base|meta\s+http-equiv)\b[^>]*/?>", Options | RegexOptions.Singleline);
        static readonly Regex EventHandlers = new(@"\s+on[a-z]+\s*=\s*(""[^""]*""|'[^']*'|[^\s>]+)", Options);
        static readonly Regex ScriptUrls = new(@"(href|src|action|background)\s*=\s*([""']?)\s*(javascript|vbscript)\s*:[^""'>\s]*\2", Options);
        static readonly Regex ResourceAttributes = new(@"(<\s*(?:img|input|body|td|th|table)\b[^>]*?\s(?:src|background)\s*=\s*)(""([^""]*)""|'([^']*)'|([^\s>]+))", Options);
        static readonly Regex StyleSheetLinks = new(@"<\s*link\b[^>]*>", Options);
        static readonly Regex CssUrls = new(@"url\(\s*([""']?)([^)""']+)\1\s*\)", Options);
        static readonly Regex TitleElement = new(@"<\s*title\b[^>]*>(.*?)<\s*/\s*title\s*>", Options | RegexOptions.Singleline);

        public static string GetTitle(string html) {
            Match match = TitleElement.Match(html);
            return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value).Trim() : string.Empty;
        }

        /// <summary>
        /// Rewrites a page.
        /// </summary>
        /// <param name="html">The page.</param>
        /// <param name="pagePath">The path of the page in the help file.</param>
        /// <param name="file">The help file, for inlining resources.</param>
        /// <param name="resolve">Resolves a link relative to the page.</param>
        /// <returns>The rewritten page.</returns>
        public static string Rewrite(string html, string pagePath, ChmFile file, Func<string, string, string?> resolve) {
            html = DangerousElements.Replace(html, string.Empty);
            html = EventHandlers.Replace(html, string.Empty);
            html = ScriptUrls.Replace(html, "$1=\"#\"");

            html = ResourceAttributes.Replace(html, match => {
                string value = match.Groups[3].Success ? match.Groups[3].Value : match.Groups[4].Success ? match.Groups[4].Value : match.Groups[5].Value;
                string? data = ToDataUri(WebUtility.HtmlDecode(value), pagePath, file, resolve);
                return data == null ? match.Value : match.Groups[1].Value + "\"" + data + "\"";
            });

            html = StyleSheetLinks.Replace(html, match => {
                string tag = match.Value;
                if (tag.IndexOf("stylesheet", StringComparison.OrdinalIgnoreCase) < 0) {
                    return string.Empty;
                }
                Match href = Regex.Match(tag, @"href\s*=\s*(""([^""]*)""|'([^']*)'|([^\s>]+))", Options);
                if (!href.Success) {
                    return string.Empty;
                }
                string value = href.Groups[2].Success ? href.Groups[2].Value : href.Groups[3].Success ? href.Groups[3].Value : href.Groups[4].Value;
                string? path = resolve(pagePath, WebUtility.HtmlDecode(value));
                if ((path == null) || !file.Contains(HelpDocument.SplitFragment(path, out _))) {
                    return string.Empty;
                }
                path = HelpDocument.SplitFragment(path, out _);
                string css = file.ReadAllText(path);
                css = CssUrls.Replace(css, url => {
                    string? data = ToDataUri(url.Groups[2].Value, path, file, resolve);
                    return data == null ? url.Value : "url(\"" + data + "\")";
                });
                return "<style>\n" + css.Replace("</style", "<\\/style", StringComparison.OrdinalIgnoreCase) + "\n</style>";
            });
            // Inline style blocks and style attributes can refer to images too.
            html = CssUrls.Replace(html, url => {
                string? data = ToDataUri(WebUtility.HtmlDecode(url.Groups[2].Value), pagePath, file, resolve);
                return data == null ? url.Value : "url(\"" + data + "\")";
            });
            return html;
        }

        static string? ToDataUri(string reference, string basePath, ChmFile file, Func<string, string, string?> resolve) {
            if (reference.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) {
                return null;
            }
            string? path = resolve(basePath, reference);
            if (path == null) {
                return "about:blank";
            }
            path = HelpDocument.SplitFragment(path, out _);
            if (!file.Contains(path)) {
                return "about:blank";
            }
            string mime = GetMimeType(path);
            if (mime.Length == 0) {
                return "about:blank";
            }
            try {
                return "data:" + mime + ";base64," + Convert.ToBase64String(file.ReadAllBytes(path));
            } catch (InvalidDataException) {
                return "about:blank";
            }
        }

        public static string GetMimeType(string path) {
            switch (Path.GetExtension(path).ToLowerInvariant()) {
                case ".gif": return "image/gif";
                case ".jpg":
                case ".jpeg":
                    return "image/jpeg";
                case ".png": return "image/png";
                case ".bmp": return "image/bmp";
                case ".ico": return "image/x-icon";
                case ".svg": return "image/svg+xml";
                case ".webp": return "image/webp";
                default: return string.Empty;
            }
        }
    }
}
