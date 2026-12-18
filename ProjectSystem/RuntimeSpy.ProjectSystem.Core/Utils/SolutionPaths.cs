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
using System.Text;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.Utils {
    /// <summary>
    /// <para>
    ///   Path helpers for the project system. Paths in the IVs* and EnvDTE APIs are strings; inside the
    ///   sandbox they are Zio paths (forward slashes, rooted at /). Solution files store paths relative
    ///   to the solution folder, with backslashes. None of these helpers touch the host file system.
    /// </para>
    /// </summary>
    static class SolutionPaths {
        /// <summary>
        /// Turns a path string into an absolute <see cref="UPath"/>, accepting backslashes.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <returns>The normalized absolute path.</returns>
        /// <exception cref="ArgumentException"><paramref name="path"/> is empty or not a valid path.</exception>
        public static UPath ToUPath(string path) {
            if (string.IsNullOrWhiteSpace(path)) {
                throw new ArgumentException("The path is empty", nameof(path));
            }
            return new UPath(path.Replace('\\', '/')).ToAbsolute();
        }

        /// <summary>
        /// Resolves a path stored in a solution file against the solution folder.
        /// </summary>
        /// <param name="directory">The solution folder.</param>
        /// <param name="relativePath">The stored path, relative or absolute, with either kind of slash.</param>
        /// <returns>The absolute path.</returns>
        public static UPath Resolve(UPath directory, string relativePath) {
            UPath path = new(relativePath.Replace('\\', '/'));
            return path.IsAbsolute ? path : UPath.Combine(directory, path);
        }

        /// <summary>
        /// Makes <paramref name="path"/> relative to <paramref name="directory"/>, with backslashes, as
        /// solution files store it. Segments are compared without case.
        /// </summary>
        /// <param name="directory">The solution folder.</param>
        /// <param name="path">An absolute path.</param>
        /// <returns>The relative path, such as ..\Lib\Lib.csproj.</returns>
        public static string MakeRelative(UPath directory, UPath path) {
            List<string> from = directory.Split();
            List<string> to = path.Split();

            int common = 0;
            while (common < from.Count && common < to.Count && string.Equals(from[common], to[common], StringComparison.OrdinalIgnoreCase)) {
                common++;
            }

            StringBuilder result = new();
            for (int i = common; i < from.Count; i++) {
                result.Append("..\\");
            }
            for (int i = common; i < to.Count; i++) {
                result.Append(to[i]);
                if (i < to.Count - 1) {
                    result.Append('\\');
                }
            }
            return result.ToString();
        }

        /// <summary>
        /// Whether two path strings name the same file, ignoring case and the kind of slash.
        /// </summary>
        /// <param name="a">A path.</param>
        /// <param name="b">Another path.</param>
        /// <returns>True if they are the same.</returns>
        public static bool AreSame(string? a, string? b) {
            if (a is null || b is null) {
                return a == b;
            }
            return string.Equals(a.Replace('\\', '/').TrimEnd('/'), b.Replace('\\', '/').TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
        }
    }
}
