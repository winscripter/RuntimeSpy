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

namespace RuntimeSpy.ProjectSystem.Core.Utils {
    static class NameUtils {
        /// <summary>
        /// Numeric suffix helper method. Examples of name transforms it does:
        /// <list type="bullet">
        ///   <item>Foo -> Foo2</item>
        ///   <item>Foo5 -> Foo6</item>
        ///   <item>Foo200 -> Foo201</item>
        ///   <item>Foo2Foo -> Foo2Foo2</item>
        /// </list>
        /// </summary>
        /// <param name="name">Input string.</param>
        /// <returns>String with numeric suffix.</returns>
        public static string GenerateUniqueName(string name) {
            int i = name.Length;

            while (i > 0 && char.IsAsciiDigit(name[i - 1]))
                i--;

            if (i == name.Length)
                return name + "2";

            char[] chars = name.ToCharArray();

            for (int j = chars.Length - 1; j >= i; j--) {
                if (chars[j] < '9') {
                    chars[j]++;
                    return new string(chars);
                }

                chars[j] = '0';
            }

            return name[..i] + "1" + new string(chars, i, chars.Length - i);
        }
    }
}
