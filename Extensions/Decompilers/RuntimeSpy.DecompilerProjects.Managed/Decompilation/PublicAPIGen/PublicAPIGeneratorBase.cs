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

using System.CodeDom.Compiler;
using System.Reflection;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation.PublicAPIGen {
    public abstract class PublicAPIGeneratorBase(IndentedTextWriter indentedTextWriter) : IDisposable, IAsyncDisposable {
        readonly IndentedTextWriter indentedTextWriter = indentedTextWriter;
        CurlyBracketStyle bracketStyle = CurlyBracketStyle.Allman;

        protected async Task OpenAndEndBlockAsync(Func<Task> inside) {
            if (bracketStyle == CurlyBracketStyle.Allman) {
                await indentedTextWriter.WriteLineAsync();
                await indentedTextWriter.WriteAsync("{");
                indentedTextWriter.Indent++;
                await indentedTextWriter.WriteLineAsync();
                await inside();
                indentedTextWriter.Indent--;
                await indentedTextWriter.WriteLineAsync("}");
            } else if (bracketStyle == CurlyBracketStyle.KR) {
                await indentedTextWriter.WriteAsync(" {");
                indentedTextWriter.Indent++;
                await indentedTextWriter.WriteLineAsync();
                await inside();
                indentedTextWriter.Indent--;
                await indentedTextWriter.WriteLineAsync("}");
            }
        }

        protected IndentedTextWriter IndentedTextWriter {
            get {
                return indentedTextWriter;
            }
        }

        public CurlyBracketStyle BracketStyle {
            get {
                return bracketStyle;
            }
            set {
                bracketStyle = value;
            }
        }

        public abstract Task WriteMethodAsync(MethodInfo method);
        public abstract Task WriteFieldAsync(FieldInfo field);
        public abstract Task WriteCustomAttributeAsync(CustomAttributeData attributeData);
        public abstract Task WriteEventAsync(EventInfo @event);
        public abstract Task WriteTypeAndChildrenAsync(Type type);
        public abstract Task WriteModuleWithoutChildrenAsync(Module module);
        public abstract Task WriteAssemblyWithoutChildrenAsync(Assembly module);

        public void Dispose() {
            indentedTextWriter.Dispose();
            GC.SuppressFinalize(this);
        }

        public ValueTask DisposeAsync() {
            ValueTask task = indentedTextWriter.DisposeAsync();
            GC.SuppressFinalize(this);
            return task;
        }
    }
}
