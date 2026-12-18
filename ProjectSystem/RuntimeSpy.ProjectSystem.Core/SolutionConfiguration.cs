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
using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.ProjectSystem.Core {
    public class SolutionConfiguration : IEquatable<SolutionConfiguration?> {
        public SolutionConfiguration(string buildConfiguration, string platformTarget) {
            BuildConfiguration = buildConfiguration;
            PlatformTarget = platformTarget;
        }

        public string BuildConfiguration { get; }       // e.g. Debug
        public string PlatformTarget { get; }           // e.g. x86

        public static SolutionConfiguration Parse(string? input) {
            if (!TryParse(input, out SolutionConfiguration? configuration))
                throw new FormatException();
            return configuration;
        }

        public static bool TryParse(string? input, [NotNullWhen(true)] out SolutionConfiguration? configuration) {
            configuration = null;
            if (input is null) {
                return false;
            }
            int pipe = input.IndexOf('|');
            if (pipe == -1) {
                return false;
            }
            if (input.LastIndexOf('|') != pipe) {
                return false;       // Double pipe
            }
            string beforePipe = input[..pipe];
            string afterPipe = input[(pipe + 1)..];
            if (string.IsNullOrWhiteSpace(beforePipe) || string.IsNullOrWhiteSpace(afterPipe)) {
                return false;
            }
            configuration = new(beforePipe, afterPipe);
            return true;
        }

        public override bool Equals(object? obj) => Equals(obj as SolutionConfiguration);
        public bool Equals(SolutionConfiguration? other) => other is not null && BuildConfiguration == other.BuildConfiguration && PlatformTarget == other.PlatformTarget;
        public override int GetHashCode() => HashCode.Combine(BuildConfiguration, PlatformTarget);
        public override string ToString() => $"{BuildConfiguration}|{PlatformTarget}";

        public static bool operator ==(SolutionConfiguration? left, SolutionConfiguration? right) => EqualityComparer<SolutionConfiguration>.Default.Equals(left, right);
        public static bool operator !=(SolutionConfiguration? left, SolutionConfiguration? right) => !(left == right);
    }
}
