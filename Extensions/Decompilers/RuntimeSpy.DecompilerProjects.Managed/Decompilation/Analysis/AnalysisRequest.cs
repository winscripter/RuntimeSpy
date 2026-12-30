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

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis {
    /// <summary>
    /// What to find out about a type or member.
    /// </summary>
    /// <param name="AssemblyPath">The path of its assembly, which is one of <paramref name="Files"/>.</param>
    /// <param name="Token">Its metadata token.</param>
    /// <param name="Kind">What to look for. One kind only, or <see cref="AnalysisKind.None"/> to describe it.</param>
    /// <param name="Scope">The paths of the assemblies to search, in order. They are among <paramref name="Files"/>, too.</param>
    /// <param name="Files">All assemblies that are needed, including those the others refer to.</param>
    public sealed record AnalysisRequest(string AssemblyPath, int Token, AnalysisKind Kind, IReadOnlyList<string> Scope, IReadOnlyList<DecompilerFile> Files);
}
