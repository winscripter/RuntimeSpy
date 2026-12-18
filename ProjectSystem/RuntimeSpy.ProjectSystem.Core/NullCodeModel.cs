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

using EnvDTE;
using EnvDTE80;
using System;
using System.Collections;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   Implements <see cref="CodeModel"/> without any actual code-model logic inside. It is the code model of
    ///   projects whose language has no code model (plain text, solution folders, unmodelled projects): it is
    ///   always empty, and anything that would add code throws <see cref="NotSupportedException"/>.
    /// </para>
    /// </summary>
    public sealed class NullCodeModel : CodeModel, CodeModel2 {
        readonly DTE dte;
        readonly EnvDTE.Project parent;
        readonly NullCodeElements codeElements;

        /// <summary>
        /// Creates an empty code model.
        /// </summary>
        /// <param name="dte">The DTE.</param>
        /// <param name="parent">The project the code model belongs to.</param>
        /// <param name="language">
        /// The language GUID, as in <see cref="CodeModelLanguageConstants"/>, or empty when the project has no language.
        /// </param>
        public NullCodeModel(DTE dte, EnvDTE.Project parent, string language = "") {
            this.dte = dte;
            this.parent = parent;
            Language = language ?? string.Empty;
            codeElements = new NullCodeElements(dte, this);
        }

        public DTE DTE => dte;
        public EnvDTE.Project Parent => parent;
        public string Language { get; }

        /// <summary>
        /// The top-level code elements. Always empty.
        /// </summary>
        public CodeElements CodeElements => codeElements;

        /// <summary>
        /// Visual Basic is the only case-insensitive language Visual Studio models.
        /// </summary>
        public bool IsCaseSensitive => !string.Equals(Language, CodeModelLanguageConstants.vsCMLanguageVB, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// There are no types, so no type is ever found.
        /// </summary>
        /// <param name="Name">The full name of the type.</param>
        /// <returns>Null.</returns>
        public CodeType CodeTypeFromFullName(string Name) => null!;

        /// <summary>
        /// There are no elements, so no element is ever found.
        /// </summary>
        /// <param name="ID">The element ID.</param>
        /// <returns>Null.</returns>
        public CodeElement ElementFromID(string ID) => null!;

        /// <summary>
        /// Whether <paramref name="Name"/> is a valid identifier: a letter or underscore followed by letters,
        /// digits or underscores. This is the rule every modelled .NET language shares.
        /// </summary>
        /// <param name="Name">The name to check.</param>
        /// <returns>True if it is a valid identifier.</returns>
        public bool IsValidID(string Name) {
            if (string.IsNullOrEmpty(Name) || !(char.IsLetter(Name[0]) || Name[0] == '_')) {
                return false;
            }
            return Name.All(c => char.IsLetterOrDigit(c) || c == '_');
        }

        /// <summary>
        /// Nothing to synchronize: there is no code.
        /// </summary>
        public void Synchronize() {
        }

        /// <summary>
        /// Without a language, names are the same in every language.
        /// </summary>
        /// <param name="LanguageName">The language-specific name.</param>
        /// <returns><paramref name="LanguageName"/>.</returns>
        public string DotNetNameFromLanguageSpecific(string LanguageName) => LanguageName;

        /// <summary>
        /// Without a language, names are the same in every language.
        /// </summary>
        /// <param name="DotNETName">The .NET name.</param>
        /// <returns><paramref name="DotNETName"/>.</returns>
        public string LanguageSpecificNameFromDotNet(string DotNETName) => DotNETName;

        #region Not supported: there is no code to change

        /// <exception cref="NotSupportedException">Always.</exception>
        public CodeNamespace AddNamespace(string Name, object Location, object Position) => throw NoCode();

        /// <exception cref="NotSupportedException">Always.</exception>
        public CodeClass AddClass(string Name, object Location, object Position, object Bases, object ImplementedInterfaces, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw NoCode();

        /// <exception cref="NotSupportedException">Always.</exception>
        public CodeInterface AddInterface(string Name, object Location, object Position, object Bases, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw NoCode();

        /// <exception cref="NotSupportedException">Always.</exception>
        public CodeFunction AddFunction(string Name, object Location, vsCMFunction Kind, object Type, object Position, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw NoCode();

        /// <exception cref="NotSupportedException">Always.</exception>
        public CodeVariable AddVariable(string Name, object Location, object Type, object Position, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw NoCode();

        /// <exception cref="NotSupportedException">Always.</exception>
        public CodeStruct AddStruct(string Name, object Location, object Position, object Bases, object ImplementedInterfaces, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw NoCode();

        /// <exception cref="NotSupportedException">Always.</exception>
        public CodeEnum AddEnum(string Name, object Location, object Position, object Bases, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw NoCode();

        /// <exception cref="NotSupportedException">Always.</exception>
        public CodeDelegate AddDelegate(string Name, object Location, object Type, object Position, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw NoCode();

        /// <exception cref="NotSupportedException">Always.</exception>
        public CodeAttribute AddAttribute(string Name, object Location, string Value, object Position) => throw NoCode();

        /// <exception cref="NotSupportedException">Always.</exception>
        public void Remove(object Element) => throw NoCode();

        /// <exception cref="NotSupportedException">Always.</exception>
        public CodeTypeRef CreateCodeTypeRef(object Type) => throw NoCode();

        static NotSupportedException NoCode() => new("This project has no code model: its language does not support one");

        #endregion

        /// <summary>
        /// An empty <see cref="EnvDTE.CodeElements"/>.
        /// </summary>
        sealed class NullCodeElements : CodeElements {
            readonly DTE dte;
            readonly object parent;

            public NullCodeElements(DTE dte, object parent) {
                this.dte = dte;
                this.parent = parent;
            }

            public IEnumerator GetEnumerator() => Array.Empty<CodeElement>().GetEnumerator();

            /// <exception cref="ArgumentException">Always: the collection is empty.</exception>
            public CodeElement Item(object index) => throw new ArgumentException("The code model is empty", nameof(index));

            public void Reserved1(object Element) {
            }

            /// <summary>
            /// With no elements, any name is unique, so <paramref name="Prefix"/> is returned as is.
            /// </summary>
            /// <param name="Prefix">The name to make unique.</param>
            /// <param name="NewName">Receives <paramref name="Prefix"/>.</param>
            /// <returns>True.</returns>
            public bool CreateUniqueID(string Prefix, ref string NewName) {
                NewName = Prefix;
                return true;
            }

            public DTE DTE => dte;
            public object Parent => parent;
            public int Count => 0;
        }
    }
}
