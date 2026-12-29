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

using ICSharpCode.Decompiler.CSharp;
using ICSharpCode.Decompiler.Disassembler;
using ICSharpCode.Decompiler.Metadata;
using ICSharpCode.Decompiler.TypeSystem;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis {
    /// <summary>
    /// An assembly the analyzer searches.
    /// </summary>
    sealed class AnalyzedModule {
        readonly AsmResolver files;
        readonly Dictionary<TypeDefinitionHandle, CodeMappingInfo?> mappings = [];
        MetadataModule? types;

        public AnalyzedModule(PEFile file, AsmResolver files) {
            File = file;
            this.files = files;
        }

        public PEFile File { get; }
        public MetadataReader Metadata => File.Metadata;

        /// <summary>
        /// The types of the assembly, with everything they refer to. It takes a while to create, so names are
        /// compared first.
        /// </summary>
        public MetadataModule Types => types ??= new DecompilerTypeSystem(File, files).MainModule;

        /// <summary>
        /// Finds what a token means, in whatever assembly that is.
        /// </summary>
        /// <returns>The definition of the type or member, or null if it was not found.</returns>
        public IEntity? Resolve(EntityHandle handle) {
            try {
                IEntity? entity = Types.ResolveEntity(handle, default);
                if (entity is IMember member) {
                    entity = member.MemberDefinition;
                }
                return entity is null || entity.MetadataToken.IsNil || entity.ParentModule?.MetadataFile is null ? null : entity;
            } catch (Exception ex) when (ex is BadImageFormatException or NotSupportedException) {
                return null;    // obfuscated, probably
            }
        }

        /// <summary>
        /// Calls <paramref name="visit"/> for each instruction of a method that names a type or member, until it returns false.
        /// </summary>
        /// <param name="method">The method. It does not need to have a body.</param>
        /// <param name="visit">Gets the instruction, and the token it names.</param>
        public void VisitTokens(MethodDefinitionHandle method, Func<ILOpCode, int, bool> visit) {
            int address = Metadata.GetMethodDefinition(method).RelativeVirtualAddress;
            if (address <= 0) {
                return;
            }
            try {
                BlobReader code = File.Reader.GetMethodBody(address).GetILReader();
                while (code.RemainingBytes > 0) {
                    ILOpCode instruction = code.DecodeOpCode();
                    if (!HasToken(instruction)) {
                        code.SkipOperand(instruction);
                    } else if (!visit(instruction, code.ReadInt32())) {
                        return;
                    }
                }
            } catch (BadImageFormatException) {
                // Obfuscated. What was found up to here counts.
            }
        }

        // Leaves out ldstr, whose token is that of a string, and calli, which names a signature.
        static bool HasToken(ILOpCode instruction) => instruction is ILOpCode.Call or ILOpCode.Callvirt or ILOpCode.Newobj or ILOpCode.Jmp
            or ILOpCode.Ldftn or ILOpCode.Ldvirtftn or ILOpCode.Ldtoken
            or ILOpCode.Ldfld or ILOpCode.Ldflda or ILOpCode.Stfld or ILOpCode.Ldsfld or ILOpCode.Ldsflda or ILOpCode.Stsfld
            or ILOpCode.Cpobj or ILOpCode.Ldobj or ILOpCode.Castclass or ILOpCode.Isinst or ILOpCode.Unbox or ILOpCode.Stobj or ILOpCode.Box
            or ILOpCode.Newarr or ILOpCode.Ldelema or ILOpCode.Ldelem or ILOpCode.Stelem or ILOpCode.Unbox_any or ILOpCode.Refanyval
            or ILOpCode.Mkrefany or ILOpCode.Initobj or ILOpCode.Constrained or ILOpCode.Sizeof;

        /// <summary>
        /// Finds the member of the source code that a method belongs to: a property for its accessors, and for what the
        /// compiler makes of lambdas, iterators and async methods, the method they are written in.
        /// </summary>
        public IEntity OwnerOf(MethodDefinitionHandle method) {
            TypeDefinitionHandle type = SourceTypeOf(Metadata.GetMethodDefinition(method).GetDeclaringType());
            MethodDefinitionHandle parent = MappingOf(type)?.GetParentMethod(method) ?? method;
            TypeDefinitionHandle parentType = Metadata.GetMethodDefinition(parent.IsNil ? method : parent).GetDeclaringType();
            if (parentType != type) {
                return Types.GetDefinition(type);   // such as the constructor of a closure
            }
            IMethod definition = Types.GetDefinition(parent);
            return definition.AccessorOwner ?? definition;
        }

        /// <summary>
        /// Gets the methods the compiler made of one: itself, its lambdas, and the class that runs it if it is an iterator or async.
        /// </summary>
        public IEnumerable<MethodDefinitionHandle> PartsOf(MethodDefinitionHandle method) {
            return MappingOf(SourceTypeOf(Metadata.GetMethodDefinition(method).GetDeclaringType()))?.GetMethodParts(method) ?? [method];
        }

        public bool IsGenerated(StringHandle name) => Metadata.GetString(name).StartsWith('<');

        /// <summary>
        /// Finds the type of the source code around a type that the compiler generated.
        /// </summary>
        TypeDefinitionHandle SourceTypeOf(TypeDefinitionHandle handle) {
            while (true) {
                TypeDefinition type = Metadata.GetTypeDefinition(handle);
                TypeDefinitionHandle outer = type.GetDeclaringType();
                if (outer.IsNil || !IsGenerated(type.Name)) {
                    return handle;
                }
                handle = outer;
            }
        }

        CodeMappingInfo? MappingOf(TypeDefinitionHandle type) {
            if (!mappings.TryGetValue(type, out CodeMappingInfo? mapping)) {
                try {
                    MethodDefinitionHandle any = Metadata.GetTypeDefinition(type).GetMethods().FirstOrDefault();
                    mapping = any.IsNil ? null : CSharpDecompiler.GetCodeMappingInfo(File, any);
                } catch (BadImageFormatException) {
                    // Without it, the generated methods are shown.
                }
                mappings.Add(type, mapping);
            }
            return mapping;
        }
    }
}
