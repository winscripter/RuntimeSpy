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

using System.Text.Json;

namespace devenv.Tools {
    public sealed class UnicodeCharacter {
        public static readonly UnicodeCharacter[] All = new UnicodeCharacter[0x110000];

        public int CodePoint { get; init; }
        public string Name { get; init; } = "";
        public string GeneralCategory { get; init; } = "";
        public int CanonicalCombiningClass { get; init; }
        public string BidiClass { get; init; } = "";
        public string DecompositionMapping { get; init; } = "";
        public string DecimalDigitValue { get; init; } = "";
        public string DigitValue { get; init; } = "";
        public string NumericValue { get; init; } = "";
        public string BidiMirrored { get; init; } = "";
        public string Unicode1Name { get; init; } = "";
        public string ISOComment { get; init; } = "";
        public int? SimpleUppercaseMapping { get; init; }
        public int? SimpleLowercaseMapping { get; init; }
        public int? SimpleTitlecaseMapping { get; init; }

        public static async Task InitAllAsync(HttpClient httpClient) {
            HttpResponseMessage message = await httpClient.GetAsync("/data/UnicodeData.txt");
            message.EnsureSuccessStatusCode();

            await using Stream streamData = await message.Content.ReadAsStreamAsync();
            using StreamReader sr = new(streamData);
            string? line;

            while ((line = await sr.ReadLineAsync()) is not null) {
                UnicodeCharacter character = ParseUnicodeLine(line);
                All[character.CodePoint] = character;
            }

            message.Dispose();
        }

        static UnicodeCharacter ParseUnicodeLine(string line) {
            string[] fields = line.Split(';');

            return new UnicodeCharacter {
                CodePoint = Convert.ToInt32(fields[0], 16),
                Name = fields[1],
                GeneralCategory = fields[2],
                CanonicalCombiningClass = int.Parse(fields[3]),
                BidiClass = fields[4],
                DecompositionMapping = fields[5],
                DecimalDigitValue = fields[6],
                DigitValue = fields[7],
                NumericValue = fields[8],
                BidiMirrored = fields[9],
                Unicode1Name = fields[10],
                ISOComment = fields[11],
                SimpleUppercaseMapping = ParseHex(fields[12]),
                SimpleLowercaseMapping = ParseHex(fields[13]),
                SimpleTitlecaseMapping = ParseHex(fields[14])
            };
        }

        static int? ParseHex(string value) {
            return string.IsNullOrEmpty(value)
                ? null
                : Convert.ToInt32(value, 16);
        }
    }
}
