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
using ICSharpCode.Decompiler.CSharp.Syntax;
using ICSharpCode.Decompiler.CSharp.Transforms;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// Puts the members of each type in the order of a <see cref="TypeOrdering"/>. Members of the same kind stay in
    /// the order they were declared in.
    /// </summary>
    sealed class MemberOrderTransform : IAstTransform {
        readonly OrderedMember[] order;
        readonly int positionOfOthers;

        public MemberOrderTransform(TypeOrdering ordering) {
            order = ordering.Orderings;
            int others = Array.IndexOf(order, OrderedMember.Ignored);
            if (others < 0) {
                others = Array.FindIndex(order, x => x is OrderedMember.StaticMethod or OrderedMember.Method or OrderedMember.AnyMethod);
            }
            // Listed kinds have odd positions, which leaves room before each of them.
            positionOfOthers = others < 0 ? order.Length * 2 : others * 2;
        }

        public void Run(AstNode rootNode, TransformContext context) {
            foreach (TypeDeclaration type in rootNode.DescendantsAndSelf.OfType<TypeDeclaration>().ToArray()) {
                if (type.ClassType == ClassType.Enum) {
                    continue;       // the order gives its members their values
                }
                EntityDeclaration[] members = [.. type.Members];
                EntityDeclaration[] sorted = [.. members.OrderBy(PositionOf)];
                if (!members.SequenceEqual(sorted)) {
                    type.Members.Clear();
                    type.Members.AddRange(sorted);
                }
            }
        }

        int PositionOf(EntityDeclaration member) {
            foreach (OrderedMember kind in KindsOf(member)) {
                int index = Array.IndexOf(order, kind);
                if (index >= 0) {
                    return (index * 2) + 1;
                }
            }
            return positionOfOthers;
        }

        // The kinds a member belongs to, the most specific first.
        static OrderedMember[] KindsOf(EntityDeclaration member) {
            bool isStatic = member.HasModifier(Modifiers.Static);
            return member switch {
                FieldDeclaration when member.HasModifier(Modifiers.Const) => [OrderedMember.ConstField],
                FieldDeclaration when isStatic && member.HasModifier(Modifiers.Readonly) => [OrderedMember.StaticReadonlyField, OrderedMember.StaticField],
                FieldDeclaration when isStatic => [OrderedMember.StaticField],
                PropertyDeclaration when isStatic => [OrderedMember.StaticProperty],
                MethodDeclaration => [isStatic ? OrderedMember.StaticMethod : OrderedMember.Method, OrderedMember.AnyMethod],
                TypeDeclaration type => type.ClassType switch {
                    ClassType.Class or ClassType.RecordClass => [OrderedMember.Class],
                    ClassType.Struct or ClassType.RecordStruct => [OrderedMember.Struct],
                    ClassType.Interface => [OrderedMember.Interface],
                    ClassType.Enum => [OrderedMember.Enum],
                    _ => []
                },
                _ => []
            };
        }
    }
}
