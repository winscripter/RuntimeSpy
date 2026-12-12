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

namespace RuntimeSpy.Extensions.HelpViewer.Core.Hlp {
    /// <summary>
    /// The target of a hotspot.
    /// </summary>
    public sealed class HlpLink {
        public HlpLink(HlpLinkKind kind) => Kind = kind;

        public HlpLinkKind Kind { get; }

        /// <summary>
        /// Gets or sets the hash of the target context string, as stored in the file.
        /// </summary>
        public int? ContextHash { get; set; }

        /// <summary>
        /// Gets or sets the target context string. Files only store its hash, so the reader leaves this
        /// <see langword="null"/>; the writer hashes it.
        /// </summary>
        public string? ContextName { get; set; }

        /// <summary>
        /// Gets or sets the target topic offset (WinHelp 3.0 links store it instead of a hash).
        /// </summary>
        public int? TopicOffset { get; set; }

        /// <summary>
        /// Gets or sets the macro of a <see cref="HlpLinkKind.Macro"/> hotspot.
        /// </summary>
        public string? Macro { get; set; }

        /// <summary>
        /// Gets or sets the help file of a link into another file.
        /// </summary>
        public string? ExternalFile { get; set; }

        /// <summary>
        /// Gets or sets the secondary window the target opens in.
        /// </summary>
        public string? WindowName { get; set; }

        /// <summary>
        /// Gets or sets the index of the target topic, once the reader has resolved it.
        /// </summary>
        public int? TargetTopicIndex { get; set; }

        /// <summary>
        /// Creates a jump to a context string.
        /// </summary>
        /// <param name="contextName">The target context string.</param>
        /// <returns>The link.</returns>
        public static HlpLink JumpTo(string contextName) => new(HlpLinkKind.Jump) { ContextName = contextName };

        /// <summary>
        /// Creates a popup of a context string.
        /// </summary>
        /// <param name="contextName">The target context string.</param>
        /// <returns>The link.</returns>
        public static HlpLink PopupOf(string contextName) => new(HlpLinkKind.Popup) { ContextName = contextName };
    }
}
