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

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Xml.Linq;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// The part of the decompiler that runs in the web worker, in a .NET runtime of its own. Nothing here shares
    /// memory with the IDE. wwwroot/decompiler.worker.js calls it.
    /// </summary>
    [SupportedOSPlatform("browser")]
    static partial class DecompilerWorker {
        static readonly AsmResolver files = new();

        [JSExport]
        internal static void AddFile(string path, byte[] content) => files.Add(path, content);

        [JSExport]
        internal static string Decompile(string path, int token, int language, string settings) {
            DecompilerSettings2 loaded = new();
            loaded.LoadFromXml2(XElement.Parse(settings));
            return new CodeOut(loaded, files).Decompile(path, MetadataTokens.EntityHandle(token), (DecompilationLanguage)language).Serialize();
        }
    }
}
