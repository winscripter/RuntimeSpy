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


using RuntimeSpy.DecompilerProjects.Managed.Decompilation;
using System.Xml;
using System.Xml.Linq;
using Zio;

namespace RuntimeSpy.DecompilerProjects.Managed {
    /// <summary>
    /// Reads and writes the project file:
    /// <code>
    /// &lt;ManagedDecompilerProject&gt;
    ///   &lt;Assembly Path="/C/Apps/App.dll" /&gt;
    /// &lt;/ManagedDecompilerProject&gt;
    /// </code>
    /// Whatever else is added to <see cref="ManagedDecompilerProjectModel"/> has to be added to both methods.
    /// </summary>
    static class ManagedDecompilerProjectFile {
        const string ROOT = "ManagedDecompilerProject";
        const string ASSEMBLY = "Assembly";
        const string PATH = "Path";

        /// <exception cref="IOException">The file could not be read, or is not a project file.</exception>
        public static ManagedDecompilerProjectModel Read(IFileSystem fileSystem, UPath file) {
            XElement root;

            try {
                root = XDocument.Parse(fileSystem.ReadAllText(file)).Root!;
            } catch (XmlException ex) {
                throw new IOException($"'{file}' is not a valid project file: {ex.Message}", ex);
            }

            if (root.Name != ROOT) {
                throw new IOException($"'{file}' is not a managed decompiler project.");
            }

            var model = new ManagedDecompilerProjectModel {
                Assemblies = root.Elements(ASSEMBLY).Select(x => (string?)x.Attribute(PATH)).OfType<string>().ToList()
            };

            UPath options = file.ChangeExtension(".dcopts");
            if (!fileSystem.FileExists(options)) {
                return model;       // the defaults
            }

            try {
                XElement? dcoptsRoot = XDocument.Parse(fileSystem.ReadAllText(options)).Root!;
                model.DecompilerSettings.LoadFromXml2(dcoptsRoot);
            } catch (XmlException ex) {
                throw new IOException($"'{options}' is not a decompiler options file: {ex.Message}", ex);
            }

            return model;
        }

        public static void Write(IFileSystem fileSystem, UPath file, ManagedDecompilerProjectModel model) {
            XElement root = new(ROOT, model.Assemblies.Select(x => new XElement(ASSEMBLY, new XAttribute(PATH, x))));
            fileSystem.WriteAllText(file, root.ToString());

            using StringWriter sw = new();
            using XmlWriter xw = XmlWriter.Create(sw, DecompilerSettings2.WriterSettings);
            model.DecompilerSettings.SaveToXml2().Save(xw);
            xw.Flush();

            fileSystem.WriteAllText(file.ChangeExtension(".dcopts").FullName, sw.ToString());
        }
    }
}
