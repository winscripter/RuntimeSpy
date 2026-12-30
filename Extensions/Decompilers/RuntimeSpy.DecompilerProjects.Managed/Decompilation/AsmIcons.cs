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

using RuntimeSpy.ImageCatalog;
using System.Collections.Concurrent;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// The icons of the assembly tree. Each GetWebDataUri call creates a new string, so they are
    /// kept here, for the thousands of nodes to share.
    /// </summary>
    static class AsmIcons {
        static readonly ConcurrentDictionary<ImageFiles, string> uris = new();

        public static string Assembly => UriOf(KnownImages.Assembly);
        public static string Module => UriOf(KnownImages.Module);
        public static string Namespace => UriOf(KnownImages.Namespace);

        public static string Of(AsmItemKind kind, AsmAccessibility accessibility) => UriOf(kind switch {
            AsmItemKind.Class => Pick(accessibility, KnownImages.Class, KnownImages.ClassProtected, KnownImages.ClassFriend, KnownImages.ClassPrivate),
            AsmItemKind.Struct => Pick(accessibility, KnownImages.Structure, KnownImages.StructureProtect, KnownImages.StructureFriend, KnownImages.StructurePrivate),
            AsmItemKind.Interface => KnownImages.CSInterface,       // the catalog has just this one
            AsmItemKind.Enum => Pick(accessibility, KnownImages.Enumerator, KnownImages.EnumProtect, KnownImages.EnumFriend, KnownImages.EnumPrivate),
            AsmItemKind.Delegate => Pick(accessibility, KnownImages.Delegate, KnownImages.DelegateProtected, KnownImages.DelegateFriend, KnownImages.DelegatePrivate),
            AsmItemKind.EnumMember => KnownImages.EnumItem,
            AsmItemKind.Field or AsmItemKind.Constant => Pick(accessibility, KnownImages.Field, KnownImages.FieldProtect, KnownImages.FieldFriend, KnownImages.FieldPrivate),
            AsmItemKind.Property => Pick(accessibility, KnownImages.Property, KnownImages.PropertyProtect, KnownImages.PropertyFriend, KnownImages.PropertyPrivate),
            AsmItemKind.Event => Pick(accessibility, KnownImages.Event, KnownImages.EventProtect, KnownImages.EventFriend, KnownImages.EventPrivate),
            _ => Pick(accessibility, KnownImages.Method, KnownImages.MethodProtect, KnownImages.MethodFriend, KnownImages.MethodPrivate)
        });

        static ImageFiles Pick(AsmAccessibility accessibility, ImageFiles @public, ImageFiles @protected, ImageFiles @internal, ImageFiles @private) => accessibility switch {
            AsmAccessibility.Public => @public,
            AsmAccessibility.Internal => @internal,
            AsmAccessibility.Private => @private,
            _ => @protected
        };

        static string UriOf(ImageFiles image) => uris.GetOrAdd(image, x => x.GetWebDataUri());
    }
}
