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
using RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis;
using RuntimeSpy.ProjectSystem.Core.Tests.AnalysisSamples;
using System.Reflection;
using System.Reflection.Metadata.Ecma335;
using Xunit;

namespace RuntimeSpy.ProjectSystem.Core.Tests {
    public class AnalyzerTests {
        const string APP = "/C/Apps/RuntimeSpy.ProjectSystem.Core.Tests.dll";
        const string LIB = "/C/Apps/RuntimeSpy.VirtualMachine.dll";
        const BindingFlags ALL = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        static readonly Analyzer analyzer = Create();

        static Analyzer Create() {
            AsmResolver files = new();
            // With the runtime, to which most names lead.
            foreach (Assembly assembly in new[] { typeof(AnalyzerTests).Assembly, typeof(VirtualMachine.VMDisk).Assembly, typeof(object).Assembly, Assembly.Load("System.Runtime") }) {
                files.Add("/C/Apps/" + Path.GetFileName(assembly.Location), File.ReadAllBytes(assembly.Location));
            }
            return new Analyzer(files);
        }

        static AnalysisResult Run(MemberInfo member, AnalysisKind kind) {
            string path = "/C/Apps/" + Path.GetFileName(member.Module.Assembly.Location);
            lock (analyzer) {
                return AnalysisResult.Deserialize(analyzer.Analyze(path, MetadataTokens.EntityHandle(member.MetadataToken), kind, new[] { APP }).Serialize());
            }
        }

        static string[] Find(MemberInfo member, AnalysisKind kind) {
            return Run(member, kind).Items.Select(x => x.TypeName is null ? x.Name : $"{x.TypeName}.{x.Name}").Order(StringComparer.Ordinal).ToArray();
        }

        static AnalysisKind KindsOf(MemberInfo member) => Assert.Single(Run(member, AnalysisKind.None).Items).Analyses;
        static MemberInfo Member<T>(string name) => typeof(T).GetMember(name, ALL).Single();
        static ConstructorInfo Constructor<T>() => typeof(T).GetConstructors(ALL).Single(x => !x.IsStatic);

        [Fact]
        public void TheCallersOfAMethod_AreThoseInTheSourceCode() {
            // In a lambda, a local function, an iterator, an async method, an accessor, and a delegate.
            Assert.Equal(new[] {
                "Callers.Async() : Task", "Callers.Direct() : void", "Callers.Iterator() : IEnumerable<int>", "Callers.Lambda(int) : Func<int>",
                "Callers.LocalFunction(int) : int", "Callers.MethodGroup() : Func<int>", "Callers.Property : int"
            }, Find(Member<Animal>(nameof(Animal.Feed)), AnalysisKind.UsedBy));
        }

        [Fact]
        public void GenericMethods_AreFoundWithAnyTypeArguments() {
            Assert.Equal(new[] { "GenericUser.Fill() : void" }, Find(Member<Box<int>>("Put"), AnalysisKind.UsedBy));
            Assert.Equal(new[] { "GenericUser.Fill() : void" }, Find(typeof(GenericUser).GetMethod(nameof(GenericUser.Make))!, AnalysisKind.UsedBy));
        }

        [Fact]
        public void Uses_IncludeWhatLambdasUse_ButNothingTheCompilerMade() {
            string[] uses = Find(Member<Callers>(nameof(Callers.Lambda)), AnalysisKind.Uses);
            Assert.Contains("Animal.Feed() : int", uses);
            Assert.DoesNotContain(uses, x => x.Contains("DisplayClass") || x.Contains("b__"));
            Assert.Contains("Animal.Feed() : int", Find(Member<Callers>(nameof(Callers.Async)), AnalysisKind.Uses));
            Assert.Contains("Animal.Name : string", Find(Member<Callers>(nameof(Callers.Rename)), AnalysisKind.Uses));
        }

        [Fact]
        public void Fields_AreReadAndAssigned() {
            FieldInfo field = (FieldInfo)Member<Animal>("meals");
            Assert.Equal(new[] { "Animal.Feed() : int", "Animal.Reset() : void" }, Find(field, AnalysisKind.ReadBy));
            Assert.Equal(new[] { "Animal.Animal()", "Animal.Feed() : int", "Animal.Reset() : void" }, Find(field, AnalysisKind.AssignedBy));
        }

        [Fact]
        public void Properties_AreReadAndAssigned() {
            Assert.Equal(new[] { "Callers.Rename(Animal) : void" }, Find(Member<Animal>(nameof(Animal.Name)), AnalysisKind.ReadBy));
            Assert.Equal(new[] { "Animal.Animal()", "Callers.Rename(Animal) : void" }, Find(Member<Animal>(nameof(Animal.Name)), AnalysisKind.AssignedBy));
            Assert.Equal(new[] { "Animal.Animal()" }, Find(Member<Animal>(nameof(Animal.Born)), AnalysisKind.AssignedBy));     // has no setter
        }

        [Fact]
        public void Events_AreUsedAndRaised() {
            Assert.Equal(new[] { "Callers.Listen(Animal) : void" }, Find(typeof(Animal).GetEvent(nameof(Animal.Fed))!, AnalysisKind.UsedBy));
            Assert.Equal(new[] { "Animal.Feed() : int" }, Find(typeof(Animal).GetEvent(nameof(Animal.Fed))!, AnalysisKind.RaisedBy));
        }

        [Fact]
        public void Inheritance_IsFollowedBothWays() {
            Assert.Equal(new[] { "Dog", "Puller" }, Find(typeof(Animal), AnalysisKind.DerivedTypes));
            Assert.Equal(new[] { "Puppy" }, Find(typeof(Dog), AnalysisKind.DerivedTypes));
            Assert.Equal(new[] { "Dog.Speak() : string", "Puppy.Speak() : string" }, Find(Member<Animal>(nameof(Animal.Speak)), AnalysisKind.OverriddenBy));
            Assert.Equal(new[] { "Animal.Speak() : string", "Dog.Speak() : string" }, Find(Member<Puppy>(nameof(Puppy.Speak)), AnalysisKind.Overrides));

            Assert.Equal(new[] { "Animal", "Robot" }, Find(typeof(ISpeaker), AnalysisKind.ImplementedBy));
            string[] speakers = Find(Member<ISpeaker>(nameof(ISpeaker.Speak)), AnalysisKind.ImplementedBy);
            Assert.Contains("Animal.Speak() : string", speakers);
            Assert.Contains(speakers, x => x.StartsWith("Robot.") && x.EndsWith("ISpeaker.Speak() : string"));      // explicit
            Assert.Contains(Find(Member<ISpeaker>(nameof(ISpeaker.Volume)), AnalysisKind.ImplementedBy), x => x == "Animal.Volume : int");
        }

        [Fact]
        public void Instantiations_AreNotTheCallsOfConstructors() {
            Assert.Equal(new[] { "Callers.Direct() : void" }, Find(typeof(Dog), AnalysisKind.InstantiatedBy));      // not Puppy
            Assert.Contains("Puppy.Puppy()", Find(Constructor<Dog>(), AnalysisKind.UsedBy));
            Assert.Equal(new[] { "Callers.Points() : void" }, Find(typeof(Point), AnalysisKind.InstantiatedBy));
            Assert.Equal(new[] { "GenericUser.Fill() : void" }, Find(typeof(Box<>), AnalysisKind.InstantiatedBy));
        }

        [Fact]
        public void ATypeIsUsed_WhereverItIsNamed() {
            string[] own = { "AnalyzerTests.ATypeIsUsed_WhereverItIsNamed() : void" };
            Assert.Equal(new[] {
                "TagUser", "TagUser.Array : Tag[]", "TagUser.Constrained<T>() : void", "TagUser.Event : EventHandler<Tag>", "TagUser.Field : List<Tag>",
                "TagUser.Local() : void", "TagUser.Parameter(Tag) : void", "TagUser.StaticCall() : void", "TagUser.TypeOf() : Type"
            }, Find(typeof(Tag), AnalysisKind.UsedBy).Except(own));
            Assert.Equal(new[] { "TagUser", "TagUser.TypeOf() : Type" }, Find(typeof(MarkAttribute), AnalysisKind.UsedBy).Except(own));
        }

        [Fact]
        public void OtherAssemblies_AreSearched_AndTheOnesTheyComeFrom() {
            Assert.Contains("AnalyzerTests.OtherAssemblies_AreSearched_AndTheOnesTheyComeFrom() : void",
                Find(typeof(VirtualMachine.VMDisk).GetProperty("QuotaBytes")!, AnalysisKind.ReadBy));
            _ = new VirtualMachine.VMDisk().QuotaBytes;
            AnalyzedItem[] items = Run(typeof(VirtualMachine.VMDisk), AnalysisKind.UsedBy).Items.ToArray();
            Assert.Equal(LIB, items[0].Path);
            Assert.Contains(items, x => x.Path == APP);

            // System.Runtime only says that Exception is in System.Private.CoreLib.
            Assert.Contains("Oops", Find(typeof(Exception), AnalysisKind.DerivedTypes));
        }

        [Fact]
        public void EachItem_SaysWhatCanBeFoundOut() {
            Assert.Equal(AnalysisKind.UsedBy | AnalysisKind.InstantiatedBy | AnalysisKind.DerivedTypes, KindsOf(typeof(Dog)));
            Assert.Equal(AnalysisKind.UsedBy | AnalysisKind.ImplementedBy, KindsOf(typeof(ISpeaker)));
            Assert.Equal(AnalysisKind.UsedBy | AnalysisKind.InstantiatedBy, KindsOf(typeof(Point)));
            Assert.Equal(AnalysisKind.UsedBy, KindsOf(typeof(Mood)));
            Assert.Equal(AnalysisKind.UsedBy, KindsOf(typeof(GenericUser)));      // static
            Assert.Equal(AnalysisKind.UsedBy | AnalysisKind.ImplementedBy, KindsOf(Member<ISpeaker>(nameof(ISpeaker.Speak))));
            Assert.Equal(AnalysisKind.UsedBy | AnalysisKind.Uses | AnalysisKind.Overrides | AnalysisKind.OverriddenBy, KindsOf(Member<Dog>(nameof(Dog.Speak))));
            Assert.Equal(AnalysisKind.UsedBy | AnalysisKind.Uses | AnalysisKind.Overrides, KindsOf(Member<Puppy>(nameof(Puppy.Speak))));
            Assert.Equal(AnalysisKind.ReadBy | AnalysisKind.AssignedBy, KindsOf(Member<Animal>("meals")));
            Assert.Equal(AnalysisKind.None, KindsOf(Member<Animal>(nameof(Animal.LEGS))));
            Assert.Equal(AnalysisKind.UsedBy | AnalysisKind.RaisedBy, KindsOf(typeof(Animal).GetEvent(nameof(Animal.Fed))!));

            AnalyzedItem item = Assert.Single(Run(Constructor<Animal>(), AnalysisKind.None).Items);
            Assert.Equal((AsmItemKind.Constructor, "Animal()", "Animal", "asmtree-class asmtree-public", typeof(Animal).MetadataToken, typeof(Animal).Namespace),
                (item.Kind, item.Name, item.TypeName, item.TypeClasses, item.OpenToken, item.Namespace));
        }

        [Fact]
        public void TooManyResults_AreCutOff() {
            // Everything uses strings.
            AnalysisResult result;
            lock (analyzer) {
                result = analyzer.Analyze(CORE, MetadataTokens.EntityHandle(typeof(string).MetadataToken), AnalysisKind.UsedBy, new[] { CORE });
            }
            Assert.True(result.IsTruncated);
            Assert.Equal(Analyzer.MAX_ITEMS, result.Items.Count);
        }

        static readonly string CORE = "/C/Apps/" + Path.GetFileName(typeof(object).Assembly.Location);

        [Fact]
        public void EverythingCanBeAnalyzed_WithoutAnError() {
            foreach (Type type in typeof(Animal).Assembly.GetTypes().Where(x => x.Namespace == typeof(Animal).Namespace)) {
                foreach (MemberInfo member in type.GetMembers(ALL).Append(type)) {
                    AnalysisKind kinds = KindsOf(member);
                    foreach (AnalysisKind kind in Enum.GetValues<AnalysisKind>().Where(x => x != 0 && kinds.HasFlag(x))) {
                        Run(member, kind);
                    }
                }
            }
        }
    }
}

namespace RuntimeSpy.ProjectSystem.Core.Tests.AnalysisSamples {
#pragma warning disable CS0067, CS0168, CS0169, CS0219, CS0649, CS1998, IDE0044, IDE0059 // these are here to be analyzed
    public interface ISpeaker {
        string Speak();
        int Volume { get; }
    }

    public class Animal : ISpeaker {
        public const int LEGS = 4;
        int meals = 1;

        public string Name { get; set; } = "";
        public int Born { get; } = 2026;
        public int Volume => 3;
        public event EventHandler? Fed;

        public int Feed() {
            Fed?.Invoke(this, EventArgs.Empty);
            return ++meals;
        }

        public void Reset() => Count(ref meals);
        static void Count(ref int value) => value = 0;
        public virtual string Speak() => "";
    }

    public class Dog : Animal {
        public override string Speak() => "Woof";
    }

    public class Puppy : Dog {
        public sealed override string Speak() => "Yip";
    }

    public class Puller : Animal {
    }

    public class Robot : ISpeaker {
        string ISpeaker.Speak() => "Beep";
        int ISpeaker.Volume => 11;
    }

    public struct Point {
        public int X;
        public Point(int x) => X = x;
    }

    public enum Mood {
        Fine
    }

    public class Oops : Exception {
    }

    public class Callers {
        readonly Animal animal = new Puller();

        public void Direct() => new Dog().Feed();
        public Func<int> Lambda(int more) => () => animal.Feed() + more;
        public Func<int> MethodGroup() => animal.Feed;
        public int Property => animal.Feed();

        public int LocalFunction(int more) {
            return Inner();
            int Inner() => animal.Feed() + more;
        }

        public IEnumerable<int> Iterator() {
            yield return animal.Feed();
        }

        public async Task Async() {
            await Task.Yield();
            animal.Feed();
        }

        public static void Rename(Animal animal) => animal.Name += "!";
        public static void Listen(Animal animal) => animal.Fed += (_, _) => { };

        public static void Points() {
            Point point = new(1);
            GC.KeepAlive(point);
        }
    }

    public class Box<T> {
        public void Put(T value) {
        }
    }

    public static class GenericUser {
        public static T Make<T>() => default!;

        public static void Fill() => new Box<string>().Put(Make<string>());
    }

    public class Tag {
        public static void Touch() {
        }

        public Tag Copy() => this;
    }

    public interface IHolder<T> {
    }

    [AttributeUsage(AttributeTargets.All)]
    public sealed class MarkAttribute : Attribute {
    }

    [Mark]
    public class TagUser : IHolder<Tag> {
        public List<Tag>? Field;
        public Tag[]? Array { get; set; }
        public event EventHandler<Tag>? Event;

        public void Parameter(Tag tag) {
        }

        public void Constrained<T>() where T : Tag {
        }

        public void Local() {
            Tag? tag = null;
            GC.KeepAlive(tag);
        }

        public void StaticCall() => Tag.Touch();

        [Mark]
        public Type TypeOf() => typeof(Tag);
        public void Unrelated() => GC.Collect();
    }
#pragma warning restore CS0067, CS0168, CS0169, CS0219, CS0649, CS1998, IDE0044, IDE0059
}
