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

using System.Text.Json;
using System.Text.Json.Serialization;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis {
    /// <summary>
    /// What can be found out about a type or member.
    /// </summary>
    [Flags]
    public enum AnalysisKind {
        /// <summary>
        /// Only what it is.
        /// </summary>
        None = 0,
        UsedBy = 1,
        Uses = 2,
        ReadBy = 4,
        AssignedBy = 8,
        RaisedBy = 16,
        InstantiatedBy = 32,
        DerivedTypes = 64,
        ImplementedBy = 128,
        Overrides = 256,
        OverriddenBy = 512
    }

    /// <summary>
    /// A type or member in the results of an analysis.
    /// </summary>
    /// <param name="Path">The path of the assembly it is in.</param>
    /// <param name="Token">Its metadata token.</param>
    /// <param name="OpenToken">The token of what to decompile to see it: itself, or its type if there is not much to see otherwise.</param>
    /// <param name="Kind">What it is.</param>
    /// <param name="Accessibility">Its accessibility.</param>
    /// <param name="Name">Its name as the assembly tree shows it, with the parameters and type.</param>
    /// <param name="Namespace">The namespace it is in, or "" for none.</param>
    /// <param name="TypeName">For members, the type it is in; for nested types, the type around it. Otherwise null.</param>
    /// <param name="TypeClasses">The CSS classes of <paramref name="TypeName"/>.</param>
    /// <param name="Analyses">What can be found out about it.</param>
    public sealed record AnalyzedItem(string Path, int Token, int OpenToken, AsmItemKind Kind, AsmAccessibility Accessibility,
        string Name, string Namespace, string? TypeName, string? TypeClasses, AnalysisKind Analyses) {
        public bool IsSameItem(AnalyzedItem other) => Token == other.Token && Path == other.Path;
    }

    /// <summary>
    /// The result of an analysis.
    /// </summary>
    /// <param name="Items">What was found, each type or member once.</param>
    /// <param name="IsTruncated">Whether there is more, which was left out.</param>
    public sealed record AnalysisResult(IReadOnlyList<AnalyzedItem> Items, bool IsTruncated) {
        /// <summary>
        /// Writes everything to one string, for the way from the worker to the IDE.
        /// </summary>
        public string Serialize() => JsonSerializer.Serialize(this, AnalysisJson.Default.AnalysisResult);

        /// <summary>
        /// Reads what <see cref="Serialize"/> wrote.
        /// </summary>
        /// <exception cref="JsonException">It is something else.</exception>
        public static AnalysisResult Deserialize(string data) {
            return JsonSerializer.Deserialize(data, AnalysisJson.Default.AnalysisResult) ?? throw new JsonException();
        }
    }

    [JsonSerializable(typeof(AnalysisResult))]
    sealed partial class AnalysisJson : JsonSerializerContext {
    }
}
