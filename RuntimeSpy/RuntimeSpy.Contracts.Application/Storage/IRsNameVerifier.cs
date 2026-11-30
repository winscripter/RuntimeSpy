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
using System.Linq;

namespace RuntimeSpy.Contracts.Application.Storage {
    public interface IRsNameVerifier {
        bool IsCorrectFileName(string fileName);
        bool IsCorrectDirectoryName(string directoryName);
    }

    public sealed class WindowsRsNameVerifier : IRsNameVerifier {
        public bool IsCorrectDirectoryName(string directoryName) {
            if (directoryName.Any(x => x is '\\' or '/' or '?' or ':' or '|' or '^' or '&' or '*' or '{' or '}'))
                return false;
            return !(directoryName.Contains("con", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("aux", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("nul", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("prn", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("com1", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("com2", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("com3", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("com4", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("com5", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("com6", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("com7", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("com8", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("com9", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("lpt1", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("lpt2", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("lpt3", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("lpt4", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("lpt5", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("lpt6", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("lpt7", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("lpt8", StringComparison.InvariantCultureIgnoreCase)
                || directoryName.Contains("lpt9", StringComparison.InvariantCultureIgnoreCase));
        }

        public bool IsCorrectFileName(string fileName) => IsCorrectDirectoryName(fileName);
    }

    public static class RsNameVerifierExtensions {
        public static string ThrowIfFileNameIsIncorrect(this IRsNameVerifier nv, string fileName) {
            if (!nv.IsCorrectFileName(fileName)) {
                throw new InvalidOperationException("The file name is incorrect");
            }
            return fileName;
        }

        public static string ThrowIfDirectoryNameIsIncorrect(this IRsNameVerifier nv, string directoryName) {
            if (!nv.IsCorrectDirectoryName(directoryName)) {
                throw new InvalidOperationException("The directory name is incorrect");
            }
            return directoryName;
        }
    }
}
