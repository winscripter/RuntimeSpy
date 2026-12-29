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

using ICSharpCode.Decompiler.TypeSystem;
using System.Reflection;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// What an item of the assembly tree is.
    /// </summary>
    public enum AsmItemKind {
        Class,
        Struct,
        Interface,
        Enum,
        Delegate,
        Field,
        Constant,
        EnumMember,
        Property,
        Event,
        Constructor,
        Method
    }

    /// <summary>
    /// The accessibility of a type or member, from the least to the most accessible.
    /// </summary>
    public enum AsmAccessibility {
        Private,
        PrivateProtected,
        Internal,
        Protected,
        ProtectedInternal,
        Public
    }

    /// <summary>
    /// The CSS classes of the items of the assembly tree. A type or member has two: one for what it is,
    /// and one for its accessibility, so <c>.asmtree-method.asmtree-private</c> matches private methods.
    /// </summary>
    static class AsmClasses {
        public const string ASSEMBLY = "asmtree-assembly";
        public const string MODULE = "asmtree-module";
        public const string NAMESPACE = "asmtree-namespace";

        public const string CLASS = "asmtree-class";
        public const string STRUCT = "asmtree-struct";
        public const string INTERFACE = "asmtree-interface";
        public const string ENUM = "asmtree-enum";
        public const string DELEGATE = "asmtree-delegate";
        public const string FIELD = "asmtree-field";
        public const string CONSTANT = "asmtree-constant";
        public const string ENUM_MEMBER = "asmtree-enum-member";
        public const string PROPERTY = "asmtree-property";
        public const string EVENT = "asmtree-event";
        public const string CONSTRUCTOR = "asmtree-constructor";
        public const string METHOD = "asmtree-method";

        public const string PRIVATE = "asmtree-private";
        public const string PRIVATE_PROTECTED = "asmtree-private-protected";
        public const string INTERNAL = "asmtree-internal";
        public const string PROTECTED = "asmtree-protected";
        public const string PROTECTED_INTERNAL = "asmtree-protected-internal";
        public const string PUBLIC = "asmtree-public";

        /// <summary>
        /// A primitive type that code names with a keyword, such as string. CodeMirror's class for keywords.
        /// </summary>
        public const string PRIMITIVE = "keyword";

        // For the box next to the mouse only.
        public const string KEYWORD = "asm-tooltip-keyword";
        public const string PARAMETER = "asm-tooltip-parameter";

        /// <returns>Both classes of a type or member.</returns>
        public static string Of(IEntity entity) => $"{Of(KindOf(entity))} {Of(AccessibilityOf(entity))}";

        public static string Of(AsmItemKind kind) => kind switch {
            AsmItemKind.Class => CLASS,
            AsmItemKind.Struct => STRUCT,
            AsmItemKind.Interface => INTERFACE,
            AsmItemKind.Enum => ENUM,
            AsmItemKind.Delegate => DELEGATE,
            AsmItemKind.Field => FIELD,
            AsmItemKind.Constant => CONSTANT,
            AsmItemKind.EnumMember => ENUM_MEMBER,
            AsmItemKind.Property => PROPERTY,
            AsmItemKind.Event => EVENT,
            AsmItemKind.Constructor => CONSTRUCTOR,
            _ => METHOD
        };

        public static string Of(AsmAccessibility accessibility) => accessibility switch {
            AsmAccessibility.Private => PRIVATE,
            AsmAccessibility.PrivateProtected => PRIVATE_PROTECTED,
            AsmAccessibility.Internal => INTERNAL,
            AsmAccessibility.Protected => PROTECTED,
            AsmAccessibility.ProtectedInternal => PROTECTED_INTERNAL,
            _ => PUBLIC
        };

        public static AsmItemKind KindOf(IEntity entity) => entity switch {
            ITypeDefinition type => type.Kind switch {
                TypeKind.Struct or TypeKind.Void => AsmItemKind.Struct,
                TypeKind.Interface => AsmItemKind.Interface,
                TypeKind.Enum => AsmItemKind.Enum,
                TypeKind.Delegate => AsmItemKind.Delegate,
                _ => AsmItemKind.Class
            },
            IField field => field.DeclaringTypeDefinition?.Kind == TypeKind.Enum ? AsmItemKind.EnumMember
                : field.IsConst ? AsmItemKind.Constant : AsmItemKind.Field,
            IProperty => AsmItemKind.Property,
            IEvent => AsmItemKind.Event,
            IMethod { IsConstructor: true } => AsmItemKind.Constructor,
            _ => AsmItemKind.Method
        };

        public static AsmAccessibility AccessibilityOf(IEntity entity) => entity.Accessibility switch {
            Accessibility.Public => AsmAccessibility.Public,
            Accessibility.ProtectedOrInternal => AsmAccessibility.ProtectedInternal,
            Accessibility.Protected => AsmAccessibility.Protected,
            Accessibility.Internal => AsmAccessibility.Internal,
            Accessibility.ProtectedAndInternal => AsmAccessibility.PrivateProtected,
            _ => AsmAccessibility.Private
        };

        public static AsmAccessibility AccessibilityOf(TypeAttributes attributes) => (attributes & TypeAttributes.VisibilityMask) switch {
            TypeAttributes.Public or TypeAttributes.NestedPublic => AsmAccessibility.Public,
            TypeAttributes.NestedFamORAssem => AsmAccessibility.ProtectedInternal,
            TypeAttributes.NestedFamily => AsmAccessibility.Protected,
            TypeAttributes.NestedFamANDAssem => AsmAccessibility.PrivateProtected,
            TypeAttributes.NestedPrivate => AsmAccessibility.Private,
            _ => AsmAccessibility.Internal
        };

        public static AsmAccessibility AccessibilityOf(MethodAttributes attributes) => (attributes & MethodAttributes.MemberAccessMask) switch {
            MethodAttributes.Public => AsmAccessibility.Public,
            MethodAttributes.FamORAssem => AsmAccessibility.ProtectedInternal,
            MethodAttributes.Family => AsmAccessibility.Protected,
            MethodAttributes.Assembly => AsmAccessibility.Internal,
            MethodAttributes.FamANDAssem => AsmAccessibility.PrivateProtected,
            _ => AsmAccessibility.Private
        };

        // The access bits of fields have the same values as those of methods.
        public static AsmAccessibility AccessibilityOf(FieldAttributes attributes) => AccessibilityOf((MethodAttributes)(attributes & FieldAttributes.FieldAccessMask));
    }
}
