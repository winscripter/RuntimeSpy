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

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// Windows path rules for paths inside the VM, shared by the file APIs and the loader.
    /// </summary>
    internal static class Win32Path {
        /// <summary>
        /// The longest path Windows accepts, in UTF-16 characters.
        /// </summary>
        public const int MaxPathChars = 32767;

        // Win32 error codes (winerror.h) this helper reports.
        public const uint ERROR_SUCCESS = 0;
        public const uint ERROR_PATH_NOT_FOUND = 3;
        public const uint ERROR_BAD_NETPATH = 53;
        public const uint ERROR_INVALID_NAME = 123;
        public const uint ERROR_FILENAME_EXCED_RANGE = 206;

        /// <summary>
        /// Turns a path as a program passed it into a normalized full path such as
        /// <c>C:\Dir\File.txt</c>, the way Windows does (GetFullPathName).
        /// </summary>
        /// <param name="path">The path.</param>
        /// <param name="currentDirectory">The current directory relative paths resolve against: a normalized full path ending in a backslash.</param>
        /// <param name="fullPath">The normalized full path, or an empty string on failure.</param>
        /// <param name="validateNames">
        /// Whether to reject characters that can't appear in file names, such as
        /// wildcards. APIs that open or create files validate; GetFullPathName doesn't.
        /// </param>
        /// <returns>ERROR_SUCCESS, or a Win32 error code.</returns>
        /// <remarks>
        /// Handles <c>/</c> as a separator, drive-relative (<c>C:file</c>), root-relative
        /// (<c>\file</c>) and relative paths, <c>.</c> and <c>..</c>, the <c>\\?\</c> prefix,
        /// and trailing dots and spaces, which Windows strips from names. UNC paths and
        /// device names (CON, NUL, …) are not supported yet.
        /// </remarks>
        public static uint TryGetFullPath(string path, string currentDirectory, out string fullPath, bool validateNames = true) {
            fullPath = string.Empty;

            if (path.Length == 0)
                return ERROR_PATH_NOT_FOUND;

            bool verbatim = path.StartsWith(@"\\?\", StringComparison.Ordinal);

            if (verbatim)
                path = path.Substring(4);

            path = path.Replace('/', '\\');

            if (path.StartsWith(@"\\", StringComparison.Ordinal))
                return ERROR_BAD_NETPATH;

            string combined;

            if (path.Length >= 2 && path[1] == ':') {
                if (!char.IsAsciiLetter(path[0]))
                    return ERROR_INVALID_NAME;

                char drive = char.ToUpperInvariant(path[0]);
                string rest = path.Substring(2);

                if (rest.StartsWith('\\'))
                    combined = drive + ":" + rest;
                else if (drive == currentDirectory[0])
                    combined = currentDirectory + rest;
                else
                    combined = drive + @":\" + rest;
            } else if (path.StartsWith('\\')) {
                combined = currentDirectory.Substring(0, 2) + path;
            } else {
                combined = currentDirectory + path;
            }

            List<string> segments = new();

            foreach (string raw in combined.Substring(3).Split('\\')) {
                if (raw.Length == 0 || raw == ".")
                    continue;

                if (raw == "..") {
                    if (segments.Count > 0)
                        segments.RemoveAt(segments.Count - 1);
                    continue;
                }

                string segment = verbatim ? raw : raw.TrimEnd('.', ' ');

                if (segment.Length == 0)
                    continue;

                if (validateNames) {
                    foreach (char c in segment) {
                        if (c < 32 || c is '<' or '>' or ':' or '"' or '|' or '?' or '*')
                            return ERROR_INVALID_NAME;
                    }
                }

                segments.Add(segment);
            }

            string result = combined.Substring(0, 3) + string.Join('\\', segments);

            if (result.Length > MaxPathChars)
                return ERROR_FILENAME_EXCED_RANGE;

            fullPath = result;
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// The directory part of a normalized full path, ending in a backslash.
        /// </summary>
        /// <param name="fullPath">A normalized full path such as <c>C:\Dir\File.txt</c>.</param>
        /// <returns>For example <c>C:\Dir\</c>.</returns>
        public static string GetDirectory(string fullPath) {
            int separator = fullPath.LastIndexOf('\\');
            return separator < 0 ? fullPath : fullPath.Substring(0, separator + 1);
        }

        /// <summary>
        /// The last component of a path.
        /// </summary>
        /// <param name="path">A path or a bare file name.</param>
        /// <returns>For example <c>File.txt</c>.</returns>
        public static string GetFileName(string path) {
            int separator = path.LastIndexOfAny(new[] { '\\', '/' });
            return separator < 0 ? path : path.Substring(separator + 1);
        }
    }
}
