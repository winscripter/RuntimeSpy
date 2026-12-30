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

using RuntimeSpy.ProjectSystem.Core;
using System.Reflection.Metadata;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// A namespace of an assembly, with its types below it.
    /// </summary>
    sealed class NamespaceNode : LazyHierarchyNode {
        readonly AsmSource source;
        readonly TypeDefinitionHandle[] types;

        public NamespaceNode(AsmSource source, string name, TypeDefinitionHandle[] types) : base(name, AsmIcons.Namespace) {
            this.source = source;
            this.types = types;
            if (name.Length == 0) {
                Caption = "-";      // the global namespace
            }
            Classes.Add(AsmClasses.NAMESPACE);
            // A namespace is public if any of its types is.
            bool isPublic = types.Any(x => AsmClasses.AccessibilityOf(source.File.Metadata.GetTypeDefinition(x).Attributes) == AsmAccessibility.Public);
            Classes.Add(isPublic ? AsmClasses.PUBLIC : AsmClasses.INTERNAL);
        }

        public override bool OpensOnClick => true;     // expands it

        protected override IEnumerable<VSHierarchyNode> CreateChildren() => types.Select(x => new TypeNode(source, x));
    }
}
