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

using System.Text;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// The look of a part of a text.
    /// </summary>
    /// <param name="Start">Where the part starts, in characters.</param>
    /// <param name="Length">The length of the part.</param>
    /// <param name="Classes">Its CSS classes.</param>
    public sealed record TextStyle(int Start, int Length, string Classes);

    /// <summary>
    /// Plain text of which some parts look different.
    /// </summary>
    /// <param name="Text">The text.</param>
    /// <param name="Styles">The parts that look different, in order. They do not overlap.</param>
    public sealed record StyledText(string Text, IReadOnlyList<TextStyle> Styles) {
        public StyledText(string text) : this(text, []) {
        }

        public bool Equals(StyledText? other) => other is not null && Text == other.Text && Styles.SequenceEqual(other.Styles);
        public override int GetHashCode() => Text.GetHashCode();
        public override string ToString() => Text;
    }

    /// <summary>
    /// Puts a <see cref="StyledText"/> together.
    /// </summary>
    sealed class StyledTextBuilder {
        readonly StringBuilder text = new();
        readonly List<TextStyle> styles = [];

        public int Length => text.Length;

        /// <summary>
        /// The last character, or a line break if there is none yet.
        /// </summary>
        public char Last => text.Length == 0 ? '\n' : text[^1];

        public void Append(char ch) => text.Append(ch);

        /// <param name="value">The text to add.</param>
        /// <param name="classes">Its CSS classes, or null to add it as it is.</param>
        public void Append(string? value, string? classes = null) {
            if (!string.IsNullOrEmpty(value)) {
                if (classes is not null) {
                    styles.Add(new TextStyle(text.Length, value.Length, classes));
                }
                text.Append(value);
            }
        }

        public void Append(StyledText value) {
            styles.AddRange(value.Styles.Select(x => x with { Start = x.Start + text.Length }));
            text.Append(value.Text);
        }

        /// <summary>
        /// Removes these characters from the end.
        /// </summary>
        public void TrimEnd(params ReadOnlySpan<char> characters) {
            while (text.Length > 0 && characters.Contains(text[^1])) {
                text.Length--;
            }
            while (styles.Count > 0 && styles[^1].Start + styles[^1].Length > text.Length) {
                TextStyle last = styles[^1];
                styles.RemoveAt(styles.Count - 1);
                if (last.Start < text.Length) {
                    styles.Add(last with { Length = text.Length - last.Start });
                }
            }
        }

        public StyledText ToText() => new(text.ToString(), [.. styles]);
    }
}
