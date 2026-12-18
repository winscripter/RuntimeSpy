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

using EnvDTE;
using Microsoft.VisualStudio.SolutionPersistence.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   The <see cref="Globals"/> of a solution. A variable lives in memory until it is marked as
    ///   persisting (<see cref="set_VariablePersists(string, bool)"/>); from then on it is written to the
    ///   solution file.
    /// </para>
    /// <para>
    ///   Visual Studio keeps these in the ExtensibilityGlobals section, but the .sln reader of
    ///   Microsoft.VisualStudio.SolutionPersistence takes that section over for its own properties and drops
    ///   any other entry on load. The variables are therefore kept in a section of their own, which both .sln
    ///   and .slnx files carry through.
    /// </para>
    /// </summary>
    sealed class SolutionGlobals : Globals {
        const string SectionName = "RuntimeSpyGlobals";

        readonly Solution solution;
        readonly Dictionary<string, object?> transientValues = new(StringComparer.OrdinalIgnoreCase);

        public SolutionGlobals(Solution solution) => this.solution = solution;

        SolutionPropertyBag? PersistedBag => solution.Model?.FindProperties(SectionName);

        SolutionPropertyBag PersistedBagOrCreate {
            get {
                SolutionModel model = solution.Model ?? throw new InvalidOperationException("The solution is not open");
                return model.FindProperties(SectionName) ?? model.AddProperties(SectionName, PropertiesScope.PostLoad);
            }
        }

        /// <summary>
        /// The value of a variable. Reading a variable that does not exist gives null. Persisted
        /// variables are stored as strings.
        /// </summary>
        /// <param name="VariableName">The variable name.</param>
        public object this[string VariableName] {
            get {
                if (transientValues.TryGetValue(VariableName, out object? value)) {
                    return value!;
                }
                return PersistedBag is { } bag && bag.TryGetValue(VariableName, out string? persisted) ? persisted : null!;
            }
            set {
                if (PersistedBag is { } bag && bag.ContainsKey(VariableName)) {
                    bag.Add(VariableName, Convert.ToString(value) ?? string.Empty);
                    solution.IsDirty = true;
                } else {
                    transientValues[VariableName] = value;
                }
            }
        }

        public bool get_VariablePersists(string VariableName) => PersistedBag?.ContainsKey(VariableName) == true;

        /// <summary>
        /// Moves a variable into or out of the solution file.
        /// </summary>
        /// <param name="VariableName">The variable name.</param>
        /// <param name="pVal">True to write the variable to the solution file.</param>
        /// <exception cref="ArgumentException">The variable does not exist.</exception>
        public void set_VariablePersists(string VariableName, bool pVal) {
            bool persists = get_VariablePersists(VariableName);
            if (pVal == persists) {
                return;
            }
            if (pVal) {
                if (!transientValues.TryGetValue(VariableName, out object? value)) {
                    throw new ArgumentException($"The variable '{VariableName}' does not exist", nameof(VariableName));
                }
                transientValues.Remove(VariableName);
                PersistedBagOrCreate.Add(VariableName, Convert.ToString(value) ?? string.Empty);
            } else {
                SolutionPropertyBag bag = PersistedBag!;
                bag.TryGetValue(VariableName, out string? value);
                bag.Remove(VariableName);
                transientValues[VariableName] = value;
            }
            solution.IsDirty = true;
        }

        public bool get_VariableExists(string Name) => transientValues.ContainsKey(Name) || get_VariablePersists(Name);

        public DTE DTE => solution.DTE;

        public object Parent => solution;

        public object VariableNames {
            get {
                IEnumerable<string> persisted = PersistedBag?.Keys ?? Enumerable.Empty<string>();
                return transientValues.Keys.Concat(persisted).Distinct(StringComparer.OrdinalIgnoreCase).Cast<object>().ToArray();
            }
        }

        /// <summary>
        /// Forgets the variables that are not persisted. Called when the solution closes.
        /// </summary>
        public void ClearTransient() => transientValues.Clear();
    }
}
