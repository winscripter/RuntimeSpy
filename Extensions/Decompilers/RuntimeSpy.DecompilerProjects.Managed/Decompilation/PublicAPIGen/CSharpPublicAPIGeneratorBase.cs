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
    public sealed class CSharpPublicAPIGeneratorBase(IndentedTextWriter indentedTextWriter) : PublicAPIGeneratorBase(indentedTextWriter) {
        bool expressionBodiedMembers;

        public bool ExpressionBodiedMembers {
            get => expressionBodiedMembers;
            set => expressionBodiedMembers = value;
        }

        public override Task WriteAssemblyWithoutChildrenAsync(Assembly module) => throw new NotImplementedException();
        public override Task WriteCustomAttributeAsync(CustomAttributeData attributeData) => throw new NotImplementedException();
        public override async Task WriteEventAsync(EventInfo @event) {
            await WriteAllCAsAsync(@event);
            await IndentedTextWriter.WriteLineAsync("public event ");
            await IndentedTextWriter.WriteLineAsync(ConvertType(@event.EventHandlerType));
            await IndentedTextWriter.WriteLineAsync(" " + @event.Name + " ");
            await OpenAndEndBlockAsync(async () => {
                // add
                if (@event.AddMethod is not null) {
                    await IndentedTextWriter.WriteLineAsync("add ");
                    if (expressionBodiedMembers) {
                        await IndentedTextWriter.WriteLineAsync("=> throw null!;");
                    } else {
                        await OpenAndEndBlockAsync(async () => {
                            await IndentedTextWriter.WriteAsync("throw null;");
                        });
                    }
                }

                // remove
                if (@event.RemoveMethod is not null) {
                    await IndentedTextWriter.WriteLineAsync("remove ");
                    if (expressionBodiedMembers) {
                        await IndentedTextWriter.WriteLineAsync("=> throw null!;");
                    } else {
                        await OpenAndEndBlockAsync(async () => {
                            await IndentedTextWriter.WriteAsync("throw null;");
                        });
                    }
                }
            });
            await IndentedTextWriter.WriteLineAsync();
        }

        public override async Task WriteFieldAsync(FieldInfo field) {
            await WriteAllCAsAsync(field);

            if (field.IsPrivate)
                await IndentedTextWriter.WriteAsync("private ");
            else if (field.IsPublic)
                await IndentedTextWriter.WriteAsync("public ");
            else if (field.IsAssembly)
                await IndentedTextWriter.WriteAsync("internal ");
            else if (field.IsFamily)
                await IndentedTextWriter.WriteAsync("protected ");
            else if (field.IsFamilyAndAssembly)
                await IndentedTextWriter.WriteAsync("private protected ");
            else if (field.IsFamilyOrAssembly)
                await IndentedTextWriter.WriteAsync("protected internal ");

            if (field.IsInitOnly)
                await IndentedTextWriter.WriteAsync("readonly ");

            if (field.IsLiteral)
                await IndentedTextWriter.WriteAsync("const ");

            if (field.IsStatic)
                await IndentedTextWriter.WriteAsync("static ");

            await IndentedTextWriter.WriteAsync(field.Name);

            if (field.IsLiteral) {
                await IndentedTextWriter.WriteAsync(" = ");
                await IndentedTextWriter.WriteAsync(field.GetRawConstantValue()?.ToString() ?? "<unknown>");
                await IndentedTextWriter.WriteAsync(";");
                await IndentedTextWriter.WriteLineAsync();
                await IndentedTextWriter.WriteLineAsync();
            } else {
                await IndentedTextWriter.WriteAsync(";");
                await IndentedTextWriter.WriteLineAsync();
                await IndentedTextWriter.WriteLineAsync();
            }
        }

        public override async Task WriteMethodAsync(MethodInfo method) {
            await WriteAllCAsAsync(method);

            if (method.IsPrivate)
                await IndentedTextWriter.WriteAsync("private ");
            else if (method.IsPublic)
                await IndentedTextWriter.WriteAsync("public ");
            else if (method.IsAssembly)
                await IndentedTextWriter.WriteAsync("internal ");
            else if (method.IsFamily)
                await IndentedTextWriter.WriteAsync("protected ");
            else if (method.IsFamilyAndAssembly)
                await IndentedTextWriter.WriteAsync("private protected ");
            else if (method.IsFamilyOrAssembly)
                await IndentedTextWriter.WriteAsync("protected internal ");

            if (method.IsStatic)
                await IndentedTextWriter.WriteAsync("static ");
        }

        public override Task WriteModuleWithoutChildrenAsync(Module module) => throw new NotImplementedException();
        public override Task WriteTypeAndChildrenAsync(Type type) => throw new NotImplementedException();

        async Task WriteAllCAsAsync(ICustomAttributeProvider caProvider) {
            foreach (CustomAttributeData data in caProvider.GetCustomAttributes(inherit: false).OfType<CustomAttributeData>()) {
                await WriteCustomAttributeAsync(data);
            }
        }

        string ConvertType(Type t) => string.Empty;
    }
}
