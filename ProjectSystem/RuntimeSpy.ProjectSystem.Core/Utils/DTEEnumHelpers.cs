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

using System.Collections.Generic;

namespace RuntimeSpy.ProjectSystem.Core.Utils {
    /// <summary>
    /// The Visual Studio SDK has a lot of IEnumerator instances that are non-generic.  With this class,
    /// you can get a generic IEnumerable for these instances, to make them easier to iterate through the
    /// C# foreach loop.
    /// </summary>
    public static class DTEEnumHelpers {
        public static IEnumerable<EnvDTE.SolutionConfiguration> Enumerate(EnvDTE.SolutionConfigurations configurations) {
            return new EnumerableFactory<EnvDTE.SolutionConfiguration>(configurations.GetEnumerator);
        }

        public static IEnumerable<EnvDTE.SolutionContext> Enumerate(EnvDTE.SolutionContexts contexts) {
            return new EnumerableFactory<EnvDTE.SolutionContext>(contexts.GetEnumerator);
        }

        public static IEnumerable<EnvDTE.ProjectItem> Enumerate(EnvDTE.ProjectItems contexts) {
            return new EnumerableFactory<EnvDTE.ProjectItem>(contexts.GetEnumerator);
        }
    }
}
