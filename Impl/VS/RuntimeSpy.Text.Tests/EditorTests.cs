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

using Microsoft.VisualStudio.Commanding;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Editor.Commanding;
using Microsoft.VisualStudio.Text.Editor.Commanding.Commands;
using Microsoft.VisualStudio.Text.Formatting;
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Text.Outlining;
using Microsoft.VisualStudio.Text.Tagging;
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Commanding;
using RuntimeSpy.Text.Composition;
using RuntimeSpy.Text.Editor;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace RuntimeSpy.Text.Tests {
    /// <summary>
    /// Tests the text view core with a view that has no user interface.
    /// </summary>
    public class EditorTests {
        static readonly Microsoft.VisualStudio.Threading.AsyncLazy<TextEditorComposition> SharedComposition = new(() => TextEditorComposition.CreateAsync(new[] { typeof(EditorTests).Assembly }), null);

        [Fact]
        public async Task TypingMergesIntoOneUndoUnitAndUndoPutsTheCaretBack() {
            Fixture f = await Fixture.CreateAsync("xyz");
            f.View.Caret.MoveTo(new SnapshotPoint(f.View.TextSnapshot, 1));
            f.Operations.InsertText("a");
            f.Operations.InsertText("b");
            Assert.Equal("xabyz", f.Text);
            Assert.Equal(3, f.Caret);
            f.History.Undo(1);
            Assert.Equal("xyz", f.Text);
            Assert.Equal(1, f.Caret);
            f.History.Redo(1);
            Assert.Equal("xabyz", f.Text);
            Assert.Equal(3, f.Caret);
        }

        [Fact]
        public async Task TypingAtSeveralCaretsEditsAtEach() {
            Fixture f = await Fixture.CreateAsync("one\ntwo");
            ITextSnapshot s = f.View.TextSnapshot;
            f.View.MultiSelectionBroker.SetSelectionRange(new[] { new Selection(new SnapshotPoint(s, 4)) }, new Selection(new SnapshotPoint(s, 0)));
            f.Operations.InsertText("x");
            Assert.Equal("xone\nxtwo", f.Text);
            Assert.Equal(new[] { 1, 6 }, f.View.MultiSelectionBroker.AllSelections.Select(x => x.InsertionPoint.Position.Position).ToArray());
            Assert.Equal(1, f.Caret);
        }

        [Fact]
        public async Task SelectionsFollowEditsOfTheBuffer() {
            Fixture f = await Fixture.CreateAsync("hello world");
            f.View.Caret.MoveTo(new SnapshotPoint(f.View.TextSnapshot, 5));
            f.Buffer.Insert(0, "AB");
            Assert.Equal(7, f.Caret);
            f.View.Selection.Select(new SnapshotSpan(f.View.TextSnapshot, 2, 5), false);
            f.Buffer.Insert(f.Buffer.CurrentSnapshot.Length, "!");
            Assert.Equal("hello", f.View.Selection.StreamSelectionSpan.GetText());
        }

        [Fact]
        public async Task CaretMovesByCharacterAndKeepsItsColumnAcrossShortLines() {
            Fixture f = await Fixture.CreateAsync("abcdefgh\nab\nabcdefgh");
            f.View.Caret.MoveTo(new SnapshotPoint(f.View.TextSnapshot, 6));
            f.Operations.MoveLineDown(false);
            Assert.Equal(11, f.Caret);
            f.Operations.MoveLineDown(false);
            Assert.Equal(18, f.Caret);
            f.Operations.MoveToEndOfLine(false);
            f.Operations.MoveToPreviousCharacter(false);
            Assert.Equal(19, f.Caret);
            f.Operations.MoveToStartOfDocument(false);
            f.Operations.MoveToEndOfLine(false);
            f.Operations.MoveToNextCharacter(false);
            Assert.Equal(9, f.Caret);
        }

        [Fact]
        public async Task BackspaceAndDeleteJoinLines() {
            Fixture f = await Fixture.CreateAsync("ab\ncd");
            f.View.Caret.MoveTo(new SnapshotPoint(f.View.TextSnapshot, 3));
            f.Operations.Backspace();
            Assert.Equal("abcd", f.Text);
            Assert.Equal(2, f.Caret);
            f.Operations.InsertNewLine();
            Assert.Equal("ab\ncd", f.Text);
            f.View.Caret.MoveTo(new SnapshotPoint(f.View.TextSnapshot, 2));
            f.Operations.Delete();
            Assert.Equal("abcd", f.Text);
        }

        [Fact]
        public async Task NewLineKeepsTheIndentationOfTheLine() {
            Fixture f = await Fixture.CreateAsync("    foo\nbar");
            f.View.Caret.MoveTo(new SnapshotPoint(f.View.TextSnapshot, 7));
            f.Operations.InsertNewLine();
            Assert.Equal("    foo\n    \nbar", f.Text);
            Assert.Equal(12, f.Caret);
        }

        [Fact]
        public async Task TabIndentsSelectedLinesAndShiftTabUnindentsThem() {
            Fixture f = await Fixture.CreateAsync("a\nb\n");
            f.Operations.SelectAll();
            f.Operations.Indent();
            Assert.Equal("    a\n    b\n", f.Text);
            f.Operations.Unindent();
            Assert.Equal("a\nb\n", f.Text);
        }

        [Fact]
        public async Task CopyWithoutSelectionCopiesTheLineAndPastesItAbove() {
            Fixture f = await Fixture.CreateAsync("one\ntwo");
            f.View.Caret.MoveTo(new SnapshotPoint(f.View.TextSnapshot, 5));
            Assert.True(f.Operations.CopySelection());
            f.View.Caret.MoveTo(new SnapshotPoint(f.View.TextSnapshot, 1));
            Assert.True(f.Operations.Paste());
            Assert.Equal("two\none\ntwo", f.Text);
            Assert.Equal(5, f.Caret);
        }

        [Fact]
        public async Task SelectedLinesMoveDown() {
            Fixture f = await Fixture.CreateAsync("a\nb\nc");
            Assert.True(((IEditorOperations2)f.Operations).MoveSelectedLinesDown());
            Assert.Equal("b\na\nc", f.Text);
            Assert.Equal(2, f.Caret);
        }

        [Fact]
        public async Task BoxSelectionTypesOnEveryLine() {
            Fixture f = await Fixture.CreateAsync("abc\ndef\nghi");
            f.View.Caret.MoveTo(new SnapshotPoint(f.View.TextSnapshot, 1));
            Assert.True(f.Router.HandleKey(new EditorKey("ArrowDown", EditorModifiers.Alt | EditorModifiers.Shift)));
            Assert.True(f.View.MultiSelectionBroker.IsBoxSelection);
            Assert.Equal(2, f.View.MultiSelectionBroker.AllSelections.Count);
            f.Router.TypeChar('X');
            Assert.Equal("aXbc\ndXef\nghi", f.Text);
            Assert.True(f.Router.HandleKey(new EditorKey("Escape", EditorModifiers.None)));
            Assert.False(f.View.MultiSelectionBroker.IsBoxSelection);
        }

        [Fact]
        public async Task CommandHandlersRunBeforeTheDefault() {
            Fixture f = await Fixture.CreateAsync(string.Empty);
            f.Router.TypeChar('~');
            Assert.Equal("tilde", f.Text);
            f.Router.TypeChar('a');
            Assert.Equal("tildea", f.Text);
            Assert.True(f.Router.HandleKey(new EditorKey("z", EditorModifiers.Control)));
            Assert.Equal("tilde", f.Text);
        }

        [Fact]
        public async Task LayoutFollowsTheViewportAndTheCaretIsScrolledIntoView() {
            Fixture f = await Fixture.CreateAsync(string.Join("\n", Enumerable.Range(0, 10).Select(i => "line " + i)));
            f.View.SetMetrics(new TextViewMetrics(10, 5, 0, 0, 100, 30));
            Assert.Equal(4, f.View.TextViewLines.Count);
            Assert.Equal(VisibilityState.FullyVisible, f.View.TextViewLines[0].VisibilityState);
            f.View.ScrollTo(0, 20);
            Assert.Equal((0.0, 20.0), f.View.Scrolls.Last());
            Assert.Equal(2, f.View.TextViewLines[0].Start.GetContainingLine().LineNumber);
            f.View.Caret.MoveTo(f.View.TextSnapshot.GetLineFromLineNumber(9).Start);
            f.View.Caret.EnsureVisible();
            Assert.Equal(VisibilityState.FullyVisible, f.View.Caret.ContainingTextViewLine.VisibilityState);
            ITextViewLine line = f.View.TextViewLines.GetTextViewLineContainingBufferPosition(f.View.TextSnapshot.GetLineFromLineNumber(9).Start + 2)!;
            Assert.Equal(10, line.GetCharacterBounds(line.Start + 2).Left);
            Assert.Equal(line.Start + 2, line.GetInsertionBufferPositionFromXCoordinate(11).Position);
        }

        [Fact]
        public async Task OutliningHidesCollapsedRegionsAndEditsExpandThem() {
            Fixture f = await Fixture.CreateAsync("a\n#region\nb\nc\n#endregion\nd");
            IOutliningManager outlining = f.Composition.GetService<IOutliningManagerService>().GetOutliningManager(f.View)!;
            Assert.NotNull(outlining);
            ITextSnapshot snapshot = f.View.TextSnapshot;
            ICollapsible region = Assert.Single(outlining.GetAllRegions(new SnapshotSpan(snapshot, 0, snapshot.Length)));
            ICollapsed? collapsed = outlining.TryCollapse(region);
            Assert.NotNull(collapsed);
            Assert.Equal(3, f.View.VisualSnapshot.LineCount);
            Assert.Equal(3, f.View.TextViewLines.Count);

            SnapshotSpan hidden = collapsed!.Extent.GetSpan(f.View.TextSnapshot);
            f.Operations.MoveToStartOfDocument(false);
            f.Operations.MoveToEndOfLine(false);
            f.Operations.MoveToNextCharacter(false);
            Assert.True(f.Caret <= hidden.Start || f.Caret >= hidden.End);

            f.Buffer.Insert(f.Buffer.CurrentSnapshot.GetLineFromLineNumber(2).Start, "x");
            Assert.Empty(outlining.GetCollapsedRegions(new SnapshotSpan(f.View.TextSnapshot, 0, f.View.TextSnapshot.Length)));
            Assert.Equal(6, f.View.VisualSnapshot.LineCount);
        }

        [Fact]
        public async Task TheViewClassifierClassifiesTheEditBuffer() {
            Fixture f = await Fixture.CreateAsync("if x");
            IClassifier classifier = f.Composition.GetService<IViewClassifierAggregatorService>().GetClassifier(f.View);
            ClassificationSpan span = Assert.Single(classifier.GetClassificationSpans(new SnapshotSpan(f.View.TextSnapshot, 0, 4)));
            Assert.Equal(new Span(0, 2), span.Span.Span);
        }

        [Fact]
        public async Task ClosingTheViewClosesItOnce() {
            Fixture f = await Fixture.CreateAsync("text");
            int closed = 0;
            f.View.Closed += (sender, e) => closed++;
            f.View.Close();
            Assert.True(f.View.IsClosed);
            Assert.Equal(1, closed);
            Assert.Throws<InvalidOperationException>(() => f.View.Close());
        }

        sealed class Fixture {
            Fixture(TextEditorComposition composition, ITextBuffer buffer, TestTextView view) {
                Composition = composition;
                Buffer = buffer;
                View = view;
                Operations = composition.GetService<IEditorOperationsFactoryService>().GetEditorOperations(view);
                History = composition.GetService<ITextBufferUndoManagerProvider>().GetTextBufferUndoManager(buffer).TextBufferUndoHistory;
                Router = new EditorCommandRouter(view, composition.GetService<IEditorCommandHandlerServiceFactory>().GetService(view), Operations, History);
            }

            public TextEditorComposition Composition { get; }

            public ITextBuffer Buffer { get; }

            public TestTextView View { get; }

            public IEditorOperations Operations { get; }

            public ITextUndoHistory History { get; }

            public EditorCommandRouter Router { get; }

            public string Text => Buffer.CurrentSnapshot.GetText();

            public int Caret => View.Caret.Position.BufferPosition.Position;

            public static async Task<Fixture> CreateAsync(string text) {
                TextEditorComposition composition = await SharedComposition.GetValueAsync();
                Assert.True(composition.Errors.Count == 0, string.Join(Environment.NewLine, composition.Errors));
                ITextBufferFactoryService buffers = composition.GetService<ITextBufferFactoryService>();
                ITextBuffer buffer = buffers.CreateTextBuffer(text, buffers.PlaintextContentType);
                TestTextView view = composition.GetService<TextViewFactory>().CreateTextView(buffer, null, null, (s, m, r, o) => new TestTextView(s, m, r, o));
                return new Fixture(composition, buffer, view);
            }
        }
    }

    /// <summary>
    /// A text view with no user interface, which notes where it was asked to scroll.
    /// </summary>
    sealed class TestTextView : TextViewBase {
        public TestTextView(TextViewServices services, ITextViewModel viewModel, ITextViewRoleSet roles, IEditorOptions? parentOptions)
            : base(services, viewModel, roles, parentOptions) {
        }

        public List<(double Left, double Top)> Scrolls { get; } = new();

        public void SetMetrics(TextViewMetrics metrics) => UpdateMetrics(metrics);

        protected override void RequestScroll(double left, double top) => Scrolls.Add((left, top));
    }

    /// <summary>
    /// Types "tilde" for '~', to show that command handlers run before the default typing.
    /// </summary>
    [Export(typeof(ICommandHandler))]
    [Name("tilde")]
    [ContentType("text")]
    public sealed class TildeCommandHandler : ICommandHandler<TypeCharCommandArgs> {
        public string DisplayName => "Tilde";

        public CommandState GetCommandState(TypeCharCommandArgs args) => CommandState.Unspecified;

        public bool ExecuteCommand(TypeCharCommandArgs args, CommandExecutionContext executionContext) {
            if (args.TypedChar != '~') {
                return false;
            }
            args.SubjectBuffer.Insert(args.TextView.Caret.Position.BufferPosition.Position, "tilde");
            return true;
        }
    }

    /// <summary>
    /// Makes an outlining region of each block from a "#region" line to the next "#endregion" line.
    /// </summary>
    [Export(typeof(ITaggerProvider))]
    [ContentType("text")]
    [TagType(typeof(IOutliningRegionTag))]
    public sealed class RegionTaggerProvider : ITaggerProvider {
        public ITagger<T> CreateTagger<T>(ITextBuffer buffer) where T : ITag {
            return (ITagger<T>)(object)buffer.Properties.GetOrCreateSingletonProperty(() => new RegionTagger(buffer));
        }

        sealed class RegionTagger : ITagger<IOutliningRegionTag> {
            public RegionTagger(ITextBuffer buffer) {
                buffer.Changed += (sender, e) => TagsChanged?.Invoke(this, new SnapshotSpanEventArgs(new SnapshotSpan(e.After, 0, e.After.Length)));
            }

            public event EventHandler<SnapshotSpanEventArgs>? TagsChanged;

            public IEnumerable<ITagSpan<IOutliningRegionTag>> GetTags(NormalizedSnapshotSpanCollection spans) {
                if (spans.Count == 0) {
                    yield break;
                }
                ITextSnapshot snapshot = spans[0].Snapshot;
                ITextSnapshotLine? start = null;
                foreach (ITextSnapshotLine line in snapshot.Lines) {
                    string text = line.GetText().Trim();
                    if (text == "#region") {
                        start = line;
                    } else if (text == "#endregion" && start != null) {
                        SnapshotSpan region = new(start.Start, line.End);
                        if (spans.IntersectsWith(new NormalizedSnapshotSpanCollection(region))) {
                            yield return new TagSpan<IOutliningRegionTag>(region, new OutliningRegionTag(false, false, "#region", region.GetText()));
                        }
                        start = null;
                    }
                }
            }
        }
    }
}
