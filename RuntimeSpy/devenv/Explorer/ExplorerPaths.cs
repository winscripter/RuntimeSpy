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
using Zio;

namespace devenv.Explorer {
    /// <summary>
    /// Converts between disk paths (<c>/C/System</c>) and the Windows paths the VM and the
    /// user see (<c>C:\System</c>), and holds the Explorer-style names, icons and size texts.
    /// </summary>
    internal static class ExplorerPaths {
        /// <summary>
        /// The disk folder holding drive C:, see <c>VMDisk</c>.
        /// </summary>
        public static readonly UPath DriveRoot = "/C";

        public const string DriveLabel = "Local Disk (C:)";

        private static readonly char[] InvalidNameChars = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };

        private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase) {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        /// <summary>
        /// Gets the Windows path of a disk path, such as <c>C:\System</c> for <c>/C/System</c>.
        /// </summary>
        public static string ToDisplay(UPath path) {
            string full = path.FullName;
            if (full == DriveRoot.FullName) {
                return "C:\\";
            }
            if (full.StartsWith(DriveRoot.FullName + "/", StringComparison.Ordinal)) {
                return "C:\\" + full.Substring(DriveRoot.FullName.Length + 1).Replace('/', '\\');
            }
            return full;
        }

        /// <summary>
        /// Gets the name shown for a folder in titles and the tree: its name, or the drive label for C:\.
        /// </summary>
        public static string GetDisplayName(UPath path) {
            return path == DriveRoot ? DriveLabel : path.GetName();
        }

        /// <summary>
        /// Resolves what the user typed in the address bar to an existing folder. Accepts
        /// <c>C:</c>, <c>c:\system</c>, <c>C:/System/</c>, <c>/C/System</c>, <c>.</c> and <c>..</c>.
        /// Names match case-insensitively, as on Windows.
        /// </summary>
        public static bool TryParseFolder(IFileSystem fs, string text, out UPath folder) {
            folder = default;
            string s = text.Trim().Replace('/', '\\');
            if (s.StartsWith("\\C", StringComparison.OrdinalIgnoreCase) && (s.Length == 2 || s[2] == '\\')) {
                s = "C:" + s.Substring(2);
            }
            if (s.Length < 2 || char.ToUpperInvariant(s[0]) != 'C' || s[1] != ':') {
                return false;
            }

            List<UPath> stack = new() { DriveRoot };
            foreach (string segment in s.Substring(2).Split('\\', StringSplitOptions.RemoveEmptyEntries)) {
                if (segment == ".") {
                    continue;
                }
                if (segment == "..") {
                    if (stack.Count > 1) {
                        stack.RemoveAt(stack.Count - 1);
                    }
                    continue;
                }
                if (!TryFindChild(fs, stack[stack.Count - 1], segment, directoriesOnly: true, out UPath child)) {
                    return false;
                }
                stack.Add(child);
            }
            folder = stack[stack.Count - 1];
            return true;
        }

        /// <summary>
        /// Finds an entry of a folder by name, case-insensitively, returning the casing stored on disk.
        /// </summary>
        public static bool TryFindChild(IFileSystem fs, UPath folder, string name, bool directoriesOnly, out UPath found) {
            SearchTarget target = directoriesOnly ? SearchTarget.Directory : SearchTarget.Both;
            foreach (UPath entry in fs.EnumeratePaths(folder, "*", SearchOption.TopDirectoryOnly, target)) {
                if (string.Equals(entry.GetName(), name, StringComparison.OrdinalIgnoreCase)) {
                    found = entry;
                    return true;
                }
            }
            found = default;
            return false;
        }

        /// <summary>
        /// Gets whether <paramref name="path"/> is <paramref name="folder"/> or somewhere inside it.
        /// </summary>
        public static bool IsSameOrInside(UPath path, UPath folder) {
            string p = path.FullName;
            string f = folder.FullName;
            return p == f || p.StartsWith(f.EndsWith('/') ? f : f + "/", StringComparison.Ordinal);
        }

        /// <summary>
        /// Checks a file or folder name against the Windows rules.
        /// </summary>
        /// <returns><see langword="null"/> if the name is valid, otherwise why it is not.</returns>
        public static string? ValidateName(string name) {
            if (string.IsNullOrWhiteSpace(name)) {
                return "The name cannot be empty.";
            }
            if (name.IndexOfAny(InvalidNameChars) >= 0) {
                return "A file name can't contain any of the following characters:\n\\ / : * ? \" < > |";
            }
            if (name.Any(c => c < ' ')) {
                return "A file name can't contain control characters.";
            }
            if (name.EndsWith('.') || name.EndsWith(' ')) {
                return "A file name can't end with a period or a space.";
            }
            if (name.Length > 255) {
                return "The name is too long. Use at most 255 characters.";
            }
            string stem = name.Split('.')[0];
            if (ReservedNames.Contains(stem)) {
                return $"'{stem}' is a reserved device name. Choose another name.";
            }
            return null;
        }

        /// <summary>
        /// Replaces characters Windows does not allow in names, for files uploaded from the host.
        /// </summary>
        public static string SanitizeName(string name) {
            char[] chars = name.Select(c => c < ' ' || Array.IndexOf(InvalidNameChars, c) >= 0 ? '_' : c).ToArray();
            string s = new string(chars).TrimEnd('.', ' ');
            return s.Length == 0 ? "file" : s;
        }

        public static string GetIcon(string name, bool isDirectory) {
            if (isDirectory) {
                return "📁";
            }
            return GetExtension(name) switch {
                ".exe" or ".com" => "⚙️",
                ".dll" or ".sys" or ".ocx" => "🧩",
                ".txt" or ".log" or ".md" or ".ini" or ".cfg" => "📄",
                ".cs" or ".c" or ".h" or ".cpp" or ".hpp" or ".js" or ".ts" or ".json" or ".xml"
                    or ".html" or ".htm" or ".css" or ".razor" or ".csproj" or ".sln" or ".py" or ".asm" => "📜",
                ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".ico" or ".svg" or ".webp" => "🖼️",
                ".zip" or ".7z" or ".rar" or ".gz" or ".tar" or ".nupkg" => "🗜️",
                ".bat" or ".cmd" or ".ps1" or ".sh" => "🖥️",
                ".pdb" => "🐞",
                _ => "📄"
            };
        }

        public static string GetTypeName(string name, bool isDirectory) {
            if (isDirectory) {
                return "File folder";
            }
            string ext = GetExtension(name);
            return ext switch {
                "" => "File",
                ".exe" => "Application",
                ".dll" => "Application extension",
                ".sys" => "System file",
                ".txt" => "Text Document",
                ".log" => "Log file",
                ".cs" => "C# Source File",
                ".c" => "C Source File",
                ".h" => "C Header File",
                ".json" => "JSON File",
                ".xml" => "XML Document",
                ".zip" => "Compressed (zipped) Folder",
                ".pdb" => "Program Debug Database",
                _ => ext.Substring(1).ToUpperInvariant() + " File"
            };
        }

        /// <summary>
        /// Gets the lowercase extension with its dot, or an empty string.
        /// </summary>
        public static string GetExtension(string name) {
            int dot = name.LastIndexOf('.');
            return dot <= 0 ? "" : name.Substring(dot).ToLowerInvariant();
        }

        /// <summary>
        /// The size column text of Explorer: whole kilobytes, rounded up.
        /// </summary>
        public static string FormatSizeColumn(long bytes) {
            long kb = (bytes + 1023) / 1024;
            return kb.ToString("N0", CultureInfo.CurrentCulture) + " KB";
        }

        /// <summary>
        /// A short human size such as <c>1.5 MB</c>.
        /// </summary>
        public static string FormatSize(long bytes) {
            string[] units = { "bytes", "KB", "MB", "GB", "TB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1) {
                value /= 1024;
                unit++;
            }
            return unit == 0
                ? bytes.ToString("N0", CultureInfo.CurrentCulture) + " bytes"
                : value.ToString(value >= 100 ? "0" : "0.#", CultureInfo.CurrentCulture) + " " + units[unit];
        }

        /// <summary>
        /// A size with the exact byte count, such as <c>1.5 MB (1,572,864 bytes)</c>.
        /// </summary>
        public static string FormatSizeWithBytes(long bytes) {
            return bytes < 1024
                ? FormatSize(bytes)
                : $"{FormatSize(bytes)} ({bytes.ToString("N0", CultureInfo.CurrentCulture)} bytes)";
        }
    }
}
