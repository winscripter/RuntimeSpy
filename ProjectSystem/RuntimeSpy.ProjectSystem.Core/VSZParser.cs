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

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Parses vsz (visual studio wizard) files.
    /// </summary>
    public class VSZFormat {
        readonly Dictionary<string, string> contextParameters = new(StringComparer.OrdinalIgnoreCase);
        readonly List<VSZParam> customParameters = new();
        string version = VSZFormatVersions.Wizard8_0;

        public Dictionary<string, string> ContextParameters => contextParameters;

        public List<VSZParam> CustomParameters => customParameters;

        public bool IsRecognizedWizardFileVersion => VSZFormatVersions.IsEqualTo(version, VSZFormatVersions.Wizard6_0)
                    || VSZFormatVersions.IsEqualTo(version, VSZFormatVersions.Wizard7_0)
                    || VSZFormatVersions.IsEqualTo(version, VSZFormatVersions.Wizard7_1)
                    || VSZFormatVersions.IsEqualTo(version, VSZFormatVersions.Wizard8_0);

        public string Version {
            get => version;
            set => version = value;
        }

        public static bool TryParse(TextReader vszReader, [NotNullWhen(true)] out VSZFormat? format) {
            format = null;

            VSZFormat parsing = new();

            string version = vszReader.ReadLine() ?? throw new IOException("Can't parse VSZ file: can't read version");
            parsing.Version = version;

            string? line;
            while ((line = vszReader.ReadLine()) is not null) {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                if (line.StartsWith("Param=", StringComparison.OrdinalIgnoreCase)) {
                    bool parsedCustomParameter = VSZParam.TryParse(line, out VSZParam? vszParam);
                    if (!parsedCustomParameter)
                        throw new FormatException("Can't parse VSZ file: this line doesn't correctly resemble a VSZ custom parameter " + line);
                    parsing.CustomParameters.Add(vszParam!);
                } else {
                    int equals = line.IndexOf('=');
                    if (equals == -1) {
                        throw new FormatException("Invalid VSZ context parameter: " + line);
                    }
                    string name = line[..equals].Trim();
                    string value = line[(equals + 1)..].Trim();
                    parsing.ContextParameters[name] = value;
                }
            }

            format = parsing;
            return true;
        }

        public bool TryGetCustomParameter(string name, [NotNullWhen(true)] out VSZParam? param) {
            param = customParameters.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            return param is not null;
        }

        public void SetOrAddCustomParameter(string name, string value) {
            if (TryGetCustomParameter(name, out VSZParam? param)) {
                param.Value = value;
            } else {
                customParameters.Add(new VSZParam(name, value));
            }
        }

        public void Write(TextWriter writer) {
            writer.WriteLine(version);

            // context parameters go first
            foreach (KeyValuePair<string, string> contextParameter in contextParameters) {
                writer.WriteLine($"{contextParameter.Key}={contextParameter.Value}");
            }

            foreach (VSZParam customParameter in customParameters) {
                writer.WriteLine(customParameter.ToString());
            }
        }
    }

    /// <summary>
    /// First line inside a vsz file starts with the "VSWizard &lt;VERSION&gt;". Identifies the
    /// possible versions.
    /// </summary>
    public static class VSZFormatVersions {
        /// <summary>
        /// Visual Studio 6.0 (1998)
        /// </summary>
        public const string Wizard6_0 = "VSWizard 6.0";

        /// <summary>
        /// Visual Studio 7.0 (2002)
        /// </summary>
        public const string Wizard7_0 = "VSWizard 7.0";

        /// <summary>
        /// Visual Studio 7.1 (2003)
        /// </summary>
        public const string Wizard7_1 = "VSWizard 7.1";

        /// <summary>
        /// Visual Studio 8.0 (2005)
        /// </summary>
        public const string Wizard8_0 = "VSWizard 8.0";

        public static bool IsEqualTo(string vszFormat, string against) {
            return vszFormat.Equals(against, StringComparison.InvariantCultureIgnoreCase);
        }
    }

    /// <summary>
    /// The param value of a vsz file.
    /// </summary>
    public class VSZParam {
        public VSZParam(string name, string value) {
            Name = name;
            Value = value;
        }

        public string Name { get; set; }
        public string Value { get; set; }

        public static bool TryParse(string text, [NotNullWhen(true)] out VSZParam? param) {
            param = null;
            text = text.Trim();
            if (!text.StartsWith("Param=", StringComparison.Ordinal)) {
                // not a Param line
                return false;
            }

            // skip over the Param= part
            text = text["Param=".Length..].Trim();

            if (text.Length == 0) {
                // It's just Param=
                // ... that's invalid
                return false;
            }

            // delete double quotes if they're present
            // first we have to check whether double quotes are consistent
            // if it's present, there have to be two of them
            int numDoubleQuotes = text.Count(x => x == '\"');
            if (numDoubleQuotes is not 0 and not 2) {
                return false;
            }

            // now let's delete them if they're present
            text = text.Replace("\"", string.Empty);

            // now we have the raw assignment within the Param=.
            // inside there's another = sign, so we have to split
            // it: leading = name, trailing = value.
            int equalsIndex = text.IndexOf('=');
            if (equalsIndex == -1) {
                // there must be an equals
                return false;
            }

            string name = text[..equalsIndex].Trim();
            string value = text[(equalsIndex + 1)..].Trim();

            // finally, let's ensure that we can't have something like this:
            //      Param=" = Something"
            //      Param="Something = "
            // where the name or value is empty

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(value)) {
                return false;
            }

            // good
            param = new(name, value);
            return true;
        }

        public override string ToString() {
            return $"Param=\"{Name} = {Value}\"";
        }
    }
}
