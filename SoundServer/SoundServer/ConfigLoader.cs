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

using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SoundServer {
    sealed class SoundServerConfig {
        [JsonPropertyName("target")]
        public string? Target { get; set; }
    }

    static class ConfigLoader {
        static readonly SoundServerConfig DEFAULT_CONFIG = new() { Target = "http://localhost:17389/" };
        const string CONFIG_FILE_NAME = "config.json";

        public static SoundServerConfig LoadConfig(ILogger logger) {
            SoundServerConfig ssc = LoadConfigInternal(logger);
            if (ssc.Target is null) {
                logger.LogError("The target value in your configuration is null or isn't defined.  We will use a default value.");
                ssc = DEFAULT_CONFIG;
            }

            if (ssc.Target?.StartsWith("https://") == true) {
                logger.LogWarning("Your target is an https.  We don't support https; are you sure you got that right?");
            }

            return ssc;
        }

        static SoundServerConfig LoadConfigInternal(ILogger logger) {
            if (File.Exists(CONFIG_FILE_NAME)) {
                try {
                    using FileStream fs = File.OpenRead(CONFIG_FILE_NAME);
                    SoundServerConfig? ssc = JsonSerializer.Deserialize<SoundServerConfig>(fs);
                    if (ssc is not null) {
                        return ssc;
                    } else {
                        logger.LogWarning("Your config.json file exists, but it just contains null.  This isn't a correct configuration format.  We're using default settings.");
                    }
                } catch (Exception ex) {
                    logger.LogError("We couldn't load your config.json file because of the following error.  We're using default settings.\r\n{ex}", ex);
                }
            } else {
                logger.LogInformation("Using default settings.  You can override the target IP and port using the config.json file.");
            }

            return DEFAULT_CONFIG;
        }
    }
}
