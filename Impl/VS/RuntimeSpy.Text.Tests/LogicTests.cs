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

using Microsoft.VisualStudio.Language.StandardClassification;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Text.Differencing;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Text.Projection;
using Microsoft.VisualStudio.Text.Tagging;
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Classification;
using RuntimeSpy.Text.Composition;
using RuntimeSpy.Text.DifferenceBuffers;
using RuntimeSpy.Text.Differencing;
using RuntimeSpy.Text.Documents;
using RuntimeSpy.Text.Navigation;
using RuntimeSpy.Text.Options;
using RuntimeSpy.Text.Search;
using RuntimeSpy.Text.Tagging;
using RuntimeSpy.Text.Undo;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Zio.FileSystems;

namespace RuntimeSpy.Text.Tests {
    public class LogicTests {
        readonly TestServices services = new();
        readonly ClassificationTypeRegistryService classifications = new();

        [Fact]
        public void PredefinedClassificationTypesDeriveAsInVisualStudio() {
            IClassificationType text = classifications.GetClassificationType(PredefinedClassificationTypeNames.String)!;
            Assert.True(text.IsOfType(PredefinedClassificationTypeNames.Literal));
            Assert.True(text.IsOfType("FORMAL LANGUAGE"));
            Assert.False(text.IsOfType(PredefinedClassificationTypeNames.Keyword));
            Assert.Null(classifications.GetClassificationType("no such type"));

            IClassificationType mine = classifications.CreateClassificationType("mine", new[] { text });
            Assert.True(mine.IsOfType(PredefinedClassificationTypeNames.String));
            Assert.Throws<InvalidOperationException>(() => classifications.CreateClassificationType("MINE", Array.Empty<IClassificationType>()));

            IClassificationType keyword = classifications.GetClassificationType(PredefinedClassificationTypeNames.Keyword)!;
            IClassificationType both = classifications.CreateTransientClassificationType(keyword, text);
            Assert.Same(both, classifications.CreateTransientClassificationType(text, keyword));
            Assert.True(both.IsOfType(PredefinedClassificationTypeNames.Keyword) && both.IsOfType(PredefinedClassificationTypeNames.String));
            Assert.Throws<InvalidOperationException>(() => classifications.CreateTransientClassificationType());

            Assert.Same(keyword, new StandardClassificationService(classifications).Keyword);
        }

        [Fact]
        public void DefinitionsMayNameBasesInAnyOrder() {
            ClassificationTypeRegistryService registry = new(new[] {
                Definition("child", "parent"),
                Definition("parent", PredefinedClassificationTypeNames.Comment),
            });
            Assert.True(registry.GetClassificationType("child")!.IsOfType(PredefinedClassificationTypeNames.Comment));
        }

        [Fact]
        public void ClassifierAggregatorCombinesOverlappingClassifications() {
            ClassifierAggregatorService aggregator = Classifiers(new CommentTaggerProvider(classifications, new Span(0, 4)));
            ITextBuffer buffer = services.CreateBuffer("if x else y");
            IList<ClassificationSpan> spans = aggregator.GetClassifier(buffer).GetClassificationSpans(new SnapshotSpan(buffer.CurrentSnapshot, 0, buffer.CurrentSnapshot.Length));
            Assert.Equal(new[] { new Span(0, 2), new Span(2, 2), new Span(5, 4) }, spans.Select(s => s.Span.Span));
            Assert.True(spans[0].ClassificationType.IsOfType(PredefinedClassificationTypeNames.Keyword));
            Assert.True(spans[0].ClassificationType.IsOfType(PredefinedClassificationTypeNames.Comment));
            Assert.Equal(PredefinedClassificationTypeNames.Comment, spans[1].ClassificationType.Classification);
            Assert.Equal(PredefinedClassificationTypeNames.Keyword, spans[2].ClassificationType.Classification);
            Assert.Same(aggregator.GetClassifier(buffer), aggregator.GetClassifier(buffer));
            Assert.Empty(services.Errors);
        }

        [Fact]
        public void ClassificationsMapThroughProjectionBuffers() {
            ClassifierAggregatorService aggregator = Classifiers();
            ITextBuffer source = services.CreateBuffer("if a\nelse b");
            IElisionBuffer elision = services.ProjectionFactory.CreateElisionBuffer(
                null, new NormalizedSnapshotSpanCollection(new SnapshotSpan(source.CurrentSnapshot, 0, source.CurrentSnapshot.Length)), ElisionBufferOptions.None);
            elision.ElideSpans(new NormalizedSpanCollection(new Span(0, 5)));
            Assert.Equal("else b", elision.CurrentSnapshot.GetText());
            IClassifier classifier = aggregator.GetClassifier(elision);
            ClassificationSpan span = Assert.Single(classifier.GetClassificationSpans(new SnapshotSpan(elision.CurrentSnapshot, 0, elision.CurrentSnapshot.Length)));
            Assert.Equal(new Span(0, 4), span.Span.Span);
            Assert.Same(elision.CurrentSnapshot, span.Span.Snapshot);

            List<SnapshotSpan> changed = new();
            classifier.ClassificationChanged += (s, e) => changed.Add(e.ChangeSpan);
            source.Insert(source.CurrentSnapshot.Length, " if");
            Assert.Equal(2, classifier.GetClassificationSpans(new SnapshotSpan(elision.CurrentSnapshot, 0, elision.CurrentSnapshot.Length)).Count);
        }

        [Fact]
        public void TagAggregatorsFollowTaggersAndTheGraph() {
            ManualTaggerProvider provider = new();
            BufferTagAggregatorFactoryService factory = new(new[] { ProviderMetadata.Import<ITaggerProvider>(provider) }, services.GraphFactory, services.ErrorHandler);
            ITextBuffer a = services.CreateBuffer("aaaa");
            ITextBuffer b = services.CreateBuffer("bbbb");
            IProjectionBuffer projection = services.ProjectionFactory.CreateProjectionBuffer(
                null, new List<object> { a.CurrentSnapshot.CreateTrackingSpan(0, 4, SpanTrackingMode.EdgeInclusive) }, ProjectionBufferOptions.None);
            using ITagAggregator<TextMarkerTag> aggregator = factory.CreateTagAggregator<TextMarkerTag>(projection);
            Assert.Single(provider.Created);

            List<IMappingSpan> changes = new();
            aggregator.TagsChanged += (s, e) => changes.Add(e.Span);
            ManualTagger tagger = provider.Created[0];
            tagger.Tags.Add(new TagSpan<TextMarkerTag>(new SnapshotSpan(a.CurrentSnapshot, 1, 2), new TextMarkerTag("marker")));
            tagger.RaiseChanged(new SnapshotSpan(a.CurrentSnapshot, 1, 2));
            IMappingTagSpan<TextMarkerTag> tag = Assert.Single(aggregator.GetTags(new SnapshotSpan(projection.CurrentSnapshot, 0, 4)));
            Assert.Equal(new Span(1, 2), Assert.Single(tag.Span.GetSpans(projection)).Span);
            Assert.Single(changes);

            projection.InsertSpan(1, b.CurrentSnapshot.CreateTrackingSpan(0, 4, SpanTrackingMode.EdgeInclusive));
            Assert.Equal(2, provider.Created.Count);
            aggregator.Dispose();
            Assert.All(provider.Created, t => Assert.True(t.Disposed));
            Assert.Empty(services.Errors);
        }

        [Fact]
        public void EditorOptionsInheritFromTheirParent() {
            EditorOptionsFactoryService factory = new();
            IEditorOptions global = factory.GlobalOptions;
            ITextBuffer buffer = services.CreateBuffer("x");
            IEditorOptions local = factory.GetOptions(buffer);
            Assert.Same(local, factory.GetOptions(buffer));
            Assert.Equal(4, local.GetOptionValue(DefaultOptions.TabSizeOptionId));
            int changed = 0;
            local.OptionChanged += (s, e) => changed++;

            global.SetOptionValue(DefaultOptions.TabSizeOptionId, 8);
            Assert.Equal(8, local.GetOptionValue(DefaultOptions.TabSizeOptionId));
            Assert.Equal(1, changed);

            local.SetOptionValue(DefaultOptions.TabSizeOptionId, 2);
            global.SetOptionValue(DefaultOptions.TabSizeOptionId, 3);
            Assert.Equal(2, local.GetOptionValue(DefaultOptions.TabSizeOptionId));
            Assert.Equal(2, changed);
            Assert.True(local.IsOptionDefined(DefaultOptions.TabSizeOptionId, true));

            Assert.True(local.ClearOptionValue(DefaultOptions.TabSizeOptionId));
            Assert.Equal(3, local.GetOptionValue(DefaultOptions.TabSizeOptionId));
            Assert.Equal(3, changed);

            Assert.Throws<ArgumentException>(() => local.SetOptionValue(DefaultOptions.TabSizeOptionId.Name, "wide"));
            Assert.Throws<ArgumentException>(() => local.GetOptionValue("No/Such/Option"));
            Assert.True(global.IsOptionDefined(DifferenceBufferOptions.IgnoreCaseId, false));

            IndentationManagerService indentation = new(factory);
            local.SetOptionValue(DefaultOptions.ConvertTabsToSpacesOptionId, false);
            indentation.GetIndentation(buffer, false, out bool spaces, out int tabSize, out _);
            Assert.False(spaces);
            Assert.Equal(3, tabSize);
        }

        [Fact]
        public void UndoAndRedoRestoreTextAndReiteratedVersions() {
            TextBufferUndoManagerProvider provider = new(new TextUndoHistoryRegistry());
            ITextBuffer buffer = services.CreateBuffer("abc");
            ITextUndoHistory history = provider.GetTextBufferUndoManager(buffer).TextBufferUndoHistory;
            buffer.Insert(3, "d");
            buffer.Insert(4, "e");
            Assert.Equal(2, history.UndoStack.Count());

            history.Undo(2);
            Assert.Equal("abc", buffer.CurrentSnapshot.GetText());
            Assert.Equal(0, buffer.CurrentSnapshot.Version.ReiteratedVersionNumber);
            Assert.True(history.CanRedo);
            history.Redo(1);
            Assert.Equal("abcd", buffer.CurrentSnapshot.GetText());

            buffer.Insert(0, "!");
            Assert.False(history.CanRedo);
            Assert.Throws<ArgumentOutOfRangeException>(() => history.Redo(1));
        }

        [Fact]
        public void TransactionsGroupCancelAndMerge() {
            TextBufferUndoManagerProvider provider = new(new TextUndoHistoryRegistry());
            ITextBuffer buffer = services.CreateBuffer("abc");
            ITextUndoHistory history = provider.GetTextBufferUndoManager(buffer).TextBufferUndoHistory;

            using (ITextUndoTransaction group = history.CreateTransaction("group")) {
                buffer.Insert(0, "1");
                using (ITextUndoTransaction nested = history.CreateTransaction("nested")) {
                    buffer.Insert(0, "2");
                    nested.Complete();
                }
                group.Complete();
            }
            Assert.Equal("group", history.UndoDescription);
            history.Undo(1);
            Assert.Equal("abc", buffer.CurrentSnapshot.GetText());

            using (ITextUndoTransaction canceled = history.CreateTransaction("canceled")) {
                buffer.Insert(0, "x");
                canceled.Cancel();
            }
            Assert.Equal("abc", buffer.CurrentSnapshot.GetText());
            Assert.Empty(history.UndoStack);

            MergeAll policy = new();
            for (int i = 0; i < 3; i++) {
                using ITextUndoTransaction typing = history.CreateTransaction("typing");
                typing.MergePolicy = policy;
                buffer.Insert(buffer.CurrentSnapshot.Length, i.ToString(System.Globalization.CultureInfo.InvariantCulture));
                typing.Complete();
            }
            Assert.Single(history.UndoStack);
            history.Undo(1);
            Assert.Equal("abc", buffer.CurrentSnapshot.GetText());
        }

        [Fact]
        public void PlainTextNavigatorFindsWordsLinesAndSiblings() {
            ITextBuffer buffer = services.CreateBuffer("hello, world\nsecond line");
            ITextSnapshot s = buffer.CurrentSnapshot;
            PlainTextStructureNavigator navigator = new(buffer.ContentType);
            TextExtent hello = navigator.GetExtentOfWord(new SnapshotPoint(s, 2));
            Assert.Equal("hello", hello.Span.GetText());
            Assert.True(hello.IsSignificant);
            Assert.Equal(",", navigator.GetExtentOfWord(new SnapshotPoint(s, 5)).Span.GetText());
            Assert.False(navigator.GetExtentOfWord(new SnapshotPoint(s, 6)).IsSignificant);

            SnapshotSpan line = navigator.GetSpanOfEnclosing(hello.Span);
            Assert.Equal("hello, world", line.GetText());
            Assert.Equal(s.Length, navigator.GetSpanOfEnclosing(line).Length);
            Assert.Equal("hello", navigator.GetSpanOfEnclosing(new SnapshotSpan(s, 2, 0)).GetText());
            Assert.Equal(",", navigator.GetSpanOfNextSibling(hello.Span).GetText());
            Assert.Equal(",", navigator.GetSpanOfPreviousSibling(new SnapshotSpan(s, 7, 5)).GetText());
            Assert.Equal("second line", navigator.GetSpanOfNextSibling(line).GetText());
            Assert.Equal("hello", navigator.GetSpanOfFirstChild(line).GetText());
            Assert.Equal("hello, world", navigator.GetSpanOfFirstChild(new SnapshotSpan(s, 0, s.Length)).GetText());
        }

        [Fact]
        public void NavigatorSelectorPicksTheClosestContentType() {
            CustomNavigatorProvider custom = new();
            TextStructureNavigatorSelectorService selector = new(new[] { ProviderMetadata.Import<ITextStructureNavigatorProvider>(custom) });
            ITextBuffer plain = services.CreateBuffer("x");
            ITextStructureNavigator navigator = selector.GetTextStructureNavigator(plain);
            Assert.IsType<CustomNavigator>(navigator);
            Assert.Same(navigator, selector.GetTextStructureNavigator(plain));
            plain.ChangeContentType(services.BufferFactory.InertContentType, null);
            Assert.IsType<PlainTextStructureNavigator>(selector.GetTextStructureNavigator(plain));
        }

        [Fact]
        public void TextSearchFindsWithOptions() {
            TextSearchService search = new();
            ITextSnapshot s = services.CreateBuffer("Foo foo food FOO\nbar foo").CurrentSnapshot;
            SnapshotSpan all = new(s, 0, s.Length);
            Assert.Equal(5, search.FindAll(all, "foo", FindOptions.None).Count());
            Assert.Equal(3, search.FindAll(all, "foo", FindOptions.MatchCase).Count());
            Assert.Equal(new[] { 0, 4, 13, 21 }, search.FindAll(all, "foo", FindOptions.WholeWord).Select(m => m.Start.Position));
            Assert.Equal(8, search.FindAll(all, "f(o+)d", FindOptions.UseRegularExpressions).Single().Start.Position);
            Assert.Equal(8, search.Find(new SnapshotPoint(s, 5), "foo", FindOptions.None)!.Value.Start.Position);
            Assert.Equal(8, search.Find(new SnapshotPoint(s, 12), "foo", FindOptions.SearchReverse)!.Value.Start.Position);
            Assert.Null(search.Find(new SnapshotPoint(s, 22), "foo", FindOptions.None));
            Assert.Equal(0, search.Find(new SnapshotPoint(s, 22), "foo", FindOptions.Wrap)!.Value.Start.Position);
            Assert.Throws<ArgumentException>(() => search.Find(new SnapshotPoint(s, 0), "(", FindOptions.UseRegularExpressions));

            ITextSnapshot mail = services.CreateBuffer("me@home").CurrentSnapshot;
            search.FindForReplace(new SnapshotPoint(mail, 0), @"(\w+)@(\w+)", "$2 at $1", FindOptions.UseRegularExpressions, out string expanded);
            Assert.Equal("home at me", expanded);
            Tuple<SnapshotSpan, string>[] replaced = search.FindAllForReplace(all, "foo", "bar", FindOptions.PreserveCase).ToArray();
            Assert.Equal(new[] { "Bar", "bar", "bar", "BAR", "bar" }, replaced.Select(r => r.Item2));

            FindData data = new("foo", s, FindOptions.MatchCase, null);
            Assert.Equal(3, search.FindAll(data).Count);
            Assert.Equal(4, search.FindNext(1, false, data)!.Value.Start.Position);
        }

        [Fact]
        public void FindersSearchOneSnapshot() {
            IFinder finder = new FindService().CreateFinderFactory("cat", "dog", FindOptions.None).Create(services.CreateBuffer("cat, Cat").CurrentSnapshot);
            Assert.Equal(2, finder.FindAll().Count());
            Assert.True(finder.TryFind(1, out Span next));
            Assert.Equal(new Span(5, 3), next);
            Assert.True(finder.TryFindForReplace(out Span first, out string? replacement));
            Assert.Equal(new Span(0, 3), first);
            Assert.Equal("dog", replacement);
            Assert.Equal(2, finder.FindForReplaceAll().Count());
            Assert.Throws<ArgumentException>(() => new FindService().CreateFinderFactory("[", FindOptions.UseRegularExpressions));
        }

        [Fact]
        public void SearchNavigatorStepsAndReplaces() {
            ITextBuffer buffer = services.CreateBuffer("a cat, a cat");
            ITextSearchNavigator3 navigator = new TextSearchNavigatorFactoryService().CreateSearchNavigator(buffer);
            navigator.SearchTerm = "cat";
            Assert.True(navigator.Find());
            Assert.Equal(new Span(2, 3), navigator.CurrentResult!.Value.Span);
            Assert.True(navigator.Find());
            Assert.Equal(new Span(9, 3), navigator.CurrentResult!.Value.Span);
            Assert.False(navigator.Find());

            navigator.ClearCurrentResult();
            navigator.ReplaceTerm = "dog";
            int replacements = 0;
            while (navigator.Replace()) {
                replacements++;
            }
            Assert.Equal(2, replacements);
            Assert.Equal("a dog, a dog", buffer.CurrentSnapshot.GetText());
        }

        [Fact]
        public void DifferenceBufferComparesAndShowsInline() {
            DifferenceBufferFactoryService factory = Differences();
            ITextBuffer left = services.CreateBuffer("a\nb\nc\n");
            ITextBuffer right = services.CreateBuffer("a\nB\nc\nd\n");
            IDifferenceBuffer diff = factory.CreateDifferenceBuffer(left, right);
            ISnapshotDifference current = diff.CurrentSnapshotDifference!;
            Assert.Equal(2, current.LineDifferences.Differences.Count);
            Assert.Equal("a\nb\nB\nc\nd\n", diff.InlineBuffer.CurrentSnapshot.GetText());
            Assert.Equal(new[] { new Span(2, 1) }, current.DifferenceSpans.RemovedWordSpans.Select(t => t.GetSpan(current.LeftBufferSnapshot).Span));
            Assert.True(diff.LeftBuffer.IsReadOnly(0));
            Assert.Same(diff, factory.TryGetDifferenceBuffer(diff.InlineBuffer));

            ITextSnapshot leftSnapshot = current.LeftBufferSnapshot;
            Assert.Equal(4, current.MapToSnapshot(new SnapshotPoint(leftSnapshot, 4), current.RightBufferSnapshot, DifferenceMappingMode.LineColumn).Position);
            Assert.Equal(4, current.MapToInlineSnapshot(new SnapshotPoint(current.RightBufferSnapshot, 2)).Position);
            Assert.Equal(2, current.MapToInlineSnapshot(new SnapshotPoint(leftSnapshot, 2)).Position);
            SnapshotPoint source = current.MapToSourceSnapshot(new SnapshotPoint(current.InlineBufferSnapshot, 4));
            Assert.Same(current.RightBufferSnapshot, source.Snapshot);
            Assert.Equal(2, source.Position);
            Assert.Equal(1, current.FindMatchOrDifference(new SnapshotPoint(current.RightBufferSnapshot, 4), out Match? match, out Difference? difference));
            Assert.NotNull(match);
            Assert.Null(difference);

            right.Insert(0, "z\n");
            Assert.Equal(3, diff.CurrentSnapshotDifference!.LineDifferences.Differences.Count);
            Assert.Equal("z\na\nb\nB\nc\nd\n", diff.InlineBuffer.CurrentSnapshot.GetText());

            diff.AddIgnoreDifferencePredicate((d, l, r) => d.Left.Length == 0);
            Assert.Single(diff.CurrentSnapshotDifference!.LineDifferences.Differences);
            Assert.Equal("z\na\nb\nB\nc\nd\n", diff.InlineBuffer.CurrentSnapshot.GetText());
        }

        [Fact]
        public void DifferenceBufferEditsThroughTheInlineBufferAndHonorsOptions() {
            DifferenceBufferFactoryService factory = Differences();
            ITextBuffer left = services.CreateBuffer("a\nb\n");
            ITextBuffer right = services.CreateBuffer("a\nB\n");
            IDifferenceBuffer diff = factory.CreateDifferenceBuffer(left, right);
            Assert.Equal("a\nb\nB\n", diff.InlineBuffer.CurrentSnapshot.GetText());
            ITrackingPoint start = diff.InlineBuffer.CurrentSnapshot.CreateTrackingPoint(0, PointTrackingMode.Negative);

            diff.InlineBuffer.Insert(4, "X");
            Assert.Equal("a\nXB\n", right.CurrentSnapshot.GetText());
            Assert.Equal("a\nb\nXB\n", diff.InlineBuffer.CurrentSnapshot.GetText());
            Assert.Equal(0, start.GetPosition(diff.InlineBuffer.CurrentSnapshot));

            diff.Options.SetOptionValue(DifferenceBufferOptions.IgnoreCaseId, true);
            Assert.Single(diff.CurrentSnapshotDifference!.LineDifferences.Differences);
            right.Replace(new Span(2, 2), "b");
            Assert.Empty(diff.CurrentSnapshotDifference!.LineDifferences.Differences);
            Assert.Equal("a\nb\n", diff.InlineBuffer.CurrentSnapshot.GetText());
            Assert.Empty(services.Errors);
        }

        [Fact]
        public async Task EverythingComposesWithMef() {
            TextEditorComposition composition = await TextEditorComposition.CreateAsync(new[] { typeof(LogicTests).Assembly });
            Assert.True(composition.Errors.Count == 0, string.Join(Environment.NewLine, composition.Errors));
            ITextBufferFactoryService buffers = composition.GetService<ITextBufferFactoryService>();
            ITextBuffer buffer = buffers.CreateTextBuffer("if x", buffers.PlaintextContentType);
            IClassifier classifier = composition.GetService<IClassifierAggregatorService>().GetClassifier(buffer);
            Assert.Single(classifier.GetClassificationSpans(new SnapshotSpan(buffer.CurrentSnapshot, 0, 4)));
            IClassificationType defined = composition.GetService<IClassificationTypeRegistryService>().GetClassificationType("test keyword")!;
            Assert.True(defined.IsOfType(PredefinedClassificationTypeNames.Keyword));
            Assert.NotNull(composition.GetService<ITextDocumentFactoryService>());
            Assert.NotNull(composition.GetService<IDifferenceBufferFactoryService>());
            Assert.NotNull(composition.GetService<ITextUndoHistoryRegistry>());
            Assert.Equal(4, composition.GetService<IEditorOptionsFactoryService>().GlobalOptions.GetOptionValue(DefaultOptions.TabSizeOptionId));
        }

        ClassifierAggregatorService Classifiers(params ITaggerProvider[] extraTaggers) {
            ClassifierTaggerProvider classifierTaggers = new(new[] { ProviderMetadata.Import<IClassifierProvider>(new KeywordClassifierProvider(classifications)) }, services.ErrorHandler);
            List<Lazy<ITaggerProvider, IProviderMetadata>> taggers = new() { ProviderMetadata.Import<ITaggerProvider>(classifierTaggers) };
            taggers.AddRange(extraTaggers.Select(t => ProviderMetadata.Import(t)));
            BufferTagAggregatorFactoryService tags = new(taggers, services.GraphFactory, services.ErrorHandler);
            return new ClassifierAggregatorService(tags, classifications);
        }

        DifferenceBufferFactoryService Differences() {
            return new DifferenceBufferFactoryService(services.ProjectionFactory, new TextDifferencingSelectorService(), new EditorOptionsFactoryService(), services.BufferFactory);
        }

        static Lazy<ClassificationTypeDefinition, IProviderMetadata> Definition(string name, string baseName) {
            return new Lazy<ClassificationTypeDefinition, IProviderMetadata>(() => new ClassificationTypeDefinition(), new ProviderMetadata { Name = name, BaseDefinition = new[] { baseName } });
        }

        sealed class MergeAll : IMergeTextUndoTransactionPolicy {
            public bool TestCompatiblePolicy(IMergeTextUndoTransactionPolicy other) => other is MergeAll;

            public bool CanMerge(ITextUndoTransaction newerTransaction, ITextUndoTransaction olderTransaction) => true;

            public void PerformTransactionMerge(ITextUndoTransaction existingTransaction, ITextUndoTransaction newTransaction) {
                foreach (ITextUndoPrimitive primitive in newTransaction.UndoPrimitives) {
                    existingTransaction.UndoPrimitives.Add(primitive);
                }
            }
        }
    }

    /// <summary>
    /// Classifies the words "if" and "else" as keywords. Exported, so that the composition test finds it.
    /// </summary>
    [Export(typeof(IClassifierProvider))]
    [ContentType("text")]
    public sealed class KeywordClassifierProvider : IClassifierProvider {
        readonly IClassificationTypeRegistryService registry;

        [ImportingConstructor]
        public KeywordClassifierProvider(IClassificationTypeRegistryService registry) {
            this.registry = registry;
        }

        public IClassifier GetClassifier(ITextBuffer textBuffer) => textBuffer.Properties.GetOrCreateSingletonProperty(() => new KeywordClassifier(registry));

        sealed class KeywordClassifier : IClassifier {
            readonly IClassificationType keyword;

            public KeywordClassifier(IClassificationTypeRegistryService registry) {
                keyword = registry.GetClassificationType(PredefinedClassificationTypeNames.Keyword)!;
            }

            public event EventHandler<ClassificationChangedEventArgs>? ClassificationChanged;

            public IList<ClassificationSpan> GetClassificationSpans(SnapshotSpan span) {
                List<ClassificationSpan> result = new();
                foreach (SnapshotSpan match in new TextSearchService().FindAll(span, "if|else", FindOptions.UseRegularExpressions | FindOptions.WholeWord | FindOptions.MatchCase)) {
                    result.Add(new ClassificationSpan(match, keyword));
                }
                return result;
            }

            /// <summary>
            /// Tells listeners that a span must be classified again; unused by these tests.
            /// </summary>
            public void Invalidate(SnapshotSpan span) => ClassificationChanged?.Invoke(this, new ClassificationChangedEventArgs(span));
        }
    }

    /// <summary>
    /// Defines a classification type with MEF, as extensions do. Not a static class: MEF does not look at those.
    /// </summary>
    public sealed class TestClassificationTypes {
        [Export(typeof(ClassificationTypeDefinition))]
        [Name("test keyword")]
        [BaseDefinition(PredefinedClassificationTypeNames.Keyword)]
        internal static ClassificationTypeDefinition? TestKeyword = null;
    }

    /// <summary>
    /// Exports the options of the document factory, as the host does.
    /// </summary>
    public sealed class TestHostParts {
        [Export(typeof(TextDocumentFactoryOptions))]
        public TextDocumentFactoryOptions DocumentOptions { get; } = new(new MemoryFileSystem());
    }

    [ContentType("text")]
    [TagType(typeof(ClassificationTag))]
    sealed class CommentTaggerProvider : ITaggerProvider {
        readonly IClassificationType comment;
        readonly Span span;

        public CommentTaggerProvider(IClassificationTypeRegistryService registry, Span span) {
            comment = registry.GetClassificationType(PredefinedClassificationTypeNames.Comment)!;
            this.span = span;
        }

        public ITagger<T> CreateTagger<T>(ITextBuffer buffer) where T : ITag {
            SimpleTagger<ClassificationTag> tagger = new(buffer);
            tagger.CreateTagSpan(buffer.CurrentSnapshot.CreateTrackingSpan(span, SpanTrackingMode.EdgeExclusive), new ClassificationTag(comment));
            return (ITagger<T>)(object)tagger;
        }
    }

    [ContentType("text")]
    [TagType(typeof(TextMarkerTag))]
    sealed class ManualTaggerProvider : ITaggerProvider {
        public List<ManualTagger> Created { get; } = new();

        public ITagger<T> CreateTagger<T>(ITextBuffer buffer) where T : ITag {
            ManualTagger tagger = new();
            Created.Add(tagger);
            return (ITagger<T>)(object)tagger;
        }
    }

    sealed class ManualTagger : ITagger<TextMarkerTag>, IDisposable {
        public event EventHandler<SnapshotSpanEventArgs>? TagsChanged;

        public List<ITagSpan<TextMarkerTag>> Tags { get; } = new();

        public bool Disposed { get; private set; }

        public IEnumerable<ITagSpan<TextMarkerTag>> GetTags(NormalizedSnapshotSpanCollection spans) => Tags.Where(t => spans.IntersectsWith(new NormalizedSnapshotSpanCollection(t.Span)));

        public void RaiseChanged(SnapshotSpan span) => TagsChanged?.Invoke(this, new SnapshotSpanEventArgs(span));

        public void Dispose() => Disposed = true;
    }

    [ContentType("plaintext")]
    sealed class CustomNavigatorProvider : ITextStructureNavigatorProvider {
        public ITextStructureNavigator CreateTextStructureNavigator(ITextBuffer textBuffer) => new CustomNavigator(textBuffer.ContentType);
    }

    sealed class CustomNavigator : ITextStructureNavigator {
        readonly PlainTextStructureNavigator inner;

        public CustomNavigator(IContentType contentType) {
            inner = new PlainTextStructureNavigator(contentType);
            ContentType = contentType;
        }

        public IContentType ContentType { get; }

        public TextExtent GetExtentOfWord(SnapshotPoint currentPosition) => inner.GetExtentOfWord(currentPosition);

        public SnapshotSpan GetSpanOfEnclosing(SnapshotSpan activeSpan) => inner.GetSpanOfEnclosing(activeSpan);

        public SnapshotSpan GetSpanOfFirstChild(SnapshotSpan activeSpan) => inner.GetSpanOfFirstChild(activeSpan);

        public SnapshotSpan GetSpanOfNextSibling(SnapshotSpan activeSpan) => inner.GetSpanOfNextSibling(activeSpan);

        public SnapshotSpan GetSpanOfPreviousSibling(SnapshotSpan activeSpan) => inner.GetSpanOfPreviousSibling(activeSpan);
    }
}
