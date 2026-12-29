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

using ICSharpCode.Decompiler;
using ICSharpCode.Decompiler.CSharp;
using ICSharpCode.Decompiler.CSharp.Syntax;
using ICSharpCode.Decompiler.TypeSystem;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// Writes C# to a <see cref="CodeWriter"/>. Unlike ILSpy, it also says which types keywords such as string stand for.
    /// </summary>
    sealed class CodeTokenWriter : TextTokenWriter {
        readonly CodeWriter output;

        public CodeTokenWriter(CodeWriter output, DecompilerSettings settings) : base(output, settings) => this.output = output;

        public override void WritePrimitiveType(string type) {
            // "new" is a constraint, which the syntax tree keeps as a type. There are others like it.
            if (new PrimitiveType(type).KnownTypeCode is KnownTypeCode code and not KnownTypeCode.None) {
                output.WritePrimitiveType(code, type);
            } else {
                base.WritePrimitiveType(type);
            }
        }
    }
}
