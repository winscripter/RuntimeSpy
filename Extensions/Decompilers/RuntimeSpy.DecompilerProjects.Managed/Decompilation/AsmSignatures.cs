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

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// Writes the members of a type the way the tree shows them: "Add(int, string) : void". Names of types are
    /// short and come from the metadata alone, so the assemblies they are in do not have to be there.
    /// </summary>
    sealed class AsmSignatures : ISignatureTypeProvider<string, ImmutableArray<string>> {
        readonly MetadataReader metadata;
        readonly ImmutableArray<string> typeParameters;
        readonly string typeName;

        public AsmSignatures(MetadataReader metadata, TypeDefinition type) {
            this.metadata = metadata;
            typeParameters = NamesOf(metadata, type.GetGenericParameters());
            typeName = WithoutArity(metadata.GetString(type.Name), out _);
        }

        /// <summary>
        /// Gets the name of a type or member for the title of a tab, as the nodes of the tree do.
        /// </summary>
        /// <param name="fileSystem">The file system of the VM.</param>
        /// <param name="path">The path of the assembly.</param>
        /// <param name="handle">The type or member.</param>
        /// <returns>The name.</returns>
        /// <exception cref="IOException">The assembly could not be read.</exception>
        public static string GetTitle(Zio.IFileSystem fileSystem, string path, EntityHandle handle) {
            using ICSharpCode.Decompiler.Metadata.MetadataFile file = AsmTree.ReadMetadata(fileSystem, path);
            MetadataReader metadata = file.Metadata;
            switch (handle.Kind) {
                case HandleKind.TypeDefinition:
                    return FormatType(metadata, metadata.GetTypeDefinition((TypeDefinitionHandle)handle));
                case HandleKind.FieldDefinition:
                    FieldDefinition field = metadata.GetFieldDefinition((FieldDefinitionHandle)handle);
                    return Member(field.GetDeclaringType(), field.Name);
                case HandleKind.PropertyDefinition:
                    PropertyDefinition property = metadata.GetPropertyDefinition((PropertyDefinitionHandle)handle);
                    PropertyAccessors accessors = property.GetAccessors();
                    return OfAccessor(accessors.Getter.IsNil ? accessors.Setter : accessors.Getter, property.Name);
                case HandleKind.EventDefinition:
                    EventDefinition @event = metadata.GetEventDefinition((EventDefinitionHandle)handle);
                    return OfAccessor(@event.GetAccessors().Adder, @event.Name);
                default:
                    MethodDefinition method = metadata.GetMethodDefinition((MethodDefinitionHandle)handle);
                    return Member(method.GetDeclaringType(), method.Name);
            }

            string OfAccessor(MethodDefinitionHandle accessor, StringHandle name) {
                return accessor.IsNil ? metadata.GetString(name) : Member(metadata.GetMethodDefinition(accessor).GetDeclaringType(), name);
            }

            string Member(TypeDefinitionHandle type, StringHandle name) {
                return $"{metadata.GetString(metadata.GetTypeDefinition(type).Name)}.{metadata.GetString(name)}";
            }
        }

        /// <summary>
        /// Writes the name of a type: "List&lt;T&gt;".
        /// </summary>
        public static string FormatType(MetadataReader metadata, TypeDefinition type) {
            string name = WithoutArity(metadata.GetString(type.Name), out int arity);
            // A nested type repeats the type parameters of the types it is in, before its own.
            ImmutableArray<string> parameters = arity == 0 ? [] : NamesOf(metadata, type.GetGenericParameters());
            return name + TypeArguments(parameters.Skip(parameters.Length - arity));
        }

        public string FormatField(FieldDefinition field) => $"{metadata.GetString(field.Name)} : {field.DecodeSignature(this, [])}";

        public string FormatProperty(PropertyDefinition property) {
            MethodSignature<string> signature = property.DecodeSignature(this, []);
            string parameters = signature.ParameterTypes.IsEmpty ? "" : $"[{string.Join(", ", signature.ParameterTypes)}]";
            return $"{metadata.GetString(property.Name)}{parameters} : {signature.ReturnType}";
        }

        public string FormatEvent(EventDefinition @event) {
            string type = @event.Type.Kind switch {
                HandleKind.TypeDefinition => GetTypeFromDefinition(metadata, (TypeDefinitionHandle)@event.Type, 0),
                HandleKind.TypeReference => GetTypeFromReference(metadata, (TypeReferenceHandle)@event.Type, 0),
                HandleKind.TypeSpecification => metadata.GetTypeSpecification((TypeSpecificationHandle)@event.Type).DecodeSignature(this, []),
                _ => "?"
            };
            return $"{metadata.GetString(@event.Name)} : {type}";
        }

        public string FormatMethod(MethodDefinition method) {
            ImmutableArray<string> methodParameters = NamesOf(metadata, method.GetGenericParameters());
            MethodSignature<string> signature = method.DecodeSignature(this, methodParameters);
            string name = metadata.GetString(method.Name);
            string parameters = $"({string.Join(", ", signature.ParameterTypes)})";
            return name switch {
                ".ctor" => typeName + parameters,
                ".cctor" => $"static {typeName}{parameters}",
                _ => $"{name}{TypeArguments(methodParameters)}{parameters} : {signature.ReturnType}"
            };
        }

        #region ISignatureTypeProvider

        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode switch {
            PrimitiveTypeCode.Boolean => "bool",
            PrimitiveTypeCode.Byte => "byte",
            PrimitiveTypeCode.SByte => "sbyte",
            PrimitiveTypeCode.Char => "char",
            PrimitiveTypeCode.Int16 => "short",
            PrimitiveTypeCode.UInt16 => "ushort",
            PrimitiveTypeCode.Int32 => "int",
            PrimitiveTypeCode.UInt32 => "uint",
            PrimitiveTypeCode.Int64 => "long",
            PrimitiveTypeCode.UInt64 => "ulong",
            PrimitiveTypeCode.Single => "float",
            PrimitiveTypeCode.Double => "double",
            PrimitiveTypeCode.IntPtr => "nint",
            PrimitiveTypeCode.UIntPtr => "nuint",
            PrimitiveTypeCode.Object => "object",
            PrimitiveTypeCode.String => "string",
            PrimitiveTypeCode.Void => "void",
            _ => typeCode.ToString()
        };

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) {
            return WithoutArity(reader.GetString(reader.GetTypeDefinition(handle).Name), out _);
        }

        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) {
            return WithoutArity(reader.GetString(reader.GetTypeReference(handle).Name), out _);
        }

        // Compilers do not use one inside a signature, and following it could go round in circles in a broken file.
        public string GetTypeFromSpecification(MetadataReader reader, ImmutableArray<string> genericContext, TypeSpecificationHandle handle, byte rawTypeKind) => "?";

        public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) {
            return genericType == "Nullable" && typeArguments.Length == 1
                ? typeArguments[0] + "?"
                : genericType + TypeArguments(typeArguments);
        }

        public string GetGenericTypeParameter(ImmutableArray<string> genericContext, int index) {
            return index < typeParameters.Length ? typeParameters[index] : "!" + index;
        }

        public string GetGenericMethodParameter(ImmutableArray<string> genericContext, int index) {
            return index < genericContext.Length ? genericContext[index] : "!!" + index;
        }

        public string GetFunctionPointerType(MethodSignature<string> signature) {
            return $"delegate*<{string.Join(", ", signature.ParameterTypes.Add(signature.ReturnType))}>";
        }

        public string GetArrayType(string elementType, ArrayShape shape) => $"{elementType}[{new string(',', Math.Clamp(shape.Rank - 1, 0, 31))}]";
        public string GetSZArrayType(string elementType) => elementType + "[]";
        public string GetByReferenceType(string elementType) => "ref " + elementType;
        public string GetPointerType(string elementType) => elementType + "*";
        public string GetPinnedType(string elementType) => elementType;
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;

        #endregion

        static string TypeArguments(IEnumerable<string> names) {
            string list = string.Join(", ", names);
            return list.Length == 0 ? "" : $"<{list}>";
        }

        static ImmutableArray<string> NamesOf(MetadataReader metadata, GenericParameterHandleCollection parameters) {
            return [.. parameters.Select(x => metadata.GetString(metadata.GetGenericParameter(x).Name))];
        }

        // "List`1" is List with one type parameter.
        static string WithoutArity(string name, out int arity) {
            int tick = name.LastIndexOf('`');
            if (tick >= 0 && int.TryParse(name.AsSpan(tick + 1), out arity)) {
                return name[..tick];
            }
            arity = 0;
            return name;
        }
    }
}
