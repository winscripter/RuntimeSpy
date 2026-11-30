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
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace RuntimeSpy.Contracts.Application.Menus {
    /// <summary>
    /// A keyboard shortcut of a menu item, such as Ctrl+Shift+S.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The key is a letter or digit (stored uppercase), or a key name as browsers report it:
    /// <c>F1</c>..<c>F12</c>, <c>Enter</c>, <c>Delete</c>, <c>Insert</c>, <c>Home</c>, <c>End</c>,
    /// <c>PageUp</c>, <c>PageDown</c>, <c>ArrowLeft</c>, ...
    /// </para>
    /// <para>
    /// Browsers keep some shortcuts for themselves (Ctrl+N, Ctrl+T, Ctrl+W, Ctrl+Shift+N, ...)
    /// and never give them to the page, so avoid those for new items.
    /// </para>
    /// </remarks>
    public readonly struct MenuShortcut : IEquatable<MenuShortcut> {
        /// <summary>
        /// Creates a shortcut.
        /// </summary>
        /// <param name="key">The key, such as "S" or "F5". Letters are stored uppercase.</param>
        /// <param name="ctrl">Whether Ctrl must be held.</param>
        /// <param name="alt">Whether Alt must be held.</param>
        /// <param name="shift">Whether Shift must be held.</param>
        /// <exception cref="ArgumentException"><paramref name="key"/> is empty, or a modifier name.</exception>
        public MenuShortcut(string key, bool ctrl = false, bool alt = false, bool shift = false) {
            if (string.IsNullOrWhiteSpace(key)) {
                throw new ArgumentException("The key of a shortcut cannot be empty.", nameof(key));
            }
            if (IsModifierName(key)) {
                throw new ArgumentException($"'{key}' is a modifier, not a key.", nameof(key));
            }
            Key = key.Length == 1 ? key.ToUpperInvariant() : key;
            Ctrl = ctrl;
            Alt = alt;
            Shift = shift;
        }

        public string Key { get; }

        public bool Ctrl { get; }

        public bool Alt { get; }

        public bool Shift { get; }

        /// <summary>
        /// Parses text such as "Ctrl+Shift+S" or "F5". Modifiers can come in any order and any casing.
        /// </summary>
        /// <param name="text">The text to parse.</param>
        /// <returns>The shortcut.</returns>
        /// <exception cref="FormatException">The text is not a shortcut.</exception>
        public static MenuShortcut Parse(string text) {
            if (TryParse(text, out MenuShortcut shortcut)) {
                return shortcut;
            }
            throw new FormatException($"'{text}' is not a keyboard shortcut. Use a form like \"Ctrl+Shift+S\" or \"F5\".");
        }

        /// <summary>
        /// Parses text such as "Ctrl+Shift+S" or "F5".
        /// </summary>
        /// <param name="text">The text to parse.</param>
        /// <param name="shortcut">The shortcut, if the text is one.</param>
        /// <returns>Whether the text is a shortcut.</returns>
        public static bool TryParse(string? text, out MenuShortcut shortcut) {
            shortcut = default;
            if (string.IsNullOrWhiteSpace(text)) {
                return false;
            }
            // "Ctrl++" means Ctrl and the plus key.
            string s = text!.Trim();
            string? key = null;
            if (s.EndsWith("++", StringComparison.Ordinal)) {
                key = "+";
                s = s.Substring(0, s.Length - 2);
            }
            bool ctrl = false;
            bool alt = false;
            bool shift = false;
            string[] parts = s.Length == 0 ? new string[0] : s.Split('+');
            for (int i = 0; i < parts.Length; i++) {
                string part = parts[i].Trim();
                if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || part.Equals("Control", StringComparison.OrdinalIgnoreCase)) {
                    ctrl = true;
                } else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase)) {
                    alt = true;
                } else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase)) {
                    shift = true;
                } else if (key == null && i == parts.Length - 1 && part.Length > 0) {
                    key = part;
                } else {
                    return false;
                }
            }
            if (key == null) {
                return false;
            }
            shortcut = new MenuShortcut(key, ctrl, alt, shift);
            return true;
        }

        /// <summary>
        /// Gets the text of the shortcut, such as "Ctrl+Shift+S": modifiers in the order Ctrl, Alt, Shift.
        /// This is also the form the IDE matches key presses against.
        /// </summary>
        /// <returns>The text of the shortcut.</returns>
        public override string ToString() {
            if (Key == null) {
                return "";
            }
            StringBuilder sb = new();
            if (Ctrl) {
                sb.Append("Ctrl+");
            }
            if (Alt) {
                sb.Append("Alt+");
            }
            if (Shift) {
                sb.Append("Shift+");
            }
            return sb.Append(Key).ToString();
        }

        public bool Equals(MenuShortcut other) {
            return Key == other.Key && Ctrl == other.Ctrl && Alt == other.Alt && Shift == other.Shift;
        }

        public override bool Equals([NotNullWhen(true)] object? obj) {
            return obj is MenuShortcut other && Equals(other);
        }

        public override int GetHashCode() {
            return HashCode.Combine(Key, Ctrl, Alt, Shift);
        }

        public static bool operator ==(MenuShortcut left, MenuShortcut right) {
            return left.Equals(right);
        }

        public static bool operator !=(MenuShortcut left, MenuShortcut right) {
            return !left.Equals(right);
        }

        private static bool IsModifierName(string key) {
            return key.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)
                || key.Equals("Control", StringComparison.OrdinalIgnoreCase)
                || key.Equals("Alt", StringComparison.OrdinalIgnoreCase)
                || key.Equals("Shift", StringComparison.OrdinalIgnoreCase);
        }
    }
}
