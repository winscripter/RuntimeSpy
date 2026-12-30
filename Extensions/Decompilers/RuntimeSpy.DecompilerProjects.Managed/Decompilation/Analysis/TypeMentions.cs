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

using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis {
    /// <summary>
    /// Finds out whether a signature names a type, however deep: List&lt;Foo[]&gt; names Foo.
    /// It works on the metadata alone, so it is a lot faster than the type system.
    /// </summary>
    sealed class TypeMentions : ISignatureTypeProvider<bool, object?> {
        readonly HashSet<int> tokens;

        /// <param name="tokens">The tokens of the definition of the type, and of the references to it.</param>
        public TypeMentions(HashSet<int> tokens) => this.tokens = tokens;

        public bool Contains(MethodSignature<bool> signature) => signature.ReturnType || signature.ParameterTypes.Contains(true);

        public bool GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => tokens.Contains(MetadataTokens.GetToken(handle));
        public bool GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => tokens.Contains(MetadataTokens.GetToken(handle));

        // Compilers do not use one inside a signature, and following it could go round in circles in a broken file.
        public bool GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) => false;

        public bool GetGenericInstantiation(bool genericType, ImmutableArray<bool> typeArguments) => genericType || typeArguments.Contains(true);
        public bool GetFunctionPointerType(MethodSignature<bool> signature) => Contains(signature);
        public bool GetModifiedType(bool modifier, bool unmodifiedType, bool isRequired) => modifier || unmodifiedType;
        public bool GetArrayType(bool elementType, ArrayShape shape) => elementType;
        public bool GetSZArrayType(bool elementType) => elementType;
        public bool GetByReferenceType(bool elementType) => elementType;
        public bool GetPointerType(bool elementType) => elementType;
        public bool GetPinnedType(bool elementType) => elementType;
        public bool GetPrimitiveType(PrimitiveTypeCode typeCode) => false;
        public bool GetGenericTypeParameter(object? genericContext, int index) => false;
        public bool GetGenericMethodParameter(object? genericContext, int index) => false;
    }
}
