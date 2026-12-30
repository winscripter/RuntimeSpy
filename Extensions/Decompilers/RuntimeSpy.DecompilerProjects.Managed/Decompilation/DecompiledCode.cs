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

using System.Globalization;
using System.Text;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// A place in decompiled code that names a type or member.
    /// </summary>
    /// <param name="Start">Where the name starts, in characters.</param>
    /// <param name="Length">The length of the name.</param>
    /// <param name="Classes">The CSS classes of the item, the same as those in the assembly tree.</param>
    /// <param name="IsDefinition">Whether the type or member is declared here, rather than used.</param>
    /// <param name="Path">The path of the assembly it is in.</param>
    /// <param name="Token">Its metadata token.</param>
    /// <param name="OpenToken">
    /// The token of what to decompile to see it: itself, or its type if there is not much to see otherwise, as for a constructor.
    /// </param>
    public sealed record CodeReference(int Start, int Length, string Classes, bool IsDefinition, string Path, int Token, int OpenToken) {
        public bool IsSameItem(CodeReference other) => Token == other.Token && Path == other.Path;

        /// <summary>
        /// Whether a click opens it. Not for keywords such as string: they are everywhere, and clicking them is mostly by accident.
        /// </summary>
        public bool IsLink => !IsDefinition && Classes != AsmClasses.PRIMITIVE;
    }

    /// <summary>
    /// What to show about a type or member that decompiled code names.
    /// </summary>
    /// <param name="Path">The path of the assembly it is in.</param>
    /// <param name="Token">Its metadata token.</param>
    /// <param name="Kind">What it is.</param>
    /// <param name="Accessibility">Its accessibility.</param>
    /// <param name="Prototype">Its declaration in C#, without the body.</param>
    /// <param name="Location">Its namespace and assembly.</param>
    /// <param name="Documentation">The XML of its documentation, or null if there is none.</param>
    public sealed record CodeSymbol(string Path, int Token, AsmItemKind Kind, AsmAccessibility Accessibility, StyledText Prototype, StyledText Location, string? Documentation);

    /// <summary>
    /// The result of a decompilation.
    /// </summary>
    /// <param name="Text">The code.</param>
    /// <param name="References">The types and members it names, in order.</param>
    /// <param name="Symbols">What those types and members are, each one once.</param>
    /// <param name="Links">The names of what the documentation of the symbols refers to, by ID, such as "T:System.String".</param>
    public sealed record DecompiledCode(string Text, IReadOnlyList<CodeReference> References, IReadOnlyList<CodeSymbol> Symbols, IReadOnlyDictionary<string, StyledText> Links) {
        /// <summary>
        /// Writes everything to one string, for the way from the worker to the IDE. A string is what crosses that border fastest.
        /// </summary>
        public string Serialize() {
            // Lines of numbers: the counts, the lengths of the strings, the references, the symbols (three lines each:
            // the symbol, its prototype, and its location), and the links (two lines: the ID and the text). Then the strings, one after the other, and the code. The numbers refer to the strings by index.
            List<string> strings = [];
            Dictionary<string, int> indexes = [];
            StringBuilder lines = new();
            foreach (CodeReference x in References) {
                lines.Append(CultureInfo.InvariantCulture, $"{x.Start} {x.Length} {IndexOf(x.Classes)} {(x.IsDefinition ? 1 : 0)} {IndexOf(x.Path)} {x.Token} {x.OpenToken}\n");
            }

            foreach (CodeSymbol x in Symbols) {
                int documentation = x.Documentation is null ? -1 : IndexOf(x.Documentation);
                lines.Append(CultureInfo.InvariantCulture, $"{IndexOf(x.Path)} {x.Token} {(int)x.Kind} {(int)x.Accessibility} {documentation}\n");
                AppendText(x.Prototype);
                AppendText(x.Location);
            }
            foreach ((string id, StyledText x) in Links) {
                lines.Append(CultureInfo.InvariantCulture, $"{IndexOf(id)}\n");
                AppendText(x);
            }

            StringBuilder result = new();
            result.Append(CultureInfo.InvariantCulture, $"{strings.Count} {References.Count} {Symbols.Count} {Links.Count}\n");
            foreach (string s in strings) {
                result.Append(CultureInfo.InvariantCulture, $"{s.Length}\n");
            }
            result.Append(lines);
            foreach (string s in strings) {
                result.Append(s);
            }
            return result.Append(Text).ToString();

            // The string and the number of styles, then three numbers for each style.
            void AppendText(StyledText x) {
                lines.Append(CultureInfo.InvariantCulture, $"{IndexOf(x.Text)} {x.Styles.Count}");
                foreach (TextStyle style in x.Styles) {
                    lines.Append(CultureInfo.InvariantCulture, $" {style.Start} {style.Length} {IndexOf(style.Classes)}");
                }
                lines.Append('\n');
            }

            int IndexOf(string s) {
                if (!indexes.TryGetValue(s, out int index)) {
                    index = strings.Count;
                    indexes.Add(s, index);
                    strings.Add(s);
                }
                return index;
            }
        }

        /// <summary>
        /// Reads what <see cref="Serialize"/> wrote.
        /// </summary>
        public static DecompiledCode Deserialize(string data) {
            int position = 0;
            Span<int> numbers = stackalloc int[7];
            ReadNumbers(numbers[..4]);
            string[] strings = new string[numbers[0]];
            CodeReference[] references = new CodeReference[numbers[1]];
            CodeSymbol[] symbols = new CodeSymbol[numbers[2]];
            int linkCount = numbers[3];
            Dictionary<string, StyledText> links = new(linkCount);

            // The strings come after all lines of numbers.
            int[] lengths = new int[strings.Length];
            for (int i = 0; i < lengths.Length; i++) {
                ReadNumbers(numbers[..1]);
                lengths[i] = numbers[0];
            }
            int numbersStart = position;
            for (int i = 0; i < references.Length + symbols.Length * 3 + linkCount * 2; i++) {
                ReadLine();
            }
            for (int i = 0; i < strings.Length; i++) {
                strings[i] = data.Substring(position, lengths[i]);
                position += lengths[i];
            }
            string text = data[position..];

            position = numbersStart;
            for (int i = 0; i < references.Length; i++) {
                ReadNumbers(numbers);
                references[i] = new CodeReference(numbers[0], numbers[1], strings[numbers[2]], numbers[3] != 0, strings[numbers[4]], numbers[5], numbers[6]);
            }
            for (int i = 0; i < symbols.Length; i++) {
                ReadNumbers(numbers[..5]);
                symbols[i] = new CodeSymbol(strings[numbers[0]], numbers[1], (AsmItemKind)numbers[2], (AsmAccessibility)numbers[3], ReadText(), ReadText(), numbers[4] < 0 ? null : strings[numbers[4]]);
            }
            for (int i = 0; i < linkCount; i++) {
                ReadNumbers(numbers[..1]);
                links.Add(strings[numbers[0]], ReadText());
            }
            return new DecompiledCode(text, references, symbols, links);

            StyledText ReadText() {
                ReadOnlySpan<char> line = ReadLine();
                string value = strings[ReadNumber(ref line)];
                TextStyle[] styles = new TextStyle[ReadNumber(ref line)];
                for (int i = 0; i < styles.Length; i++) {
                    styles[i] = new TextStyle(ReadNumber(ref line), ReadNumber(ref line), strings[ReadNumber(ref line)]);
                }
                return new StyledText(value, styles);
            }

            ReadOnlySpan<char> ReadLine() {
                int end = data.IndexOf('\n', position);
                ReadOnlySpan<char> line = data.AsSpan(position, end - position);
                position = end + 1;
                return line;
            }

            void ReadNumbers(Span<int> values) {
                ReadOnlySpan<char> line = ReadLine();
                for (int i = 0; i < values.Length; i++) {
                    values[i] = ReadNumber(ref line);
                }
            }

            static int ReadNumber(ref ReadOnlySpan<char> line) {
                int end = line.IndexOf(' ');
                int value = int.Parse(end < 0 ? line : line[..end], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                line = line[(end + 1)..];
                return value;
            }
        }
    }
}
