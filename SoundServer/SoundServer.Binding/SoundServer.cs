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

using System.Net.Http;
using System.Threading.Tasks;

namespace SoundServer.Binding {
    /// <summary>
    /// Sound server api
    /// </summary>
    public class SoundServer {
        public static readonly SoundServer Instance = new();

        static readonly string[] SYSTEM_MAP = new[] { "sys11", "sys10", "sys8", "sys7", "sys7", "sys7", "sysxp", "sys98" };

        static readonly HttpClient CLIENT = new();
        readonly Settings settings = new();

        public Settings Settings {
            get {
                return settings;
            }
        }

        public async Task<bool> TryPlayAsync(string aesthetic, string error) {
            if (!settings.IsEnabled || settings.Target is null)
                return true;

            try {
                using var content = new StringContent(string.Empty);
                using var response = await CLIENT.PostAsync($"{settings.Target}{aesthetic}/{error}/", content);
                return response.IsSuccessStatusCode;
            } catch (HttpRequestException) {
                return false;
            } catch (TaskCanceledException) {
                return false;
            }
        }

        public Task<bool> TryPlayAsync(int classicUIAesthetic, string? error) {
            if (error is null) {
                return Task.FromResult(false);
            }
            return TryPlayAsync(SYSTEM_MAP[classicUIAesthetic], error);
        }
    }
}
