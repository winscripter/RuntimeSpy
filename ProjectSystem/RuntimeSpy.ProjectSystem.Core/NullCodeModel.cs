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

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Implements <see cref="CodeModel"/> without any actual code-model logic inside.
    /// </summary>
    public sealed class NullCodeModel : CodeModel, CodeModel2 {
        public CodeType CodeTypeFromFullName(string Name) => throw new System.NotImplementedException();
        public CodeNamespace AddNamespace(string Name, object Location, object Position) => throw new System.NotImplementedException();
        public CodeClass AddClass(string Name, object Location, object Position, object Bases, object ImplementedInterfaces, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw new System.NotImplementedException();
        public CodeInterface AddInterface(string Name, object Location, object Position, object Bases, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw new System.NotImplementedException();
        public CodeFunction AddFunction(string Name, object Location, vsCMFunction Kind, object Type, object Position, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw new System.NotImplementedException();
        public CodeVariable AddVariable(string Name, object Location, object Type, object Position, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw new System.NotImplementedException();
        public CodeStruct AddStruct(string Name, object Location, object Position, object Bases, object ImplementedInterfaces, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw new System.NotImplementedException();
        public CodeEnum AddEnum(string Name, object Location, object Position, object Bases, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw new System.NotImplementedException();
        public CodeDelegate AddDelegate(string Name, object Location, object Type, object Position, vsCMAccess Access = vsCMAccess.vsCMAccessDefault) => throw new System.NotImplementedException();
        public CodeAttribute AddAttribute(string Name, object Location, string Value, object Position) => throw new System.NotImplementedException();
        public void Remove(object Element) => throw new System.NotImplementedException();
        public bool IsValidID(string Name) => throw new System.NotImplementedException();
        public CodeTypeRef CreateCodeTypeRef(object Type) => throw new System.NotImplementedException();
        public DTE DTE => throw new System.NotImplementedException();
        public EnvDTE.Project Parent => throw new System.NotImplementedException();
        public string Language => throw new System.NotImplementedException();
        public CodeElements CodeElements => throw new System.NotImplementedException();
        public bool IsCaseSensitive => throw new System.NotImplementedException();
        public void Synchronize() => throw new System.NotImplementedException();
        public string DotNetNameFromLanguageSpecific(string LanguageName) => throw new System.NotImplementedException();
        public string LanguageSpecificNameFromDotNet(string DotNETName) => throw new System.NotImplementedException();
        public CodeElement ElementFromID(string ID) => throw new System.NotImplementedException();
    }
}
