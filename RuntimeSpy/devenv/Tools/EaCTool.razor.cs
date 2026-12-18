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

using System.Security.Cryptography;
using System.Text;

namespace devenv.Tools {
    public partial class EaCTool {
        static readonly Encoding[] ENCODINGS = [
            Encoding.UTF8,
            Encoding.Latin1,
            Encoding.Unicode,
            Encoding.ASCII,
            Encoding.UTF32,
            Encoding.BigEndianUnicode
        ];

        static readonly HashAlgorithm[] HASH_ALGORITHMS = [
            SHA1.Create(),
            SHA256.Create(),
            SHA384.Create(),
            SHA512.Create()
        ];

        static string GetHashAlgorithmName(HashAlgorithm algo) {
            return algo switch {
                SHA1 => "SHA1",
                SHA256 => "SHA256",
                SHA384 => "SHA384",
                SHA512 => "SHA512",
                _ => "???"
            };
        }

        int activePage = 0;

        string hashingCurrentText = string.Empty;
        string hashingOutputText = string.Empty;
        int hashingSelectedEncodingIndex = 0;
        int hashingAlgorithmSelectedIndex = 0;

        string base64CurrentText = string.Empty;
        string base64OutputText = string.Empty;
        int base64SelectedEncodingIndex = 0;

        string nfCurrentNumber = string.Empty;

        string uscCurrentText = string.Empty;
        string uscOutputText = string.Empty;

        string ulCurrentChar = string.Empty;
        string ulInfo = string.Empty;

        string utcInputTimestamp = string.Empty;
        DateTime utcOutputTimestamp = default;
        DateTime utc2InputTimestamp = default;
        string utc2OutputTimestamp = string.Empty;

        string jseInput = string.Empty;
        string jseOutput = string.Empty;
        string jsueInput = string.Empty;
        string jsueOutput = string.Empty;

        string hxeInput = string.Empty;
        string hxeOutput = string.Empty;
        string hxueInput = string.Empty;
        string hxueOutput = string.Empty;

        string PageClass(int i) => i == activePage ? "" : "hidden-item";

        void SetPage(int i) {
            activePage = i;
            StateHasChanged();
        }
    }
}
