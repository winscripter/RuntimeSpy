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
using ICSharpCode.Decompiler.CSharp.OutputVisitor;
using ICSharpCode.Decompiler.CSharp.Syntax;
using ICSharpCode.Decompiler.CSharp.Transforms;
using ICSharpCode.Decompiler.Disassembler;
using ICSharpCode.Decompiler.Metadata;
using ICSharpCode.Decompiler.TypeSystem;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// Main decompiler. It does all its work in one go, so the IDE runs it in a worker: see <see cref="DecompilerWorker"/>.
    /// </summary>
    sealed class CodeOut {
        readonly DecompilerSettings2 settings;
        readonly AsmResolver files;

        public CodeOut(DecompilerSettings2 ds, AsmResolver files) {
            settings = ds;
            this.files = files;
        }

        /// <summary>
        /// Decompiles a type or member, or the attributes of an assembly.
        /// </summary>
        /// <param name="path">The path of the assembly.</param>
        /// <param name="handle">What to decompile.</param>
        /// <param name="language">The language to write.</param>
        /// <param name="cancellationToken">Stops the work.</param>
        /// <returns>The code.</returns>
        public DecompiledCode Decompile(string path, EntityHandle handle, DecompilationLanguage language, CancellationToken cancellationToken = default) {
            PEFile file = files.Open(path);
            return language == DecompilationLanguage.IL
                ? WriteIL(file, handle, cancellationToken)
                : WriteCSharp(file, handle, cancellationToken);
        }

        DecompiledCode WriteCSharp(PEFile file, EntityHandle handle, CancellationToken cancellationToken) {
            CSharpDecompiler decompiler = new(file, files, settings) {
                CancellationToken = cancellationToken,
                DebugInfoProvider = settings.UseDebugSymbols ? files.GetSymbols(file) : null,
                DocumentationProvider = settings.ShowXmlDocumentation ? files.GetDocumentation(file) : null
            };

            // Before the documentation is written, which is put next to the members.
            int index = 0;
            while (index < decompiler.AstTransforms.Count && decompiler.AstTransforms[index] is not AddXmlDocumentationTransform) {
                index++;
            }
            decompiler.AstTransforms.Insert(index, new MemberOrderTransform(settings.Ordering));

            if (handle.Kind == HandleKind.AssemblyDefinition) {
                return Write(decompiler.DecompileModuleAndAssemblyAttributes());
            }
            if (handle.Kind == HandleKind.TypeDefinition && file.Metadata.GetTypeDefinition((TypeDefinitionHandle)handle).GetDeclaringType().IsNil && !IsHidden(file, handle)) {
                return Write(decompiler.DecompileTypes([(TypeDefinitionHandle)handle]));     // with its namespace
            }
            return Write(decompiler.Decompile(handle));

            DecompiledCode Write(SyntaxTree tree) {
                CodeWriter output = new(decompiler.TypeSystem.MainModule, DecompilationLanguage.CSharp) { IndentationString = settings.CSharpFormattingOptions.IndentationString };
                tree.AcceptVisitor(new InsertParenthesesVisitor { InsertParenthesesForReadability = true });
                tree.AcceptVisitor(new CSharpOutputVisitor(new CodeTokenWriter(output, settings), settings.CSharpFormattingOptions));
                return output.ToCode(new SymbolWriter(files));
            }
        }

        // Decompiling a list of types leaves these out, as they do not belong in source code.
        bool IsHidden(PEFile file, EntityHandle handle) {
            return MetadataTokens.GetRowNumber(handle) == 1     // <Module>
                || CSharpDecompiler.MemberIsHidden(file, handle, settings);
        }

        DecompiledCode WriteIL(PEFile file, EntityHandle handle, CancellationToken cancellationToken) {
            MetadataModule module = new DecompilerTypeSystem(file, files, settings).MainModule;
            CodeWriter output = new(module, DecompilationLanguage.IL);
            ReflectionDisassembler disassembler = new(output, cancellationToken) {
                AssemblyResolver = files,
                DebugInfo = settings.UseDebugSymbols ? files.GetSymbols(file) : null,
                DetectControlStructure = true
            };

            switch (handle.Kind) {
                case HandleKind.TypeDefinition:
                    disassembler.DisassembleType(file, (TypeDefinitionHandle)handle);
                    break;
                case HandleKind.MethodDefinition:
                    disassembler.DisassembleMethod(file, (MethodDefinitionHandle)handle);
                    break;
                case HandleKind.FieldDefinition:
                    disassembler.DisassembleField(file, (FieldDefinitionHandle)handle);
                    break;
                case HandleKind.PropertyDefinition:
                    PropertyAccessors property = file.Metadata.GetPropertyDefinition((PropertyDefinitionHandle)handle).GetAccessors();
                    disassembler.DisassembleProperty(file, (PropertyDefinitionHandle)handle);
                    WriteMethods([property.Getter, property.Setter, .. property.Others]);
                    break;
                case HandleKind.EventDefinition:
                    EventAccessors @event = file.Metadata.GetEventDefinition((EventDefinitionHandle)handle).GetAccessors();
                    disassembler.DisassembleEvent(file, (EventDefinitionHandle)handle);
                    WriteMethods([@event.Adder, @event.Remover, @event.Raiser, .. @event.Others]);
                    break;
                case HandleKind.AssemblyDefinition:
                    disassembler.WriteAssemblyReferences(file.Metadata);
                    if (file.Metadata.IsAssembly) {
                        disassembler.WriteAssemblyHeader(file);
                    }
                    output.WriteLine();
                    disassembler.WriteModuleHeader(file, false);
                    break;
                default:
                    throw new ArgumentException($"{handle.Kind} cannot be decompiled.", nameof(handle));
            }
            return output.ToCode(new SymbolWriter(files));

            void WriteMethods(IEnumerable<MethodDefinitionHandle> methods) {
                foreach (MethodDefinitionHandle method in methods.Where(x => !x.IsNil)) {
                    output.WriteLine();
                    disassembler.DisassembleMethod(file, method);
                }
            }
        }
    }
}
