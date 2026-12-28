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
using ICSharpCode.Decompiler.Metadata;
using RuntimeSpy.ProjectSystem.Core;
using System.Reflection;
using System.Reflection.Metadata;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// A type of an assembly, with its nested types and members below it.
    /// </summary>
    sealed class TypeNode : LazyHierarchyNode {
        readonly AsmSource source;

        public TypeNode(AsmSource source, TypeDefinitionHandle handle) : base(source.File.Metadata.GetString(source.File.Metadata.GetTypeDefinition(handle).Name)) {
            MetadataReader metadata = source.File.Metadata;
            TypeDefinition type = metadata.GetTypeDefinition(handle);
            this.source = source;
            Handle = handle;
            Kind = KindOf(metadata, handle, type);
            Accessibility = AsmClasses.AccessibilityOf(type.Attributes);
            Caption = AsmSignatures.FormatType(metadata, type);
            Icon = AsmIcons.Of(Kind, Accessibility);
            Classes.Add(AsmClasses.Of(Kind));
            Classes.Add(AsmClasses.Of(Accessibility));
        }

        public MetadataFile File => source.File;
        public TypeDefinitionHandle Handle { get; }
        public AsmItemKind Kind { get; }
        public AsmAccessibility Accessibility { get; }

        public override bool CanOpen => true;    // the arrow expands it
        public override bool OpensOnClick => true;
        public override Task OpenAsync() => source.Decompile(Handle, Caption, DecompilationLanguage.CSharp, newTab: false);
        public override IEnumerable<HierarchyNodeCommand> GetCommands() => AsmSource.GetCommands(source.Decompile, Handle, Caption);

        protected override IEnumerable<VSHierarchyNode> CreateChildren() {
            MetadataReader metadata = File.Metadata;
            TypeDefinition type = metadata.GetTypeDefinition(Handle);
            AsmSignatures signatures = new(metadata, type);
            HashSet<MethodDefinitionHandle> accessors = [];

            foreach (TypeDefinitionHandle nested in type.GetNestedTypes()) {
                yield return new TypeNode(source, nested);
            }

            int enumMembers = 0;
            foreach (FieldDefinitionHandle handle in type.GetFields()) {
                FieldDefinition field = metadata.GetFieldDefinition(handle);
                bool isLiteral = field.Attributes.HasFlag(FieldAttributes.Literal);
                if (Kind == AsmItemKind.Enum && !isLiteral) {
                    continue;       // value__, which stores the value
                }
                AsmItemKind kind = Kind == AsmItemKind.Enum ? AsmItemKind.EnumMember : isLiteral ? AsmItemKind.Constant : AsmItemKind.Field;
                string name = metadata.GetString(field.Name);
                yield return new MemberNode(source, Name, handle, kind, AsmClasses.AccessibilityOf(field.Attributes), name,
                    kind == AsmItemKind.EnumMember ? name : signatures.FormatField(field)) {
                    // Members of an enum stay in the order they were declared in.
                    SortPriority = kind == AsmItemKind.EnumMember ? enumMembers++ : (int)AsmItemKind.Field
                };
            }

            foreach (PropertyDefinitionHandle handle in type.GetProperties()) {
                PropertyDefinition property = metadata.GetPropertyDefinition(handle);
                PropertyAccessors methods = property.GetAccessors();
                yield return new MemberNode(source, Name, handle, AsmItemKind.Property, AddAccessors(methods.Getter, methods.Setter),
                    metadata.GetString(property.Name), signatures.FormatProperty(property));
            }

            foreach (EventDefinitionHandle handle in type.GetEvents()) {
                EventDefinition @event = metadata.GetEventDefinition(handle);
                EventAccessors methods = @event.GetAccessors();
                yield return new MemberNode(source, Name, handle, AsmItemKind.Event, AddAccessors(methods.Adder, methods.Remover, methods.Raiser),
                    metadata.GetString(@event.Name), signatures.FormatEvent(@event));
            }

            foreach (MethodDefinitionHandle handle in type.GetMethods()) {
                if (accessors.Contains(handle)) {
                    continue;
                }
                MethodDefinition method = metadata.GetMethodDefinition(handle);
                string name = metadata.GetString(method.Name);
                yield return new MemberNode(source, Name, handle, name is ".ctor" or ".cctor" ? AsmItemKind.Constructor : AsmItemKind.Method,
                    AsmClasses.AccessibilityOf(method.Attributes), name, signatures.FormatMethod(method));
            }

            // Leaves the accessors out of the methods. A property is as accessible as its most accessible accessor.
            AsmAccessibility AddAccessors(params MethodDefinitionHandle[] handles) {
                AsmAccessibility result = AsmAccessibility.Private;
                foreach (MethodDefinitionHandle handle in handles) {
                    if (!handle.IsNil) {
                        accessors.Add(handle);
                        AsmAccessibility accessibility = AsmClasses.AccessibilityOf(metadata.GetMethodDefinition(handle).Attributes);
                        result = accessibility > result ? accessibility : result;
                    }
                }
                return result;
            }
        }

        static AsmItemKind KindOf(MetadataReader metadata, TypeDefinitionHandle handle, TypeDefinition type) {
            return type.Attributes.HasFlag(TypeAttributes.Interface) ? AsmItemKind.Interface
                : type.IsEnum(metadata) ? AsmItemKind.Enum
                : type.IsDelegate(metadata) ? AsmItemKind.Delegate
                : handle.IsValueType(metadata) ? AsmItemKind.Struct
                : AsmItemKind.Class;
        }
    }
}
