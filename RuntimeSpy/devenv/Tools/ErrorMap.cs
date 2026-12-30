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
using System.Text.Json.Serialization;

namespace devenv.Tools {
    sealed class ErrorMap {
        public static ErrorMap[] All = [];

        [JsonPropertyName("title")] public string Title { get; set; } = string.Empty;
        [JsonPropertyName("code")] public long Code { get; set; }
        [JsonPropertyName("msg")] public string Message { get; set; } = string.Empty;

        public static async Task LoadAllAsync(HttpClient httpClient) {
            HttpResponseMessage message = await httpClient.GetAsync("/data/NTErrorMap.json");
            message.EnsureSuccessStatusCode();

            await using Stream streamData = await message.Content.ReadAsStreamAsync();
            All = await JsonSerializer.DeserializeAsync<ErrorMap[]>(streamData)
                ?? throw new InvalidOperationException("Data is null");

            message.Dispose();
        }
    }
}
