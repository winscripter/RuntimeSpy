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
using System.Text;
using System.Threading;

namespace RuntimeSpy.Extensions.HelpViewer.Core {
    /// <summary>
    /// Gives access to the ANSI code pages that help files are written in.
    /// </summary>
    public static class HelpEncodings {
        static int registered;

        /// <summary>
        /// Registers the code page encoding provider once, so that Windows ANSI code pages can be used.
        /// </summary>
        public static void EnsureRegistered() {
            if (Interlocked.Exchange(ref registered, 1) == 0) {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            }
        }

        /// <summary>
        /// Gets an ANSI encoding, falling back to Latin-1 when the code page is unavailable.
        /// </summary>
        /// <param name="codePage">The Windows code page number.</param>
        /// <returns>The encoding.</returns>
        public static Encoding GetAnsiEncoding(int codePage) {
            EnsureRegistered();
            try {
                return Encoding.GetEncoding(codePage);
            } catch (Exception ex) when ((ex is NotSupportedException) || (ex is ArgumentException)) {
                return Encoding.Latin1;
            }
        }

        /// <summary>
        /// Gets the ANSI code page of a GDI character set, as stored in WinHelp files.
        /// </summary>
        /// <param name="charset">The character set, such as 204 for <c>RUSSIAN_CHARSET</c>.</param>
        /// <returns>The code page, or 1252 if the character set is unknown.</returns>
        public static int GetCodePageFromCharset(int charset) {
            switch (charset) {
                case 128: return 932;
                case 129: return 949;
                case 134: return 936;
                case 136: return 950;
                case 161: return 1253;
                case 162: return 1254;
                case 163: return 1258;
                case 177: return 1255;
                case 178: return 1256;
                case 186: return 1257;
                case 204: return 1251;
                case 222: return 874;
                case 238: return 1250;
                default: return 1252;
            }
        }
    }
}
