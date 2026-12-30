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
using ICSharpCode.Decompiler.Disassembler;
using ICSharpCode.Decompiler.Metadata;
using ICSharpCode.Decompiler.TypeSystem;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Text;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// Collects the code ILSpy writes, C# or IL, and remembers where it names types and members.
    /// </summary>
    sealed class CodeWriter : ITextOutput {
        // ILSpy also reports these as references to the type or constructor they stand for.
        static readonly HashSet<string> keywords = [
            "this", "base", "new", "void", "object", "string", "bool", "char", "byte", "sbyte", "short", "ushort", "int",
            "uint", "long", "ulong", "float", "double", "decimal", "nint", "nuint", "dynamic", "delegate", "operator", "implicit", "explicit"
        ];

        // ILSpy writes these as plain text.
        static readonly Dictionary<string, KnownTypeCode> primitivesOfIL = new() {
            ["void"] = KnownTypeCode.Void, ["object"] = KnownTypeCode.Object, ["string"] = KnownTypeCode.String, ["bool"] = KnownTypeCode.Boolean,
            ["char"] = KnownTypeCode.Char, ["int8"] = KnownTypeCode.SByte, ["uint8"] = KnownTypeCode.Byte, ["int16"] = KnownTypeCode.Int16,
            ["uint16"] = KnownTypeCode.UInt16, ["int32"] = KnownTypeCode.Int32, ["uint32"] = KnownTypeCode.UInt32, ["int64"] = KnownTypeCode.Int64,
            ["uint64"] = KnownTypeCode.UInt64, ["float32"] = KnownTypeCode.Single, ["float64"] = KnownTypeCode.Double,
            ["native int"] = KnownTypeCode.IntPtr, ["native uint"] = KnownTypeCode.UIntPtr, ["typedref"] = KnownTypeCode.TypedReference
        };

        readonly StringBuilder text = new();
        readonly List<CodeReference> references = [];
        readonly Dictionary<(string Path, int Token), IEntity> entities = [];
        readonly MetadataModule module;
        readonly bool isIL;
        readonly Dictionary<EntityHandle, IEntity?> resolved = [];
        int indentation;
        bool isAtLineStart = true;

        /// <param name="module">The assembly, to find out what its code refers to.</param>
        /// <param name="language">The language of the code.</param>
        public CodeWriter(MetadataModule module, DecompilationLanguage language) {
            this.module = module;
            isIL = language == DecompilationLanguage.IL;
        }

        public string IndentationString { get; set; } = "\t";

        /// <param name="symbols">Describes the types and members the code names.</param>
        public DecompiledCode ToCode(SymbolWriter symbols) {
            CodeSymbol[] described = [.. entities.Select(x => symbols.Describe(x.Key.Path, x.Key.Token, x.Value))];
            return new DecompiledCode(text.ToString(), references, described, symbols.Links);
        }

        public void Indent() => indentation++;
        public void Unindent() => indentation--;

        public void Write(char ch) {
            WriteIndentation();
            text.Append(ch);
        }

        public void Write(string text) {
            // Names that look like one are in quotes.
            if (isIL && primitivesOfIL.TryGetValue(text, out KnownTypeCode primitive)) {
                WritePrimitiveType(primitive, text);
                return;
            }
            WriteIndentation();
            this.text.Append(text);
        }

        /// <summary>
        /// Writes the keyword for a type, such as string.
        /// </summary>
        public void WritePrimitiveType(KnownTypeCode type, string keyword) {
            WriteEntity(module.Compilation.FindType(type).GetDefinition(), keyword, false, true);
        }

        public void WriteLine() {
            text.Append('\n');
            isAtLineStart = true;
        }

        public void WriteReference(OpCodeInfo opCode, bool omitSuffix = false) {
            int lastDot = omitSuffix ? opCode.Name.LastIndexOf('.') : -1;
            Write(lastDot > 0 ? opCode.Name.Remove(lastDot + 1) : opCode.Name);
        }

        public void WriteReference(MetadataFile metadata, Handle handle, string text, string protocol = "decompile", bool isDefinition = false) {
            IEntity? entity = null;
            if (isIL && handle.Kind is HandleKind.TypeDefinition or HandleKind.TypeReference or HandleKind.TypeSpecification
                or HandleKind.MethodDefinition or HandleKind.MethodSpecification or HandleKind.MemberReference
                or HandleKind.FieldDefinition or HandleKind.PropertyDefinition or HandleKind.EventDefinition) {
                EntityHandle key = (EntityHandle)handle;
                if (!resolved.TryGetValue(key, out entity)) {
                    try {
                        entity = module.ResolveEntity(key, default);
                    } catch (Exception ex) when (ex is BadImageFormatException or NotSupportedException) {
                        // Obfuscated, probably. The name is still written.
                    }
                    resolved.Add(key, entity);
                }
            }
            WriteEntity(entity, text, isDefinition);
        }

        public void WriteReference(IType type, string text, bool isDefinition = false) => WriteEntity(type.GetDefinition(), text, isDefinition);
        public void WriteReference(IMember member, string text, bool isDefinition = false) => WriteEntity(member.MemberDefinition, text, isDefinition);
        public void WriteLocalReference(string text, object reference, bool isDefinition = false, bool isCommentReference = false) => Write(text);

        public void MarkFoldStart(string collapsedText = "...", bool defaultCollapsed = false, bool isDefinition = false) {
        }

        public void MarkFoldEnd() {
        }

        public void MarkDefinitionStart() {
        }

        void WriteIndentation() {
            if (isAtLineStart) {
                isAtLineStart = false;
                for (int i = 0; i < indentation; i++) {
                    text.Append(IndentationString);
                }
            }
        }

        void WriteEntity(IEntity? entity, string text, bool isDefinition, bool isPrimitive = false) {
            WriteIndentation();
            int start = this.text.Length;
            this.text.Append(text);
            if (entity is null || entity.MetadataToken.IsNil || entity.ParentModule?.MetadataFile is not MetadataFile file
                || (!isPrimitive && (!IsName(text) || keywords.Contains(text)))) {
                return;
            }

            int token = MetadataTokens.GetToken(entity.MetadataToken);
            int openToken = token;
            IEntity shown = entity;
            if (entity.DeclaringTypeDefinition is ITypeDefinition type && !type.MetadataToken.IsNil) {
                if (entity is IMethod { IsConstructor: true } && text is not (".ctor" or ".cctor")) {
                    // C# writes the name of the class here, so it looks and works like one.
                    shown = type;
                    openToken = MetadataTokens.GetToken(type.MetadataToken);
                } else if (entity is IField && type.Kind == TypeKind.Enum) {
                    openToken = MetadataTokens.GetToken(type.MetadataToken);
                }
            }
            entities.TryAdd((file.FileName, token), entity);
            references.Add(new CodeReference(start, text.Length, isPrimitive ? AsmClasses.PRIMITIVE : AsmClasses.Of(shown), isDefinition, file.FileName, token, openToken));
        }

        // Rather than punctuation, such as the bracket of an indexer.
        static bool IsName(string text) => text.Length > 0 && (char.IsLetter(text[0]) || text[0] is '_' or '@' or '.' or '<' or '\'') && text is not ("<" or "." or "'");
    }
}
