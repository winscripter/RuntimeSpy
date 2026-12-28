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

using ICSharpCode.Decompiler.Metadata;
using RuntimeSpy.ProjectSystem.Core;
using System.Reflection.Metadata;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// A field, property, event or method of a type.
    /// </summary>
    sealed class MemberNode : CustomHierarchyNode {
        readonly AsmSource source;
        readonly string typeName;

        public MemberNode(AsmSource source, string typeName, EntityHandle handle, AsmItemKind kind, AsmAccessibility accessibility, string name, string caption)
            : base(name, AsmIcons.Of(kind, accessibility)) {
            this.source = source;
            this.typeName = typeName;
            Handle = handle;
            Kind = kind;
            Accessibility = accessibility;
            Caption = caption;
            SortPriority = (int)kind;       // nested types come first, with 0
            Classes.Add(AsmClasses.Of(kind));
            Classes.Add(AsmClasses.Of(accessibility));
        }

        public MetadataFile File => source.File;
        public EntityHandle Handle { get; }
        public AsmItemKind Kind { get; }
        public AsmAccessibility Accessibility { get; }

        public override bool CanOpen => true;
        public override bool OpensOnClick => true;
        public override Task OpenAsync() => source.Decompile(Handle, Title, DecompilationLanguage.CSharp, newTab: false);
        public override IEnumerable<HierarchyNodeCommand> GetCommands() => AsmSource.GetCommands(source.Decompile, Handle, Title);

        string Title => $"{typeName}.{Name}";
    }
}
