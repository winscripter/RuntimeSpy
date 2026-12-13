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

using RuntimeSpy.Extensions.HelpViewer.Core.Chm.Sitemap;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm {
    /// <summary>
    /// A CHM file as a <see cref="HelpDocument"/>.
    /// </summary>
    public sealed class ChmHelpDocument : HelpDocument {
        readonly List<HelpContentsNode> contents = new();
        readonly List<HelpIndexEntry> index = new();

        public ChmHelpDocument(ChmFile file) {
            File = file;

            try {
                ChmSitemapDocument? toc = file.ReadTableOfContents();
                if (toc != null) {
                    contents.AddRange(toc.Entries.Select(ConvertContents));
                }
            } catch (InvalidDataException) {
                // A broken table of contents leaves the pages readable.
            }
            try {
                ChmSitemapDocument? keywords = file.ReadIndex();
                if (keywords != null) {
                    index.AddRange(keywords.Entries.Select(ConvertIndex));
                }
            } catch (InvalidDataException) {
                // Likewise for the index.
            }

            HomePath = file.DefaultTopic is string topic && file.Contains(HelpDocument.SplitFragment(topic, out _))
                ? topic
                : contents.SelectMany(Flatten).Select(n => n.Path).FirstOrDefault(p => p != null)
                    ?? file.Entries.FirstOrDefault(e => !e.IsInternal && IsPage(e.Name))?.Name;
        }

        /// <summary>
        /// Gets the underlying file.
        /// </summary>
        public ChmFile File { get; }

        public override HelpFormat Format => HelpFormat.Chm;

        public override string Title => File.Title is { Length: > 0 } title ? title : "Compiled HTML Help";

        public override string? HomePath { get; }

        public override IReadOnlyList<HelpContentsNode> Contents => contents;

        public override IReadOnlyList<HelpIndexEntry> Index => index;

        public override HelpPage? GetPage(string path) {
            path = SplitFragment(path, out _);
            if (!File.Contains(path)) {
                return null;
            }
            path = ChmFile.NormalizePath(path);
            if (!IsPage(path)) {
                string mime = ChmHtmlRewriter.GetMimeType(path);
                if (mime.Length > 0) {
                    string image = "data:" + mime + ";base64," + Convert.ToBase64String(File.ReadAllBytes(path));
                    return new HelpPage(path, path, "<!DOCTYPE html><html><body><img src=\"" + image + "\"></body></html>");
                }
                string text = System.Net.WebUtility.HtmlEncode(File.ReadAllText(path));
                return new HelpPage(path, path, "<!DOCTYPE html><html><body><pre>" + text + "</pre></body></html>");
            }
            string html = File.ReadAllText(path);
            string title = ChmHtmlRewriter.GetTitle(html);
            return new HelpPage(path, title.Length > 0 ? title : path, ChmHtmlRewriter.Rewrite(html, path, File, ResolveLink));
        }

        public override string? ResolveLink(string currentPath, string href) {
            href = href.Trim();
            if (href.Length == 0) {
                return null;
            }
            if (href.StartsWith("#", StringComparison.Ordinal)) {
                return SplitFragment(currentPath, out _) + href;
            }

            // ms-its:file.chm::/page.htm, mk:@MSITStore:file.chm::/page.htm and file.chm::/page.htm all
            // name a page inside a help file; only pages of this file can be shown.
            int storage = href.IndexOf("::", StringComparison.Ordinal);
            if (storage >= 0) {
                return ChmFile.NormalizePath(Unescape(href.Substring(storage + 2)));
            }
            int colon = href.IndexOf(':');
            int slash = href.IndexOf('/');
            if ((colon > 1) && ((slash < 0) || (colon < slash))) {
                return null;
            }

            string target = SplitFragment(Unescape(href.Replace('\\', '/')), out string? fragment);
            int query = target.IndexOf('?');
            if (query >= 0) {
                target = target.Substring(0, query);
            }
            string basePath = SplitFragment(currentPath, out _);
            string combined = target.StartsWith("/", StringComparison.Ordinal)
                ? target
                : basePath.Substring(0, basePath.LastIndexOf('/') + 1) + target;
            string normalized = NormalizeSegments(combined);
            return fragment == null ? normalized : normalized + "#" + fragment;
        }

        static string Unescape(string value) {
            try {
                return Uri.UnescapeDataString(value);
            } catch (UriFormatException) {
                return value;
            }
        }

        static string NormalizeSegments(string path) {
            List<string> segments = new();
            foreach (string segment in path.Split('/')) {
                if ((segment.Length == 0) || (segment == ".")) {
                    continue;
                }
                if (segment == "..") {
                    if (segments.Count > 0) {
                        segments.RemoveAt(segments.Count - 1);
                    }
                    continue;
                }
                segments.Add(segment);
            }
            return "/" + string.Join("/", segments);
        }

        static bool IsPage(string path) {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            return (extension == ".htm") || (extension == ".html") || (extension == ".xhtml");
        }

        HelpContentsNode ConvertContents(ChmSitemapEntry entry) {
            HelpContentsNode node = new(entry.Name, entry.Local is { Length: > 0 } local ? ResolveLink("/", local) : null);
            node.Children.AddRange(entry.Children.Select(ConvertContents));
            return node;
        }

        HelpIndexEntry ConvertIndex(ChmSitemapEntry entry) {
            HelpIndexEntry keyword = new(entry.Name);
            foreach (KeyValuePair<string, string> target in entry.Targets) {
                string? path = ResolveLink("/", target.Value);
                if (path != null) {
                    keyword.Targets.Add(new KeyValuePair<string, string>(target.Key, path));
                }
            }
            keyword.Children.AddRange(entry.Children.Select(ConvertIndex));
            return keyword;
        }

        static IEnumerable<HelpContentsNode> Flatten(HelpContentsNode node) =>
            new[] { node }.Concat(node.Children.SelectMany(Flatten));

        public override void Dispose() => File.Dispose();
    }
}
