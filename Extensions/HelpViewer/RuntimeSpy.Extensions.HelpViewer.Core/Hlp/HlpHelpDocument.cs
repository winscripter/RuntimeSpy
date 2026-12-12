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
using System.Globalization;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Hlp {
    /// <summary>
    /// A WinHelp file as a <see cref="HelpDocument"/>. WinHelp keeps its table of contents in a separate
    /// <c>.cnt</c> file, so the contents list every topic in file order.
    /// </summary>
    public sealed class HlpHelpDocument : HelpDocument {
        readonly List<HelpContentsNode> contents = new();
        readonly List<HelpIndexEntry> index = new();

        public HlpHelpDocument(HlpFile file) {
            File = file;
            foreach (HlpTopic topic in file.Topics) {
                string title = topic.Title.Length > 0 ? topic.Title : "Topic " + (topic.Index + 1).ToString(CultureInfo.InvariantCulture);
                contents.Add(new HelpContentsNode(title, HlpHtmlRenderer.GetTopicPath(topic.Index)));
            }
            foreach (HlpKeyword keyword in file.Keywords) {
                HelpIndexEntry entry = new(keyword.Text);
                foreach (int topicIndex in keyword.TopicIndexes) {
                    entry.Targets.Add(new KeyValuePair<string, string>(file.Topics[topicIndex].Title, HlpHtmlRenderer.GetTopicPath(topicIndex)));
                }
                index.Add(entry);
            }
        }

        /// <summary>
        /// Gets the underlying file.
        /// </summary>
        public HlpFile File { get; }

        public override HelpFormat Format => HelpFormat.Hlp;

        public override string Title => File.Title.Length > 0 ? File.Title : "WinHelp";

        public override string? HomePath => File.ContentsTopic is HlpTopic topic ? HlpHtmlRenderer.GetTopicPath(topic.Index) : null;

        public override IReadOnlyList<HelpContentsNode> Contents => contents;

        public override IReadOnlyList<HelpIndexEntry> Index => index;

        public override HelpPage? GetPage(string path) {
            path = SplitFragment(path, out _);
            if (!TryParseTopicPath(path, out int topicIndex)) {
                return null;
            }
            HlpTopic topic = File.Topics[topicIndex];
            return new HelpPage(path, topic.Title, HlpHtmlRenderer.Render(File, topic));
        }

        public override string? ResolveLink(string currentPath, string href) =>
            TryParseTopicPath(SplitFragment(href, out _), out int topicIndex) ? HlpHtmlRenderer.GetTopicPath(topicIndex) : null;

        bool TryParseTopicPath(string path, out int topicIndex) {
            const string prefix = "topic/";
            topicIndex = -1;
            return path.StartsWith(prefix, StringComparison.Ordinal)
                && int.TryParse(path.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out topicIndex)
                && (topicIndex >= 0)
                && (topicIndex < File.Topics.Count);
        }
    }
}
