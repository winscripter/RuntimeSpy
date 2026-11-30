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

using System.Globalization;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Character classification, which the C runtime's isw* functions use.
    //
    // Characters are classified by their Unicode general category (the same on every
    // host), close to what Windows reports. Only CT_CTYPE1 is supported: the bidirectional
    // (CT_CTYPE2) and text-processing (CT_CTYPE3) types fail with ERROR_INVALID_FLAGS.
    public partial class WindowsMethods {
        // dwInfoType.
        private const uint CT_CTYPE1 = 1;

        // CT_CTYPE1 types.
        private const ushort C1_UPPER = 0x0001;
        private const ushort C1_LOWER = 0x0002;
        private const ushort C1_DIGIT = 0x0004;
        private const ushort C1_SPACE = 0x0008;
        private const ushort C1_PUNCT = 0x0010;
        private const ushort C1_CNTRL = 0x0020;
        private const ushort C1_BLANK = 0x0040;
        private const ushort C1_XDIGIT = 0x0080;
        private const ushort C1_ALPHA = 0x0100;
        private const ushort C1_DEFINED = 0x0200;

        /// <summary>
        /// Classifies each character of a string.
        /// </summary>
        /// <param name="dwInfoType">CT_CTYPE1.</param>
        /// <param name="lpSrcStr">The string.</param>
        /// <param name="cchSrc">Its length in characters, or -1 if it's null-terminated (the terminator is classified too).</param>
        /// <param name="lpCharType">Receives one WORD of C1_* flags per character.</param>
        /// <returns>
        /// Whether it worked; otherwise ERROR_INVALID_FLAGS for another info type, or
        /// ERROR_INVALID_PARAMETER for a NULL pointer, the same buffer twice, or a bad length.
        /// </returns>
        /// <exception cref="VMAccessViolationException">A buffer isn't accessible; on Windows the program would crash too.</exception>
        public bool GetStringTypeW(uint dwInfoType, ulong lpSrcStr, int cchSrc, ulong lpCharType) {
            if (lpSrcStr == 0 || lpCharType == 0 || lpSrcStr == lpCharType || cchSrc == 0 || cchSrc < -1) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            if (dwInfoType != CT_CTYPE1) {
                SetLastError(ERROR_INVALID_FLAGS);
                return false;
            }

            for (ulong i = 0; cchSrc == -1 || i < (ulong)cchSrc; i++) {
                ushort c = ReadWideChar(lpSrcStr + (i * 2));
                WriteWideChar(lpCharType + (i * 2), GetCharType1((char)c));

                if (cchSrc == -1 && c == 0)
                    break;
            }

            return true;
        }

        /// <summary>
        /// Classifies each character of a string, as GetStringTypeW does: the locale
        /// doesn't change how Unicode characters are classified.
        /// </summary>
        /// <param name="Locale">A locale; ignored.</param>
        /// <inheritdoc cref="GetStringTypeW"/>
        public bool GetStringTypeExW(uint Locale, uint dwInfoType, ulong lpSrcStr, int cchSrc, ulong lpCharType) {
            return GetStringTypeW(dwInfoType, lpSrcStr, cchSrc, lpCharType);
        }

        /// <summary>
        /// A character's CT_CTYPE1 flags.
        /// </summary>
        private static ushort GetCharType1(char c) {
            ushort type;

            switch (CharUnicodeInfo.GetUnicodeCategory(c)) {
                case UnicodeCategory.UppercaseLetter:
                    type = C1_ALPHA | C1_UPPER;
                    break;
                case UnicodeCategory.LowercaseLetter:
                    type = C1_ALPHA | C1_LOWER;
                    break;
                case UnicodeCategory.TitlecaseLetter:
                case UnicodeCategory.ModifierLetter:
                case UnicodeCategory.OtherLetter:
                case UnicodeCategory.NonSpacingMark:
                case UnicodeCategory.SpacingCombiningMark:
                case UnicodeCategory.EnclosingMark:
                    type = C1_ALPHA;
                    break;
                case UnicodeCategory.DecimalDigitNumber:
                    type = C1_DIGIT;
                    break;
                case UnicodeCategory.LetterNumber:
                case UnicodeCategory.OtherNumber:
                case UnicodeCategory.ConnectorPunctuation:
                case UnicodeCategory.DashPunctuation:
                case UnicodeCategory.OpenPunctuation:
                case UnicodeCategory.ClosePunctuation:
                case UnicodeCategory.InitialQuotePunctuation:
                case UnicodeCategory.FinalQuotePunctuation:
                case UnicodeCategory.OtherPunctuation:
                case UnicodeCategory.MathSymbol:
                case UnicodeCategory.CurrencySymbol:
                case UnicodeCategory.ModifierSymbol:
                case UnicodeCategory.OtherSymbol:
                    type = C1_PUNCT;
                    break;
                case UnicodeCategory.SpaceSeparator:
                    type = C1_SPACE | C1_BLANK;
                    break;
                case UnicodeCategory.LineSeparator:
                case UnicodeCategory.ParagraphSeparator:
                    type = C1_SPACE;
                    break;
                case UnicodeCategory.Control:
                    // Tab is blank; tab, \n, \v, \f and \r are white space.
                    type = C1_CNTRL;

                    if (c >= '\t' && c <= '\r')
                        type |= C1_SPACE;

                    if (c == '\t')
                        type |= C1_BLANK;

                    break;
                case UnicodeCategory.Format:
                case UnicodeCategory.Surrogate:
                case UnicodeCategory.PrivateUse:
                    type = 0;
                    break;
                default: // OtherNotAssigned
                    return 0;
            }

            if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))
                type |= C1_XDIGIT;

            return (ushort)(type | C1_DEFINED);
        }
    }
}
