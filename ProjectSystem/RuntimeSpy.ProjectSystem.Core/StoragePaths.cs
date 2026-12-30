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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Converts between the Windows paths the user sees (C:\source\repos) and the paths of the virtual
    /// disk (/C/source/repos), and checks file names against the Windows rules.
    /// </summary>
    public static class StoragePaths {
        static readonly UPath DRIVE_ROOT = "/C";
        static readonly char[] INVALID_NAME_CHARS = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };

        static readonly HashSet<string> RESERVED_NAMES = new(StringComparer.OrdinalIgnoreCase) {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        /// <summary>
        /// The folder of the virtual disk that holds drive C:.
        /// </summary>
        public static UPath DriveRoot => DRIVE_ROOT;

        /// <summary>
        /// Gets the Windows path of a virtual disk path.
        /// </summary>
        /// <param name="path">A path such as /C/source.</param>
        /// <returns>A path such as C:\source.</returns>
        public static string ToDisplay(UPath path) {
            string full = path.FullName;
            if (full == DRIVE_ROOT.FullName) {
                return "C:\\";
            }
            return full.StartsWith(DRIVE_ROOT.FullName + "/", StringComparison.Ordinal)
                ? "C:\\" + full[(DRIVE_ROOT.FullName.Length + 1)..].Replace('/', '\\')
                : full;
        }

        /// <summary>
        /// Resolves a Windows path to a virtual disk path. The path does not have to exist. The parts that
        /// do exist take the casing stored on the disk, because the disk itself is case-sensitive.
        /// </summary>
        /// <param name="fileSystem">The file system of the virtual disk.</param>
        /// <param name="text">A path on drive C:, with either kind of slash.</param>
        /// <returns>The path on the virtual disk.</returns>
        /// <exception cref="ArgumentException">The path is not an absolute path on drive C:, or a part of it is not a valid name.</exception>
        public static UPath Parse(IFileSystem fileSystem, string text) {
            string path = text.Trim().Replace('/', '\\');
            bool isOnDrive = path.StartsWith("C:", StringComparison.OrdinalIgnoreCase) && (path.Length == 2 || path[2] == '\\');
            if (!isOnDrive) {
                throw new ArgumentException($"'{text}' is not a full path on drive C:, such as C:\\source\\repos.", nameof(text));
            }

            UPath current = DRIVE_ROOT;
            foreach (string segment in path[2..].Split('\\', StringSplitOptions.RemoveEmptyEntries)) {
                EnsureValidName(segment);
                current = FindChild(fileSystem, current, segment) ?? UPath.Combine(current, segment);
            }
            return current;
        }

        /// <summary>
        /// Finds a file or folder by name, ignoring case.
        /// </summary>
        /// <param name="fileSystem">The file system.</param>
        /// <param name="folder">The folder to look in. It does not have to exist.</param>
        /// <param name="name">The name.</param>
        /// <returns>The path with the casing stored on the disk, or null.</returns>
        public static UPath? FindChild(IFileSystem fileSystem, UPath folder, string name) {
            if (!fileSystem.DirectoryExists(folder)) {
                return null;
            }
            foreach (UPath entry in fileSystem.EnumeratePaths(folder, "*", SearchOption.TopDirectoryOnly, SearchTarget.Both)) {
                if (string.Equals(entry.GetName(), name, StringComparison.OrdinalIgnoreCase)) {
                    return entry;
                }
            }
            return null;
        }

        /// <summary>
        /// Checks a file or folder name against the Windows rules.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>Why the name is not valid, or null if it is valid.</returns>
        public static string? ValidateName(string name) {
            if (string.IsNullOrWhiteSpace(name)) {
                return "The name cannot be empty.";
            }
            if (name.IndexOfAny(INVALID_NAME_CHARS) >= 0 || name.Any(char.IsControl)) {
                return "A name can't contain control characters or any of the following: \\ / : * ? \" < > |";
            }
            if (name.EndsWith('.') || name.EndsWith(' ')) {
                return "A name can't end with a period or a space.";
            }
            if (name.Length > 255) {
                return "The name is too long. Use at most 255 characters.";
            }
            string stem = name.Split('.')[0];
            return RESERVED_NAMES.Contains(stem) ? $"'{stem}' is a reserved device name. Choose another name." : null;
        }

        /// <summary>
        /// Throws if a name is not valid.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <exception cref="ArgumentException">The name is not valid; the message says why.</exception>
        public static void EnsureValidName(string name) {
            if (ValidateName(name) is string problem) {
                throw new ArgumentException(problem);
            }
        }
    }
}
