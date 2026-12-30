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
using ICSharpCode.Decompiler.CSharp.OutputVisitor;
using ICSharpCode.Decompiler.CSharp.Syntax;
using ICSharpCode.Decompiler.Documentation;
using ICSharpCode.Decompiler.Metadata;
using ICSharpCode.Decompiler.Output;
using ICSharpCode.Decompiler.TypeSystem;
using System.Net;
using System.Reflection.Metadata;
using System.Text.RegularExpressions;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    /// <summary>
    /// Describes types and members, for the box that appears when the mouse is over one in decompiled code.
    /// The names in it look like those in the assembly tree.
    /// </summary>
    sealed partial class SymbolWriter {
        const ConversionFlags FLAGS = ConversionFlags.All & ~(ConversionFlags.ShowBody | ConversionFlags.PlaceReturnTypeAfterParameterList
            | ConversionFlags.UseFullyQualifiedTypeNames | ConversionFlags.UseFullyQualifiedEntityNames | ConversionFlags.SupportExtensionDeclarations);

        readonly AsmResolver files;
        readonly CSharpAmbience ambience = new();
        readonly CSharpFormattingOptions formatting = FormattingOptionsFactory.CreateEmpty();
        readonly Dictionary<string, StyledText> links = [];
        readonly Dictionary<string, ITypeDefinition?> types = [];
        readonly Dictionary<MetadataFile, HashSet<string>> publicNamespaces = [];

        public SymbolWriter(AsmResolver files) => this.files = files;

        /// <summary>
        /// What the documentation of the symbols described so far refers to, by ID.
        /// </summary>
        public IReadOnlyDictionary<string, StyledText> Links => links;

        public CodeSymbol Describe(string path, int token, IEntity entity) {
            string? documentation = files.GetDocumentation(path)?.GetDocumentation(entity);
            if (documentation is not null) {
                foreach (Match match in CrefExpression().Matches(documentation)) {
                    string id = WebUtility.HtmlDecode(match.Groups[2].Value);
                    if (!links.ContainsKey(id)) {
                        links.Add(id, NameOf(id, entity));
                    }
                }
            }
            return new CodeSymbol(path, token, AsmClasses.KindOf(entity), AsmClasses.AccessibilityOf(entity), PrototypeOf(entity), LocationOf(path, entity), documentation);
        }

        StyledText PrototypeOf(IEntity entity) {
            try {
                StyledTextBuilder text = new();
                if (entity is IField { DeclaringTypeDefinition: { Kind: TypeKind.Enum } type, IsConst: true }) {
                    text.Append(type.Name, AsmClasses.Of(type));
                    text.Append('.');
                    text.Append(entity.Name, AsmClasses.Of(entity));
                } else {
                    // The "body" of a property is { get; set; }.
                    ambience.ConversionFlags = entity is IProperty ? FLAGS | ConversionFlags.ShowBody : FLAGS;
                    ambience.ConvertSymbol(entity, new PrototypeWriter(text, entity), formatting);
                    text.TrimEnd(' ', '\r', '\n', ';');
                }
                if (entity is IField { IsConst: true } field && !text.ToText().Text.Contains(" = ", StringComparison.Ordinal)
                    && field.GetConstantValue() is object value) {
                    text.Append(" = " + ambience.ConvertConstantValue(value));
                }
                return text.ToText();
            } catch (Exception ex) when (ex is BadImageFormatException or NotSupportedException or ArgumentException or InvalidOperationException) {
                // An obfuscated signature must not get in the way of the code.
                return new StyledText(entity.Name, [new TextStyle(0, entity.Name.Length, AsmClasses.Of(entity))]);
            }
        }

        StyledText LocationOf(string path, IEntity entity) {
            string assembly = Path.GetFileName(path);
            if (string.IsNullOrEmpty(entity.Namespace)) {
                return new StyledText(assembly);
            }
            StyledTextBuilder text = new();
            text.Append(entity.Namespace, $"{AsmClasses.NAMESPACE} {(IsPublicNamespace(entity) ? AsmClasses.PUBLIC : AsmClasses.INTERNAL)}");
            text.Append($" ({assembly})");
            return text.ToText();
        }

        // As in the tree: a namespace is public if any of its types is.
        bool IsPublicNamespace(IEntity entity) {
            if (entity.ParentModule?.MetadataFile is not MetadataFile file) {
                return true;
            }
            if (!publicNamespaces.TryGetValue(file, out HashSet<string>? names)) {
                names = [];
                foreach (TypeDefinitionHandle handle in file.Metadata.TypeDefinitions) {
                    TypeDefinition type = file.Metadata.GetTypeDefinition(handle);
                    if (AsmClasses.AccessibilityOf(type.Attributes) == AsmAccessibility.Public && type.GetDeclaringType().IsNil) {
                        names.Add(file.Metadata.GetString(type.Namespace));
                    }
                }
                publicNamespaces.Add(file, names);
            }
            return names.Contains(entity.Namespace);
        }

        /// <summary>
        /// The short name of what a documentation ID stands for, colored if it can be found.
        /// </summary>
        StyledText NameOf(string id, IEntity context) {
            string name = DocumentationText.ShortName(id);
            if (id.Length < 3 || id[1] != ':') {
                return new StyledText(name);
            }
            if (id[0] == 'T') {
                return FindType(id[2..], context) is ITypeDefinition type ? Styled(name, AsmClasses.Of(type)) : new StyledText(name);
            }

            int parameters = id.IndexOf('(');
            int dot = id.LastIndexOf('.', parameters < 0 ? id.Length - 1 : parameters);
            if (dot < 3 || FindType(id[2..dot], context) is not ITypeDefinition declaringType) {
                return new StyledText(name);
            }
            int nameDot = name.IndexOf('.');
            if (nameDot < 0) {
                return Styled(name, AsmClasses.Of(declaringType));     // a constructor
            }
            string memberName = name[(nameDot + 1)..];
            IMember[] members = [.. declaringType.Members.Where(x => x.Name == memberName && x.SymbolKind != SymbolKind.Accessor)];
            StyledTextBuilder text = new();
            text.Append(name[..nameDot], AsmClasses.Of(declaringType));
            text.Append('.');
            // Overloads only matter here if they look different.
            IMember? member = members.Select(AsmClasses.Of).Distinct().Count() > 1
                ? members.FirstOrDefault(x => IdStringProvider.GetIdString(x) == id) ?? members[0]
                : members.FirstOrDefault();
            text.Append(memberName, member is null ? null : AsmClasses.Of(member));
            return text.ToText();
        }

        static StyledText Styled(string text, string classes) => new(text, [new TextStyle(0, text.Length, classes)]);

        ITypeDefinition? FindType(string name, IEntity context) {
            if (!types.TryGetValue(name, out ITypeDefinition? type)) {
                try {
                    type = IdStringProvider.FindEntity("T:" + name, new SimpleTypeResolveContext(context)) as ITypeDefinition;
                } catch (Exception ex) when (ex is ReflectionNameParseException or BadImageFormatException or ArgumentException) {
                    // anyone can write anything in XML
                }
                types.Add(name, type);
            }
            return type;
        }

        [GeneratedRegex("\\bcref\\s*=\\s*([\"'])(.*?)\\1")]
        private static partial Regex CrefExpression();

        /// <summary>
        /// Adds the colors to what ILSpy writes.
        /// </summary>
        sealed class PrototypeWriter : TextWriterTokenWriter {
            readonly StyledTextBuilder text;
            readonly IEntity described;
            readonly StringWriter part;

            public PrototypeWriter(StyledTextBuilder text, IEntity described) : this(text, described, new StringWriter()) {
            }

            PrototypeWriter(StyledTextBuilder text, IEntity described, StringWriter part) : base(part) {
                this.text = text;
                this.described = described;
                this.part = part;
            }

            public override void WriteIdentifier(Identifier identifier) {
                Flush();
                base.WriteIdentifier(identifier);
                string? classes = ClassesOf(identifier.Parent);
                if (classes is null && described is IMethod { IsConstructor: true, DeclaringTypeDefinition: ITypeDefinition type } && identifier.Name == type.Name) {
                    classes = AsmClasses.Of(type);      // the name of the constructor, which has no symbol
                }
                Flush(classes);
            }

            public override void WriteKeyword(string keyword) {
                Flush();
                base.WriteKeyword(keyword);
                Flush(AsmClasses.KEYWORD);
            }

            public override void WritePrimitiveType(string type) {
                Flush();
                base.WritePrimitiveType(type);
                Flush(AsmClasses.KEYWORD);
            }

            public override void WriteToken(string token) {
                base.WriteToken(token);
                Flush();
            }

            public override void Space() {
                base.Space();
                Flush();
            }

            public override void NewLine() {
                base.NewLine();
                Flush();
            }

            public override void WritePrimitiveValue(object value, LiteralFormat format = LiteralFormat.None) {
                base.WritePrimitiveValue(value, format);
                Flush(value is null or bool ? AsmClasses.KEYWORD : null);
            }

            void Flush(string? classes = null) {
                text.Append(part.ToString(), classes);
                part.GetStringBuilder().Clear();
            }

            string? ClassesOf(AstNode? node) {
                // ILSpy does not say what the name of the described member itself stands for.
                IEntity? entity = node switch {
                    ParameterDeclaration or TypeParameterDeclaration => null,
                    AstType type => type.GetSymbol()?.GetDefinition(),
                    _ => node?.GetSymbol() as IEntity ?? described
                };
                if (node is ParameterDeclaration) {
                    return AsmClasses.PARAMETER;
                }
                if (entity is IMethod { IsConstructor: true, DeclaringTypeDefinition: ITypeDefinition declaringType }) {
                    entity = declaringType;     // C# writes the name of the class here
                }
                return entity is null ? null : AsmClasses.Of(entity);
            }
        }
    }
}
