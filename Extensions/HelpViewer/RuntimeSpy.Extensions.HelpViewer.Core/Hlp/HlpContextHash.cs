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
    /// Computes the hash that WinHelp stores instead of a context string. Context strings are
    /// case-insensitive, so letters hash the same in both cases.
    /// </summary>
    public static class HlpContextHash {
        /// <summary>
        /// Computes the hash of a context string.
        /// </summary>
        /// <param name="contextName">The context string, such as <c>IDH_CONTENTS</c>.</param>
        /// <returns>The hash.</returns>
        public static int Compute(string contextName) {
            int hash = 0;
            foreach (char c in contextName) {
                hash = unchecked((hash * 43) + Weight(c));
            }
            return hash;
        }

        static int Weight(char c) {
            if ((c >= 'a') && (c <= 'z')) {
                c = (char)(c - 32);
            }
            switch (c) {
                case '0': return 10;
                case '!': return 11;
                case '.': return 12;
                case '_': return 13;
                default: return (sbyte)unchecked((byte)(c - 0x30));
            }
        }
    }
}
