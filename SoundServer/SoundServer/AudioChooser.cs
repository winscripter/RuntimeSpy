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

namespace SoundServer {
    /// <summary>
    /// Picks where to get audio files from.
    /// </summary>
    static class AudioChooser {
        const string SOUNDS_PATH = "sounds";

        public static string? GetBestFolder(Aesthetic aesthetic, ILogger logger) {
            if (!Enum.IsDefined(aesthetic)) {
                logger.LogInformation("That's an unknown kind of system!  Make sure this version is compatible.");
                return null;
            }

            string bestTarget = Path.Combine(SOUNDS_PATH, aesthetic.ToString());
            if (!Directory.Exists(bestTarget)) {
                // try default
                bestTarget = Path.Combine(SOUNDS_PATH, "default");
                if (!Directory.Exists(bestTarget)) {
                    // Just don't play anything
                    return null;
                }
            }

            return bestTarget;
        }
    }
}
