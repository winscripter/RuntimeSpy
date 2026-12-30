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
using RuntimeSpy.DecompilerProjects.Managed;
using RuntimeSpy.DecompilerProjects.Managed.Decompilation;
using RuntimeSpy.ProjectSystem.Core.Tests.DecompilationSamples;
using RuntimeSpy.VirtualMachine;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using Xunit;
using Zio;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class DecompilationTests {
        const string DLL = "/C/Apps/Sample.dll";
        static readonly string location = typeof(Sample).Assembly.Location;

        readonly VMDisk disk = new();
        readonly DecompilerSettings2 settings = new();

        public DecompilationTests() {
            disk.FileSystem.CreateDirectory("/C/Apps");
            disk.FileSystem.CreateDirectory("/C/Libs");
            disk.FileSystem.WriteAllBytes(DLL, File.ReadAllBytes(location));
        }

        string Decompile(MemberInfo member, DecompilationLanguage language = DecompilationLanguage.CSharp) => DecompileCode(member, language).Text;

        DecompiledCode DecompileCode(MemberInfo member, DecompilationLanguage language = DecompilationLanguage.CSharp) {
            AsmResolver files = new();
            foreach (DecompilerFile file in AsmFiles.Collect(disk.FileSystem, DLL, new UPath[] { DLL }).Files) {
                files.Add(file.Path, file.Read());
            }
            return new CodeOut(settings, files).Decompile(DLL, MetadataTokens.EntityHandle(member.MetadataToken), language);
        }

        static MethodInfo Method(string name) => typeof(Sample).GetMethod(name)!;

        static void AssertInOrder(string text, params string[] parts) {
            int[] positions = parts.Select(x => text.IndexOf(x, StringComparison.Ordinal)).ToArray();
            Assert.True(positions.All(x => x >= 0) && positions.SequenceEqual(positions.Order()), string.Join(", ", positions) + "\n" + text);
        }

        [Fact]
        public void AMethod_IsWrittenInCSharpAndIL() {
            string code = Decompile(Method(nameof(Sample.Sum)));
            Assert.Contains("public int Sum(int[] numbers)", code);
            Assert.Contains("foreach", code);
            Assert.DoesNotContain("class Sample", code);
            Assert.Contains($"namespace {typeof(Sample).Namespace}", Decompile(typeof(Sample)));

            string il = Decompile(Method(nameof(Sample.Sum)), DecompilationLanguage.IL);
            Assert.Contains(".method public hidebysig", il);
            Assert.Contains("ldarg.1", il);
        }

        [Fact]
        public void EveryKindOfMember_HasBothOutputs() {
            foreach (MemberInfo member in typeof(Sample).GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)) {
                Assert.NotEmpty(Decompile(member));
                Assert.NotEmpty(Decompile(member, DecompilationLanguage.IL));
            }
            Assert.Contains("get_Count", Decompile(typeof(Sample).GetProperty(nameof(Sample.Count))!, DecompilationLanguage.IL));
        }

        [Fact]
        public void Members_AreOrderedAsTheSettingsSay() {
            AssertInOrder(Decompile(typeof(Sample)),
                "const int LIMIT", "static readonly string", "static int counter", "static int Total", "int value;", "public Sample()", "static void Reset", "int Sum(", "class Nested", "enum Mode");

            settings.Ordering.Update("Enum > AnyMethod > ConstField");
            AssertInOrder(Decompile(typeof(Sample)), "enum Mode", "public Sample()", "int Sum(", "static void Reset", "const int LIMIT");
        }

        [Fact]
        public void Documentation_StaysWithItsMember_AndCanBeTurnedOff() {
            disk.FileSystem.WriteAllText("/C/Apps/Sample.xml", $"<doc>\n<members>\n<member name=\"M:{typeof(Sample).FullName}.Reset\">\n<summary>Starts over.</summary>\n</member>\n</members>\n</doc>");
            string code = Decompile(typeof(Sample));
            AssertInOrder(code, "static int Total", "Starts over.", "static void Reset", "int Sum(");
            Assert.Equal(code.IndexOf("static void Reset", StringComparison.Ordinal), code.IndexOf("static void", code.IndexOf("Starts over.", StringComparison.Ordinal), StringComparison.Ordinal));

            settings.ShowXmlDocumentation = false;
            Assert.DoesNotContain("Starts over.", Decompile(typeof(Sample)));
        }

        [Theory]
        [InlineData("<doc><members><member name=\"T:A\"/><member name=\"T:B\"><summary>b</summary></member></members></doc>", "T:B", "<summary>b</summary>")]
        [InlineData("<?xml version='1.0' encoding='UTF-8'?>\n<doc>\n<member id='1' name='M:B.X(System.Int32@)'>é &lt;</member></doc>", "M:B.X(System.Int32@)", "é &lt;")]
        [InlineData("<doc><member name=\"T:B&amp;C\">x</member></doc>", "T:B&C", "x")]
        [InlineData("<doc><member name=\"T:A\"/></doc>", "T:A", null)]
        [InlineData("<doc><member name=\"T:A\">cut off", "T:A", null)]
        [InlineData("<member name=", "T:A", null)]
        [InlineData("", "T:A", null)]
        public void XmlDocs_FindsMembers(string xml, string id, string? expected) {
            Assert.Equal(expected, XmlDocs.TryOpen(System.Text.Encoding.UTF8.GetBytes(xml))!.GetDocumentation(id));
        }

        [Fact]
        public void Documentation_IsOpenedOnce_UntilTheFileChanges() {
            AsmResolver files = new();
            files.Add(DLL, disk.FileSystem.ReadAllBytes(DLL));
            files.Add("/C/Apps/Sample.xml", "<doc></doc>"u8.ToArray());
            PEFile file = files.Open(DLL);
            object? first = files.GetDocumentation(file);
            Assert.IsType<XmlDocs>(first);
            Assert.Same(first, files.GetDocumentation(file));
            files.Add("/C/Apps/Sample.xml", System.Text.Encoding.Unicode.GetPreamble().Concat(System.Text.Encoding.Unicode.GetBytes("<doc>\n</doc>")).ToArray());
            Assert.IsNotType<XmlDocs>(files.GetDocumentation(file));     // UTF-16, which ILSpy reads
        }

        [Fact]
        public void Symbols_GiveLocalsTheirNames_UnlessTheyAreOfAnotherBuild() {
            Assert.DoesNotContain("runningTotal", Decompile(Method(nameof(Sample.Sum))));

            disk.FileSystem.WriteAllBytes("/C/Apps/Sample.pdb", File.ReadAllBytes(Path.ChangeExtension(location, ".pdb")));
            Assert.Contains("runningTotal", Decompile(Method(nameof(Sample.Sum))));

            string other = typeof(ManagedDecompilerProject).Assembly.Location;
            disk.FileSystem.WriteAllBytes("/C/Apps/Sample.pdb", File.ReadAllBytes(Path.ChangeExtension(other, ".pdb")));
            Assert.DoesNotContain("runningTotal", Decompile(Method(nameof(Sample.Sum))));

            disk.FileSystem.WriteAllText("/C/Apps/Sample.pdb", "BSJB and then nonsense");
            Assert.Contains("Sum", Decompile(Method(nameof(Sample.Sum))));
        }

        [Fact]
        public void References_AreFoundNextToTheAssembliesOfTheProject() {
            string folder = Path.GetDirectoryName(location)!;
            disk.FileSystem.WriteAllBytes("/C/Apps/Zio.dll", File.ReadAllBytes(Path.Combine(folder, "Zio.dll")));
            disk.FileSystem.WriteAllBytes("/C/Libs/xunit.assert.dll", File.ReadAllBytes(Path.Combine(folder, "xunit.assert.dll")));
            disk.FileSystem.WriteAllText("/C/Apps/xunit.core.dll", "not an assembly");
            disk.FileSystem.WriteAllBytes("/C/Libs/Unrelated.dll", File.ReadAllBytes(location));

            string[] files = AsmFiles.Collect(disk.FileSystem, DLL, new UPath[] { DLL, "/C/Libs/Unrelated.dll" }).Files.Select(x => x.Path).Order().ToArray();
            IReadOnlyList<MissingAssembly> missing = AsmFiles.Collect(disk.FileSystem, DLL, new UPath[] { DLL, "/C/Libs/Unrelated.dll" }).Missing;
            Assert.Contains(missing, x => x is { Name: "System.Runtime", RequiredBy: "Sample.dll", Version.Major: 10 });
            Assert.Contains(missing, x => x.Name == "xunit.core");      // the file is there, but it is no assembly
            Assert.DoesNotContain(missing, x => x.Name == "Zio");
            Assert.Equal(new[] { DLL, "/C/Apps/Zio.dll", "/C/Libs/xunit.assert.dll" }.Order(), files);
        }

        [Fact]
        public void NoTypeIsEmpty_NotEvenCompilerGeneratedOnes() {
            AsmResolver files = new();
            files.Add(DLL, disk.FileSystem.ReadAllBytes(DLL));
            CodeOut code = new(settings, files);
            MetadataReader metadata = files.Open(DLL).Metadata;
            List<string> empty = new();
            List<string> names = new();
            foreach (TypeDefinitionHandle type in metadata.TypeDefinitions) {
                string name = metadata.GetString(metadata.GetTypeDefinition(type).Name);
                names.Add(name);
                if (string.IsNullOrWhiteSpace(code.Decompile(DLL, type, DecompilationLanguage.CSharp).Text)) {
                    empty.Add(name);
                }
            }
            Assert.Contains("<Module>", names);
            Assert.Contains("<PrivateImplementationDetails>", names);
            Assert.Empty(empty);
            Assert.Contains("class <Module>", code.Decompile(DLL, MetadataTokens.TypeDefinitionHandle(1), DecompilationLanguage.CSharp).Text);
        }

        static string[] Describe(DecompiledCode code, string name) {
            return code.References.Where(x => code.Text.Substring(x.Start, x.Length) == name)
                .Select(x => $"{x.Classes.Replace("asmtree-", "")}{(x.IsDefinition ? " definition" : "")}").Distinct().ToArray();
        }

        [Fact]
        public void References_HaveTheClassesOfTheTree_AndLeadToTheirItem() {
            DecompiledCode code = DecompileCode(typeof(Links));
            Assert.Equal(new[] { "class public definition" }, Describe(code, "Links"));
            Assert.Equal(new[] { "class public" }, Describe(code, "Sample"));      // new Sample(): the constructor looks like its class
            Assert.Equal(new[] { "enum public" }, Describe(code, "Mode"));
            Assert.Equal(new[] { "enum-member public" }, Describe(code, "First"));
            Assert.Equal(new[] { "method public" }, Describe(code, "Sum"));
            Assert.Equal(new[] { "property public" }, Describe(code, "Count"));
            Assert.Equal(new[] { "struct internal definition", "struct internal" }.Order(), Describe(code, "Inner").Order());
            Assert.Equal(new[] { "constant public definition" }, Describe(DecompileCode(typeof(Sample)), "LIMIT"));
            Assert.Empty(Describe(code, "int"));
            Assert.Empty(Describe(code, "string"));

            CodeReference sum = code.References.Single(x => code.Text.Substring(x.Start, x.Length) == "Sum");
            Assert.Equal((DLL, Method(nameof(Sample.Sum)).MetadataToken, sum.Token), (sum.Path, sum.Token, sum.OpenToken));
            CodeReference constructor = code.References.First(x => code.Text.Substring(x.Start, x.Length) == "Sample" && x.Token != x.OpenToken);
            Assert.Equal((typeof(Sample).GetConstructors().Single().MetadataToken, typeof(Sample).MetadataToken), (constructor.Token, constructor.OpenToken));
            CodeReference first = code.References.First(x => code.Text.Substring(x.Start, x.Length) == "First");
            Assert.Equal(typeof(Sample.Mode).MetadataToken, first.OpenToken);
        }

        [Theory]
        [InlineData(DecompilationLanguage.CSharp, "int", "string", "object", "void", "bool")]
        [InlineData(DecompilationLanguage.IL, "int32", "string", "object", "void", "bool")]
        public void PrimitiveTypes_LookLikeKeywords_AndAreDescribed(DecompilationLanguage language, string number, params string[] others) {
            foreach (string runtime in new[] { typeof(object).Assembly.Location, Assembly.Load("System.Runtime").Location }) {
                disk.FileSystem.WriteAllBytes("/C/Apps/" + Path.GetFileName(runtime), File.ReadAllBytes(runtime));
            }
            DecompiledCode code = DecompileCode(typeof(Primitives), language);
            foreach (string name in others.Append(number)) {
                Assert.Equal(new[] { "keyword" }, Describe(code, name));
            }
            Assert.All(code.References.Where(x => x.Classes == "keyword"), x => Assert.False(x.IsLink));

            CodeSymbol Symbol(string name) {
                CodeReference reference = code.References.First(x => code.Text.Substring(x.Start, x.Length) == name);
                return code.Symbols.Single(x => x.Token == reference.Token && x.Path == reference.Path);
            }
            Assert.Equal((typeof(string).MetadataToken, AsmItemKind.Class), (Symbol("string").Token, Symbol("string").Kind));
            Assert.Equal((typeof(int).MetadataToken, AsmItemKind.Struct), (Symbol(number).Token, Symbol(number).Kind));
            Assert.Contains("class String", Symbol("string").Prototype.Text);
            Assert.StartsWith("System (", Symbol("string").Location.Text);
        }

        [Fact]
        public void References_WorkInIL_AndAcrossAssemblies() {
            string folder = Path.GetDirectoryName(location)!;
            disk.FileSystem.WriteAllBytes("/C/Apps/Zio.dll", File.ReadAllBytes(Path.Combine(folder, "Zio.dll")));
            foreach (DecompilationLanguage language in Enum.GetValues<DecompilationLanguage>()) {
                DecompiledCode code = DecompileCode(typeof(Links).GetMethod(nameof(Links.Open))!, language);
                CodeReference reference = code.References.First(x => code.Text.Substring(x.Start, x.Length).EndsWith("IFileSystem", StringComparison.Ordinal));
                Assert.Equal(("/C/Apps/Zio.dll", typeof(IFileSystem).MetadataToken), (reference.Path, reference.OpenToken));
                Assert.Equal("asmtree-interface asmtree-public", reference.Classes);
                Assert.Contains(code.References, x => x.Token == typeof(IFileSystem).GetMethod("FileExists")!.MetadataToken && x.Path == reference.Path);
            }
        }

        [Fact]
        public void TheCode_IsTheSameAsWithoutReferences() {
            AsmResolver files = new();
            files.Add(DLL, disk.FileSystem.ReadAllBytes(DLL));
            foreach (Type type in new[] { typeof(DecompilationTests), typeof(Links) }) {
                TypeDefinitionHandle handle = (TypeDefinitionHandle)MetadataTokens.EntityHandle(type.MetadataToken);
                PEFile file = files.Open(DLL);
                ICSharpCode.Decompiler.PlainTextOutput plain = new();
                new ICSharpCode.Decompiler.Disassembler.ReflectionDisassembler(plain, default) { AssemblyResolver = files, DetectControlStructure = true }.DisassembleType(file, handle);
                Assert.Equal(plain.ToString().ReplaceLineEndings("\n"), new CodeOut(settings, files).Decompile(DLL, handle, DecompilationLanguage.IL).Text);

                settings.ShowXmlDocumentation = false;
                settings.Ordering.Update("Ignored");     // the order of declaration
                string expected = new ICSharpCode.Decompiler.CSharp.CSharpDecompiler(file, files, settings).DecompileTypesAsString(new[] { handle });
                Assert.Equal(expected.ReplaceLineEndings("\n"), new CodeOut(settings, files).Decompile(DLL, handle, DecompilationLanguage.CSharp).Text);
            }
        }

        [Fact]
        public void Code_SurvivesTheWayFromTheWorker() {
            DecompiledCode code = new("line 1\nline 2 \u2028 1 2 3\n", new[] {
                new CodeReference(0, 4, "a b", true, "/C/odd \n name.dll", 0x02000001, 0x02000002),
                new CodeReference(7, 4, "a b", false, "/C/other.dll", 0x7F000001, -5)
            }, new[] {
                new CodeSymbol("/C/other.dll", 0x7F000001, AsmItemKind.Method, AsmAccessibility.Internal, new("void X()\nwhere", new[] { new TextStyle(0, 4, "k"), new TextStyle(5, 1, "a b") }), new(""), "\n<summary>é 1 2\n</summary>"),
                new CodeSymbol("/C/odd \n name.dll", 1, AsmItemKind.Class, AsmAccessibility.Public, new(""), new("N (x)"), null)
            }, new Dictionary<string, StyledText> { ["T:N.\n"] = new("N", new[] { new TextStyle(0, 1, "c") }), [""] = new("") });
            DecompiledCode copy = DecompiledCode.Deserialize(code.Serialize());
            Assert.Equal(code.Text, copy.Text);
            Assert.Equal(code.References, copy.References);
            Assert.Equal(code.Symbols, copy.Symbols);
            Assert.Equal(code.Links, copy.Links);
            Assert.Equal("", DecompiledCode.Deserialize(new DecompiledCode("", Array.Empty<CodeReference>(), Array.Empty<CodeSymbol>(), new Dictionary<string, StyledText>()).Serialize()).Text);
        }

        [Theory]
        [InlineData(DecompilationLanguage.CSharp)]
        [InlineData(DecompilationLanguage.IL)]
        public void Symbols_HavePrototypesAndDocumentation(DecompilationLanguage language) {
            disk.FileSystem.WriteAllText("/C/Apps/Sample.xml", $"<doc><members><member name=\"M:{typeof(Sample).FullName}.Sum(System.Int32[])\"><summary>Adds.</summary></member></members></doc>");
            settings.ShowXmlDocumentation = false;      // that is about the code
            DecompiledCode code = DecompileCode(typeof(Links), language);
            Assert.All(code.References, x => Assert.Single(code.Symbols, y => y.Path == x.Path && y.Token == x.Token));
            CodeSymbol Symbol(MemberInfo member) => code.Symbols.Single(x => x.Token == member.MetadataToken && x.Path == DLL);

            CodeSymbol sum = Symbol(Method(nameof(Sample.Sum)));
            Assert.Equal("public int Sample.Sum(int[] numbers)", sum.Prototype.Text);
            Assert.Equal($"{typeof(Sample).Namespace} (Sample.dll)", sum.Location.Text);
            Assert.Equal(new[] { ("", "Adds.") }, DocumentationText.Read(sum.Documentation, code.Links).Select(Plain));
            Assert.Equal("public class Sample", Symbol(typeof(Sample)).Prototype.Text);
            Assert.Null(Symbol(typeof(Sample)).Documentation);
            Assert.Equal("public Sample.Sample()", Symbol(typeof(Sample).GetConstructors().Single()).Prototype.Text);
            Assert.Equal("internal struct Links.Inner", Symbol(typeof(Links.Inner)).Prototype.Text);
        }

        [Fact]
        public void Symbols_OfConstantsAndProperties() {
            DecompiledCode code = DecompileCode(typeof(Sample));
            string[] prototypes = code.Symbols.Select(x => x.Prototype.Text).ToArray();
            Assert.Contains("public const int Sample.LIMIT = 5", prototypes);
            Assert.Contains(prototypes, x => x.StartsWith("public int Sample.Count { get;", StringComparison.Ordinal));
            Assert.Contains("Mode.First = 1", prototypes);
        }

        [Fact]
        public void TheDocumentationOfDirectReferences_IsCollected() {
            string folder = Path.GetDirectoryName(location)!;
            disk.FileSystem.WriteAllBytes("/C/Apps/Zio.dll", File.ReadAllBytes(Path.Combine(folder, "Zio.dll")));
            disk.FileSystem.WriteAllText("/C/Apps/Zio.xml", "<doc><members><member name=\"T:Zio.IFileSystem\"><summary>Files.</summary></member></members></doc>");
            DecompiledCode code = DecompileCode(typeof(Links).GetMethod(nameof(Links.Open))!);
            CodeSymbol symbol = code.Symbols.Single(x => x.Path == "/C/Apps/Zio.dll" && x.Token == typeof(IFileSystem).MetadataToken);
            Assert.Equal("<summary>Files.</summary>", symbol.Documentation);
            Assert.StartsWith("public interface IFileSystem", symbol.Prototype.Text);
        }

        [Fact]
        public void DocumentationText_IsReadable() {
            string xml = """

                  <summary>Joins  the
                    <see cref="T:System.Collections.Generic.List`1" /> with <paramref name="x"/>, or <see langword="null" />.<para>More.</para></summary>
                  <param name="x">See <see cref="M:System.String.Format(System.String,System.Object)"/> and <see href="https://a.b">this</see>.</param>
                  <param name="empty"></param>
                  <returns><list type="bullet"><item><term>A</term><description>first</description></item><item>B</item></list></returns>
                  <exception cref="T:System.ArgumentNullException"><c>x</c> is &lt;null&gt;.</exception>
                """;
            Dictionary<string, StyledText> links = new() { ["T:System.ArgumentNullException"] = new("ArgumentNullException", new[] { new TextStyle(0, 21, "e") }) };
            Assert.Equal(new[] {
                ("", "Joins the List with x, or null.\nMore."),
                ("x", "See String.Format and this."),
                ("Returns", "• A: first\n• B"),
                ("ArgumentNullException", "x is <null>.")
            }, DocumentationText.Read(xml, links).Select(Plain));
            DocumentationSection[] sections = DocumentationText.Read(xml, links).ToArray();
            Assert.Equal(new[] { ("x", AsmClasses.PARAMETER), ("null", AsmClasses.KEYWORD) }, Styles(sections[0].Text));
            Assert.Equal(new[] { ("x", AsmClasses.PARAMETER) }, Styles(sections[1].Title));
            Assert.Equal(new[] { ("ArgumentNullException", "e") }, Styles(sections[3].Title));
            Assert.Empty(DocumentationText.Read("<summary>broken", links));
            Assert.Empty(DocumentationText.Read(null, links));
            Assert.Equal("Uri", DocumentationText.ShortName("M:System.Uri.#ctor(System.String)"));
        }

        static (string, string) Plain(DocumentationSection section) => (section.Title.Text, section.Text.Text);

        static (string, string)[] Styles(StyledText text) => text.Styles.Select(x => (text.Text.Substring(x.Start, x.Length), x.Classes)).ToArray();

        [Fact]
        public void Tooltips_LookLikeTheTree() {
            string type = typeof(Sample).FullName!;
            disk.FileSystem.WriteAllText("/C/Apps/Sample.xml", $"""
                <doc><members><member name="M:{type}.Sum(System.Int32[])"><summary>
                <see cref="T:{type}"/> <see cref="F:{type}.counter"/> <see cref="M:{type}.#ctor"/> <see cref="P:{type}.Count"/> <see cref="M:{type}.Reset"/>
                <see cref="M:{type}.Gone(System.Int32)"/> <see cref="T:No.Such`1"/> <see cref="T:)[&lt;"/> <see cref="!:Odd"/> <see cref=""/>
                </summary></member></members></doc>
                """);
            DecompiledCode code = DecompileCode(typeof(Links));
            const string CLASS = "asmtree-class asmtree-public";
            CodeSymbol Symbol(MemberInfo member) => code.Symbols.Single(x => x.Token == member.MetadataToken && x.Path == DLL);

            CodeSymbol sum = Symbol(Method(nameof(Sample.Sum)));
            Assert.Equal((AsmItemKind.Method, AsmAccessibility.Public), (sum.Kind, sum.Accessibility));
            Assert.Equal(new[] {
                ("public", AsmClasses.KEYWORD), ("int", AsmClasses.KEYWORD), ("Sample", CLASS), ("Sum", "asmtree-method asmtree-public"),
                ("int", AsmClasses.KEYWORD), ("numbers", AsmClasses.PARAMETER)
            }, Styles(sum.Prototype));
            Assert.Equal(new[] { (typeof(Sample).Namespace, "asmtree-namespace asmtree-public") }, Styles(sum.Location)!);
            Assert.Equal(new[] { ("public", AsmClasses.KEYWORD), ("Sample", CLASS), ("Sample", CLASS) }, Styles(Symbol(typeof(Sample).GetConstructors().Single()).Prototype));
            Assert.Equal(new[] { ("Mode", "asmtree-enum asmtree-public"), ("First", "asmtree-enum-member asmtree-public") }, Styles(Symbol(typeof(Sample.Mode).GetField("First")!).Prototype));

            StyledText summary = DocumentationText.Read(sum.Documentation, code.Links).Single().Text;
            Assert.StartsWith("Sample Sample.counter Sample Sample.Count Sample.Reset Sample.Gone Such ", summary.Text);
            Assert.Equal(new[] {
                ("Sample", CLASS), ("Sample", CLASS), ("counter", "asmtree-field asmtree-private"), ("Sample", CLASS), ("Sample", CLASS), ("Count", "asmtree-property asmtree-public"),
                ("Sample", CLASS), ("Reset", "asmtree-method asmtree-public"), ("Sample", CLASS)
            }, Styles(summary));

            DecompiledCode zio = DecompileCode(typeof(Links).GetMethod(nameof(Links.Open))!);
            Assert.All(code.Symbols.Concat(zio.Symbols), x => Assert.NotEmpty(AsmIcons.Of(x.Kind, x.Accessibility)));
        }

        #region DecompilationDocument

        readonly List<string> questions = new();

        DecompilationDocument Document(Func<CancellationToken, Task<string>> decompile, bool answer = true) => new("id", "title", DecompilationLanguage.CSharp, async x => new DecompiledCode(await decompile(x), Array.Empty<CodeReference>(), Array.Empty<CodeSymbol>(), new Dictionary<string, StyledText>()), message => {
            questions.Add(message);
            return Task.FromResult(answer);
        });

        [Theory]
        [InlineData(150_000, true, false, DecompilationState.Completed)]
        [InlineData(150_001, true, true, DecompilationState.Completed)]
        [InlineData(150_001, false, true, DecompilationState.Canceled)]
        public async Task LargeCode_IsShownOnlyIfTheUserAgrees(int length, bool answer, bool asks, DecompilationState state) {
            DecompilationDocument document = Document(_ => Task.FromResult(new string('x', length)), answer);
            await document.RunAsync();
            Assert.Equal(state, document.State);
            Assert.Equal(state == DecompilationState.Completed, document.Text is not null);
            Assert.Equal(asks ? new[] { $"The decompiled code is very large ({length:N0} characters). It might slow down your system. Would you like to continue?" } : Array.Empty<string>(), questions);
        }

        [Fact]
        public async Task Cancelling_StopsTheWork_AndItsResultIsNotShown() {
            CancellationToken token = default;
            TaskCompletionSource<string> work = new();
            DecompilationDocument document = Document(x => {
                token = x;
                return work.Task;
            });
            Task run = document.RunAsync();
            Assert.Equal(DecompilationState.InProgress, document.State);

            document.Cancel();
            Assert.True(token.IsCancellationRequested);
            Assert.Equal(DecompilationState.Canceled, document.State);
            work.SetResult("too late");
            await run;
            Assert.Equal(DecompilationState.Canceled, document.State);
            Assert.Null(document.Text);
        }

        [Fact]
        public async Task AfterAFailure_ItCanBeTriedAgain() {
            int runs = 0;
            DecompilationDocument document = Document(_ => ++runs == 1 ? throw new IOException("oops") : Task.FromResult("code"));
            await document.RunAsync();
            Assert.Equal((DecompilationState.Failed, "oops"), (document.State, document.Error));
            await document.RunAsync();
            Assert.Equal((DecompilationState.Completed, "code"), (document.State, document.Text));
        }

        [Fact]
        public async Task AnotherDocumentInTheSameTab_CancelsTheOneBefore_AndLeavesTheTabOpen() {
            TaskCompletionSource<string> work = new();
            DecompilationDocument first = Document(_ => work.Task);
            DecompilationDocument second = Document(_ => Task.FromResult("second"));
            DecompilationTab tab = new(first);
            int replaced = 0;
            int canceled = 0;
            tab.Replaced += () => replaced++;
            tab.Canceled += () => canceled++;
            Task run = first.RunAsync();

            tab.Show(second);
            Assert.Equal(DecompilationState.Canceled, first.State);
            Assert.Equal((second, 1, 0), (tab.Document, replaced, canceled));
            await second.RunAsync();
            work.SetResult("first");
            await run;
            Assert.Null(first.Text);
            Assert.Equal("second", tab.Document.Text);

            DecompilationDocument third = Document(_ => Task.FromResult("third"));
            tab.Show(third);
            Assert.Equal(DecompilationState.Completed, second.State);
            third.Cancel();     // the user's Cancel goes back...
            Assert.Equal((second, 0), (tab.Document, canceled));
            Assert.False(tab.CanGoBack || tab.CanGoForward);
        }

        [Fact]
        public async Task CancellingTheFirstDocument_ClosesTheTab() {
            DecompilationTab tab = new(Document(_ => new TaskCompletionSource<string>().Task));
            int canceled = 0;
            tab.Canceled += () => canceled++;
            _ = tab.Document.RunAsync();
            await Task.Yield();
            tab.Document.Cancel();
            Assert.Equal(1, canceled);
        }

        [Fact]
        public async Task BackAndForward_ReturnToTheDocumentsAndLines() {
            async Task<DecompilationDocument> Completed(string text) {
                DecompilationDocument document = Document(_ => Task.FromResult(text));
                await document.RunAsync();
                return document;
            }
            DecompilationDocument a = await Completed("a");
            DecompilationDocument b = await Completed("b");
            DecompilationTab tab = new(a) { Line = 5 };
            int scrolled = 0;
            tab.LineRequested += () => scrolled++;

            tab.JumpTo(40);
            tab.Line = 42;
            tab.Show(b);
            Assert.Null(tab.RequestedLine);
            tab.Line = 7;

            tab.GoBack();
            Assert.Equal((a, 42), (tab.Document, tab.RequestedLine));
            tab.GoBack();
            Assert.Equal((a, 5, 2), (tab.Document, tab.RequestedLine, scrolled));
            Assert.False(tab.CanGoBack);
            tab.GoBack();       // does nothing
            tab.GoForward();
            tab.GoForward();
            Assert.Equal((b, 7), (tab.Document, tab.RequestedLine));
            Assert.False(tab.CanGoForward);

            tab.GoBack();
            tab.Show(await Completed("c"));
            Assert.False(tab.CanGoForward);     // a new way
        }

        [Fact]
        public async Task OpeningTheSameThingTwice_KeepsTheFirstTab() {
            TestDecompiler decompiler = new();
            (IReadOnlyList<DecompilerFile> files, IReadOnlyList<MissingAssembly> missing) = AsmFiles.Collect(disk.FileSystem, DLL, Array.Empty<UPath>());
            DecompilationRequest Create() => new(DLL, MetadataTokens.GetToken(EntityHandle.AssemblyDefinition), DecompilationLanguage.IL, settings.SaveToXml2().ToString(), files, missing);
            await decompiler.Service.OpenAsync(new DecompilationTarget { Id = "a", Name = "Sample.dll", Language = DecompilationLanguage.IL, CreateRequest = Create }, newTab: false);
            await decompiler.Service.OpenAsync(new DecompilationTarget { Id = "a", Name = "Sample.dll", Language = DecompilationLanguage.IL, CreateRequest = Create }, newTab: false);
            DecompilationDocument document = Assert.Single(decompiler.Documents);
            Assert.Equal("Sample.dll [IL]", document.Title);
            Assert.Contains(".assembly", document.Text);
        }

        #endregion
    }
}

namespace RuntimeSpy.ProjectSystem.Core.Tests.DecompilationSamples {
#pragma warning disable CS0067, CS0414 // never used: these are here to be decompiled
    public class Sample {
        public enum Mode {
            Second = 2,
            First = 1
        }

        public class Nested {
        }

        public int Sum(int[] numbers) {
            int runningTotal = value;
            foreach (int number in numbers) {
                runningTotal += number;
            }
            return runningTotal;
        }

        public static void Reset() => counter = LIMIT;

        public Sample() {
            Console.WriteLine(name);
        }

        int value;
        public int Count { get => value; set => this.value = value; }
        public event EventHandler? Changed;
        public static int Total => counter;
        static int counter;
        static readonly string name = Environment.MachineName;
        public const int LIMIT = 5;
    }

    public class Primitives {
        public string? Text;

        public bool Check(int value, object other) {
            Print(string.Concat(Text, "string int32"));
            return value > 0 && other is string;
        }

        static void Print(string text) => Console.WriteLine(text);
    }

    public class Links {
        internal struct Inner {
            public string Name;
        }

        internal Inner inner;

        public int Use() {
            Sample sample = new();
            sample.Count = sample.Sum(new int[Environment.ProcessorCount + Sample.LIMIT]);
            return Pick(sample.Count) == Sample.Mode.First ? 1 : 0;
        }

        static Sample.Mode Pick(int value) => value > 3 ? Sample.Mode.First : Sample.Mode.Second;
        public static bool Open(IFileSystem fileSystem) => fileSystem.FileExists("/C");
    }
#pragma warning restore CS0067, CS0414
}
