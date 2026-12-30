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

using Microsoft;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Editor.OptionsExtensionMethods;
using Microsoft.VisualStudio.Text.Formatting;
using Microsoft.VisualStudio.Text.Operations;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// The editing, moving, selecting and scrolling commands of a text view.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Commands that edit act on every selection, in one edit and one undo unit, and put back the selections
    /// on undo and redo. Typing merges into one undo unit while the caret stays where the last typing left it.
    /// Commands that move act on every caret and then show the primary one.
    /// </para>
    /// <para>
    /// Indentation follows the view's options: the tab and indent sizes, whether to insert spaces for tabs, and
    /// the indent style, asking the smart indenter of the content type when the style is smart.
    /// </para>
    /// </remarks>
    sealed class EditorOperations : IEditorOperations3 {
        const string TypingDescription = "Typing";
        readonly ITextView view;
        readonly EditorOperationsFactoryService factory;
        ITrackingSpan? provisional;

        public EditorOperations(ITextView view, EditorOperationsFactoryService factory) {
            this.view = view;
            this.factory = factory;
        }

        public ITextView TextView => view;

        public IEditorOptions Options => view.Options;

        public ITrackingSpan? ProvisionalCompositionSpan => provisional;

        public string SelectedText {
            get {
                IReadOnlyList<Selection> all = Broker.AllSelections;
                if (all.Count == 1) {
                    return all[0].Extent.SnapshotSpan.GetText();
                }
                return string.Join(NewLine(), all.Select(s => s.Extent.SnapshotSpan.GetText()));
            }
        }

        public bool CanPaste => factory.Clipboard.Text != null && !IsReadOnlyAtCarets();

        public bool CanDelete => !IsReadOnlyAtCarets();

        public bool CanCut => !IsReadOnlyAtCarets();

        IMultiSelectionBroker Broker => view.GetMultiSelectionBroker();

        ITextBuffer Buffer => view.TextBuffer;

        ITextSnapshot Snapshot => view.TextSnapshot;

        int TabSize => Math.Max(1, OptionValue(DefaultOptions.TabSizeOptionId, 4));

        int IndentSize => Math.Max(1, OptionValue(DefaultOptions.IndentSizeOptionId, 4));

        bool InsertSpaces => OptionValue(DefaultOptions.ConvertTabsToSpacesOptionId, true);

        bool UseVirtualSpace => Broker.IsBoxSelection || OptionValue(DefaultTextViewOptions.UseVirtualSpaceId, false);

        // ---------------------------------------------------------------------------------------------- undo

        public void AddBeforeTextBufferChangePrimitive() {
            factory.GetUndoHistory(Buffer)?.CurrentTransaction?.AddUndo(new BeforeTextBufferChangeUndoPrimitive(view));
        }

        public void AddAfterTextBufferChangePrimitive() {
            factory.GetUndoHistory(Buffer)?.CurrentTransaction?.AddUndo(new AfterTextBufferChangeUndoPrimitive(view));
        }

        // ---------------------------------------------------------------------------------------------- typing

        public bool InsertText(string text) {
            Requires.NotNull(text, nameof(text));
            return InsertText(text, true);
        }

        public bool InsertProvisionalText(string text) {
            Requires.NotNull(text, nameof(text));
            Span? replace = provisional?.GetSpan(Snapshot).Span;
            bool done = Transact(TypingDescription, () => {
                Selection primary = Broker.PrimarySelection;
                Span target = replace ?? primary.Extent.SnapshotSpan.Span;
                string prefix = replace == null ? GetWhitespaceForVirtualSpace(primary.Start) : string.Empty;
                using ITextEdit edit = Buffer.CreateEdit();
                if (!edit.Replace(target, prefix + text)) {
                    edit.Cancel();
                    return false;
                }
                ITextSnapshot after = edit.Apply();
                if (edit.Canceled) {
                    return false;
                }
                SnapshotPoint start = new SnapshotPoint(edit.Snapshot, target.Start).TranslateTo(after, PointTrackingMode.Negative) + prefix.Length;
                SnapshotSpan inserted = new(start, text.Length);
                provisional = text.Length == 0 ? null : after.CreateTrackingSpan(inserted, SpanTrackingMode.EdgeExclusive);
                view.ProvisionalTextHighlight = provisional;
                SetCarets(new[] { new Selection(Translate(inserted.End)) }, 0);
                return true;
            }, null);
            return done;
        }

        public bool InsertNewLine() {
            return EditAll("Insert new line", s => {
                SnapshotPoint at = s.Start.Position;
                ITextSnapshotLine line = at.GetContainingLine();
                string indent = IndentationFor(line, s.Start);
                // Whitespace after the caret moves to the new line in front of its indentation: drop it.
                SnapshotPoint end = s.End.Position;
                while (end < line.End && (end.GetChar() == ' ' || end.GetChar() == '\t') && s.IsEmpty) {
                    end += 1;
                }
                string newLine = NewLine(line);
                return new Plan(Span.FromBounds(at.Position, end.Position), newLine + indent, newLine.Length + indent.Length);
            }, null);
        }

        public bool OpenLineAbove() {
            return EditAll("Open line above", s => {
                ITextSnapshotLine line = s.Start.Position.GetContainingLine();
                string indent = Leading(line);
                string newLine = NewLine(line);
                return new Plan(new Span(line.Start, 0), indent + newLine, indent.Length);
            }, null);
        }

        public bool OpenLineBelow() {
            return EditAll("Open line below", s => {
                ITextSnapshotLine line = s.End.Position.GetContainingLine();
                string newLine = NewLine(line);
                string indent = IndentationFor(line, new VirtualSnapshotPoint(line.End));
                return new Plan(new Span(line.End, 0), newLine + indent, newLine.Length + indent.Length);
            }, null);
        }

        public bool InsertTextAsBox(string text, out VirtualSnapshotPoint boxStart, out VirtualSnapshotPoint boxEnd) {
            Requires.NotNull(text, nameof(text));
            VirtualSnapshotPoint start = view.Selection.Start;
            VirtualSnapshotPoint startOut = start;
            VirtualSnapshotPoint endOut = start;
            string[] lines = text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            bool done = Transact("Paste", () => {
                if (!view.Selection.IsEmpty && !DeleteSelections()) {
                    return false;
                }
                ITextSnapshot snapshot = Snapshot;
                VirtualSnapshotPoint origin = start.TranslateTo(snapshot);
                ITextViewLine firstLine = view.GetTextViewLineContainingBufferPosition(origin.Position);
                int column = Column(origin);
                int firstNumber = origin.Position.GetContainingLine().LineNumber;
                using ITextEdit edit = Buffer.CreateEdit();
                for (int i = 0; i < lines.Length; i++) {
                    int number = firstNumber + i;
                    if (number >= snapshot.LineCount) {
                        string newLine = NewLine();
                        edit.Insert(snapshot.Length, newLine + Whitespace(0, column) + lines[i]);
                        continue;
                    }
                    ITextSnapshotLine line = snapshot.GetLineFromLineNumber(number);
                    (SnapshotPoint at, string pad) = PointAtColumn(line, column);
                    edit.Insert(at, pad + lines[i]);
                }
                ITextSnapshot after = edit.Apply();
                if (edit.Canceled) {
                    return false;
                }
                ITextSnapshotLine startLine = after.GetLineFromLineNumber(firstNumber);
                (SnapshotPoint s0, _) = PointAtColumn(startLine, column);
                ITextSnapshotLine endLine = after.GetLineFromLineNumber(Math.Min(after.LineCount - 1, firstNumber + lines.Length - 1));
                (SnapshotPoint e0, string ePad) = PointAtColumn(endLine, column + Columns(lines[lines.Length - 1], 0));
                startOut = new VirtualSnapshotPoint(Translate(s0));
                endOut = new VirtualSnapshotPoint(Translate(e0), ePad.Length);
                SetCarets(new[] { new Selection(endOut) }, 0);
                return true;
            }, null);
            boxStart = startOut;
            boxEnd = endOut;
            return done;
        }

        public bool InsertFile(string filePath) {
            Requires.NotNullOrEmpty(filePath, nameof(filePath));
            string text = EditorOperationsFactoryService.ReadFile(Buffer, filePath);
            return InsertText(text, false);
        }

        public string GetWhitespaceForVirtualSpace(VirtualSnapshotPoint point) {
            if (!point.IsInVirtualSpace) {
                return string.Empty;
            }
            int end = Column(new VirtualSnapshotPoint(point.Position));
            return Whitespace(end, end + point.VirtualSpaces);
        }

        // ---------------------------------------------------------------------------------------------- deleting

        public bool Backspace() {
            if (!view.Selection.IsEmpty) {
                return Transact("Delete", DeleteSelections, null);
            }
            if (Broker.AllSelections.All(s => s.InsertionPoint.IsInVirtualSpace)) {
                Broker.PerformActionOnAllSelections(PredefinedSelectionTransformations.MoveToPreviousCaretPosition);
                view.Caret.EnsureVisible();
                return true;
            }
            return EditAll("Backspace", s => {
                VirtualSnapshotPoint point = s.InsertionPoint;
                if (point.IsInVirtualSpace) {
                    return Plan.MoveOnly(new VirtualSnapshotPoint(point.Position, point.VirtualSpaces - 1));
                }
                SnapshotPoint position = point.Position;
                if (position.Position == 0) {
                    return null;
                }
                ITextSnapshotLine line = position.GetContainingLine();
                if (position == line.Start) {
                    ITextSnapshotLine previous = Snapshot.GetLineFromLineNumber(line.LineNumber - 1);
                    return new Plan(Span.FromBounds(previous.End, line.Start), string.Empty, 0);
                }
                SnapshotSpan element = view.GetTextElementSpan(position - 1);
                return new Plan(element.Span, string.Empty, 0);
            }, null);
        }

        public bool Delete() {
            if (!view.Selection.IsEmpty) {
                return Transact("Delete", DeleteSelections, null);
            }
            return EditAll("Delete", s => {
                VirtualSnapshotPoint point = s.InsertionPoint;
                SnapshotPoint position = point.Position;
                ITextSnapshotLine line = position.GetContainingLine();
                if (position == line.End) {
                    if (line.LineBreakLength == 0) {
                        return null;
                    }
                    string pad = GetWhitespaceForVirtualSpace(point);
                    return new Plan(Span.FromBounds(line.End, line.EndIncludingLineBreak), pad, pad.Length);
                }
                return new Plan(view.GetTextElementSpan(position).Span, string.Empty, 0);
            }, null);
        }

        public bool DeleteWordToLeft() {
            if (!view.Selection.IsEmpty) {
                return Transact("Delete", DeleteSelections, null);
            }
            return EditAll("Delete word", s => {
                SnapshotPoint position = s.InsertionPoint.Position;
                SnapshotPoint start = Broker.TransformSelection(new Selection(position), PredefinedSelectionTransformations.MoveToPreviousWord).InsertionPoint.Position;
                return start >= position ? null : new Plan(Span.FromBounds(start, position), string.Empty, 0);
            }, null);
        }

        public bool DeleteWordToRight() {
            if (!view.Selection.IsEmpty) {
                return Transact("Delete", DeleteSelections, null);
            }
            return EditAll("Delete word", s => {
                SnapshotPoint position = s.InsertionPoint.Position;
                SnapshotPoint end = Broker.TransformSelection(new Selection(position), PredefinedSelectionTransformations.MoveToNextWord).InsertionPoint.Position;
                return end <= position ? null : new Plan(Span.FromBounds(position, end), string.Empty, 0);
            }, null);
        }

        public bool DeleteToBeginningOfLine() {
            return EditAll("Delete to beginning of line", s => {
                SnapshotPoint end = s.End.Position;
                SnapshotPoint start = view.GetTextViewLineContainingBufferPosition(s.Start.Position).Start;
                return start >= end ? null : new Plan(Span.FromBounds(start, end), string.Empty, 0);
            }, null);
        }

        public bool DeleteToEndOfLine() {
            return EditAll("Delete to end of line", s => {
                SnapshotPoint start = s.Start.Position;
                SnapshotPoint end = view.GetTextViewLineContainingBufferPosition(s.End.Position).End;
                return start >= end ? null : new Plan(Span.FromBounds(start, end), string.Empty, 0);
            }, null);
        }

        public bool DeleteFullLine() {
            return EditAll("Delete line", s => {
                SnapshotSpan lines = FullLines(s);
                return new Plan(lines.Span, string.Empty, 0);
            }, null);
        }

        public bool DeleteBlankLines() {
            return EditAll("Delete blank lines", s => {
                ITextSnapshot snapshot = Snapshot;
                int first = s.Start.Position.GetContainingLine().LineNumber;
                int last = s.End.Position.GetContainingLine().LineNumber;
                if (s.IsEmpty) {
                    while (first > 0 && IsBlank(snapshot.GetLineFromLineNumber(first - 1))) {
                        first--;
                    }
                    while (last < snapshot.LineCount - 1 && IsBlank(snapshot.GetLineFromLineNumber(last + 1))) {
                        last++;
                    }
                }
                StringBuilder kept = new();
                bool any = false;
                for (int i = first; i <= last; i++) {
                    ITextSnapshotLine line = snapshot.GetLineFromLineNumber(i);
                    if (IsBlank(line) && i != s.InsertionPoint.Position.GetContainingLine().LineNumber) {
                        any = true;
                        continue;
                    }
                    kept.Append(line.GetTextIncludingLineBreak());
                }
                if (!any) {
                    return null;
                }
                SnapshotSpan span = new(snapshot.GetLineFromLineNumber(first).Start, snapshot.GetLineFromLineNumber(last).EndIncludingLineBreak);
                return new Plan(span.Span, kept.ToString(), 0);
            }, null);
        }

        public bool DeleteHorizontalWhiteSpace() {
            return EditAll("Delete horizontal white space", s => {
                if (!s.IsEmpty) {
                    SnapshotSpan extent = s.Extent.SnapshotSpan;
                    string text = extent.GetText();
                    StringBuilder result = new(text.Length);
                    foreach (char c in text) {
                        if (c != ' ' && c != '\t') {
                            result.Append(c);
                        }
                    }
                    return result.Length == text.Length ? null : new Plan(extent.Span, result.ToString(), -1);
                }
                SnapshotPoint at = s.InsertionPoint.Position;
                ITextSnapshotLine line = at.GetContainingLine();
                SnapshotPoint start = at;
                SnapshotPoint end = at;
                while (start > line.Start && IsBlankChar((start - 1).GetChar())) {
                    start -= 1;
                }
                while (end < line.End && IsBlankChar(end.GetChar())) {
                    end += 1;
                }
                if (start == end) {
                    return null;
                }
                // Between two words, one space stays.
                bool between = start > line.Start && end < line.End;
                return new Plan(Span.FromBounds(start, end), between ? " " : string.Empty, between ? 1 : 0);
            }, null);
        }

        public bool ReplaceSelection(string text) {
            Requires.NotNull(text, nameof(text));
            return EditAll("Replace selection", s => new Plan(s.Extent.SnapshotSpan.Span, GetWhitespaceForVirtualSpace(s.Start) + text, -1), null);
        }

        public bool ReplaceText(Span replaceSpan, string text) {
            Requires.NotNull(text, nameof(text));
            Requires.Argument(replaceSpan.End <= Snapshot.Length, nameof(replaceSpan), "The span is not in the buffer.");
            return Transact("Replace text", () => {
                using ITextEdit edit = Buffer.CreateEdit();
                if (!edit.Replace(replaceSpan, text)) {
                    edit.Cancel();
                    return false;
                }
                edit.Apply();
                return !edit.Canceled;
            }, null);
        }

        public int ReplaceAllMatches(string searchText, string replaceText, bool matchCase, bool matchWholeWord, bool useRegularExpressions) {
            Requires.NotNullOrEmpty(searchText, nameof(searchText));
            Requires.NotNull(replaceText, nameof(replaceText));
            ITextSearchService2? search = factory.SearchService;
            if (search == null) {
                return 0;
            }
            FindOptions options = (matchCase ? FindOptions.MatchCase : FindOptions.None)
                | (matchWholeWord ? FindOptions.WholeWord : FindOptions.None)
                | (useRegularExpressions ? FindOptions.UseRegularExpressions : FindOptions.None);
            ITextSnapshot snapshot = Snapshot;
            List<Tuple<SnapshotSpan, string>> matches = search.FindAllForReplace(new SnapshotSpan(snapshot, 0, snapshot.Length), searchText, replaceText, options).ToList();
            if (matches.Count == 0) {
                return 0;
            }
            bool done = Transact("Replace all", () => {
                using ITextEdit edit = Buffer.CreateEdit();
                foreach (Tuple<SnapshotSpan, string> match in matches) {
                    edit.Replace(match.Item1, match.Item2);
                }
                edit.Apply();
                return !edit.Canceled;
            }, null);
            return done ? matches.Count : 0;
        }

        // ---------------------------------------------------------------------------------------------- clipboard

        public bool CopySelection() {
            if (view.Selection.IsEmpty) {
                ITextSnapshotLine line = view.Caret.Position.BufferPosition.GetContainingLine();
                if (IsBlank(line) && !OptionValue(DefaultTextViewOptions.CutOrCopyBlankLineIfNoSelectionId, true)) {
                    return false;
                }
                string text = line.GetTextIncludingLineBreak();
                factory.Clipboard.SetText(line.LineBreakLength == 0 ? text + NewLine() : text, EditorClipboardKind.Line);
                return true;
            }
            factory.Clipboard.SetText(SelectedText, Broker.IsBoxSelection ? EditorClipboardKind.Box : EditorClipboardKind.Stream);
            return true;
        }

        public bool CutSelection() {
            if (view.Selection.IsEmpty) {
                ITextSnapshotLine line = view.Caret.Position.BufferPosition.GetContainingLine();
                if (IsBlank(line) && !OptionValue(DefaultTextViewOptions.CutOrCopyBlankLineIfNoSelectionId, true)) {
                    return DeleteFullLine();
                }
                return CopySelection() && DeleteFullLine();
            }
            return CopySelection() && Transact("Cut", DeleteSelections, null);
        }

        public bool CutFullLine() {
            ITextSnapshot snapshot = Snapshot;
            NormalizedSnapshotSpanCollection lines = new(Broker.AllSelections.Select(FullLines));
            string text = string.Concat(lines.Select(l => l.GetText()));
            factory.Clipboard.SetText(text, EditorClipboardKind.Line);
            return DeleteFullLine();
        }

        public bool Paste() {
            string? text = factory.Clipboard.Text;
            if (text == null) {
                return false;
            }
            switch (factory.Clipboard.Kind) {
                case EditorClipboardKind.Box:
                    return InsertTextAsBox(text, out _, out _);
                case EditorClipboardKind.Line when view.Selection.IsEmpty:
                    return EditAll("Paste", s => {
                        ITextSnapshotLine line = s.InsertionPoint.Position.GetContainingLine();
                        return new Plan(new Span(line.Start, 0), text, -2);
                    }, null);
                default:
                    return InsertText(text, false);
            }
        }

        // ---------------------------------------------------------------------------------------------- indentation

        public bool Indent() {
            if (SpansLines()) {
                return IncreaseLineIndent();
            }
            return EditAll("Indent", s => {
                int column = Column(s.Start);
                int next = ((column / IndentSize) + 1) * IndentSize;
                // From the real end of the text, so that virtual space before the caret is filled too.
                string whitespace = Whitespace(Column(new VirtualSnapshotPoint(s.Start.Position)), next);
                return new Plan(s.Extent.SnapshotSpan.Span, whitespace, -1);
            }, null);
        }

        public bool Unindent() {
            if (SpansLines()) {
                return DecreaseLineIndent();
            }
            return EditAll("Unindent", s => {
                SnapshotPoint at = s.Start.Position;
                ITextSnapshotLine line = at.GetContainingLine();
                int column = Column(new VirtualSnapshotPoint(at));
                if (column == 0) {
                    return null;
                }
                int previous = ((column - 1) / IndentSize) * IndentSize;
                SnapshotPoint start = at;
                while (start > line.Start && IsBlankChar((start - 1).GetChar()) && Column(new VirtualSnapshotPoint(start - 1)) >= previous) {
                    start -= 1;
                }
                if (start == at) {
                    return Plan.MoveOnly(new VirtualSnapshotPoint(at));
                }
                string refill = Whitespace(Column(new VirtualSnapshotPoint(start)), previous);
                return new Plan(Span.FromBounds(start, at), refill, refill.Length);
            }, null);
        }

        public bool IncreaseLineIndent() {
            return EditLines("Increase line indent", line => {
                if (line.Length == 0) {
                    return null;
                }
                string leading = Leading(line);
                int columns = Columns(leading, 0);
                return (leading.Length, Whitespace(0, columns + IndentSize));
            });
        }

        public bool DecreaseLineIndent() {
            return EditLines("Decrease line indent", line => {
                string leading = Leading(line);
                if (leading.Length == 0) {
                    return null;
                }
                int columns = Columns(leading, 0);
                return (leading.Length, Whitespace(0, Math.Max(0, columns - IndentSize)));
            });
        }

        public bool ConvertSpacesToTabs() => Tabify();

        public bool ConvertTabsToSpaces() => Untabify();

        public bool Tabify() {
            return EditLines("Tabify", line => {
                string leading = Leading(line);
                string tabbed = Whitespace(0, Columns(leading, 0), forceTabs: true);
                return leading == tabbed ? null : (leading.Length, tabbed);
            });
        }

        public bool Untabify() {
            return EditLines("Untabify", line => {
                string leading = Leading(line);
                string spaced = new(' ', Columns(leading, 0));
                return leading == spaced ? null : (leading.Length, spaced);
            });
        }

        // ---------------------------------------------------------------------------------------------- case and transposition

        public bool MakeLowercase() => ChangeCase("Make lowercase", t => t.ToLower(CultureInfo.CurrentCulture));

        public bool MakeUppercase() => ChangeCase("Make uppercase", t => t.ToUpper(CultureInfo.CurrentCulture));

        public bool ToggleCase() {
            return ChangeCase("Toggle case", t => {
                char[] chars = t.ToCharArray();
                for (int i = 0; i < chars.Length; i++) {
                    chars[i] = char.IsUpper(chars[i]) ? char.ToLower(chars[i], CultureInfo.CurrentCulture) : char.ToUpper(chars[i], CultureInfo.CurrentCulture);
                }
                return new string(chars);
            });
        }

        public bool Capitalize() {
            return EditAll("Capitalize", s => {
                SnapshotSpan span = s.IsEmpty ? NavigatorFor().GetExtentOfWord(s.InsertionPoint.Position).Span : s.Extent.SnapshotSpan;
                if (span.IsEmpty) {
                    return null;
                }
                string text = span.GetText();
                StringBuilder result = new(text.Length);
                bool start = true;
                foreach (char c in text) {
                    result.Append(start ? char.ToUpper(c, CultureInfo.CurrentCulture) : char.ToLower(c, CultureInfo.CurrentCulture));
                    start = !char.IsLetterOrDigit(c);
                }
                return new Plan(span.Span, result.ToString(), s.IsEmpty ? s.InsertionPoint.Position - span.Start : -1, select: !s.IsEmpty);
            }, null);
        }

        public bool TransposeCharacter() {
            return EditAll("Transpose character", s => {
                SnapshotPoint at = s.InsertionPoint.Position;
                ITextSnapshotLine line = at.GetContainingLine();
                if (line.Length < 2) {
                    return null;
                }
                SnapshotPoint right = at == line.End ? at - 1 : at;
                if (right == line.Start) {
                    right += 1;
                }
                SnapshotSpan first = view.GetTextElementSpan(right - 1);
                SnapshotSpan second = view.GetTextElementSpan(right);
                return new Plan(Span.FromBounds(first.Start, second.End), second.GetText() + first.GetText(), first.Length + second.Length);
            }, null);
        }

        public bool TransposeLine() {
            return EditAll("Transpose line", s => {
                ITextSnapshotLine line = s.InsertionPoint.Position.GetContainingLine();
                ITextSnapshot snapshot = line.Snapshot;
                if (snapshot.LineCount < 2) {
                    return null;
                }
                ITextSnapshotLine first = line.LineNumber == snapshot.LineCount - 1 ? snapshot.GetLineFromLineNumber(line.LineNumber - 1) : line;
                ITextSnapshotLine second = snapshot.GetLineFromLineNumber(first.LineNumber + 1);
                string text = second.GetText() + first.GetLineBreakText() + first.GetText();
                // The caret stays on the line it was on, which is now the second one.
                return new Plan(Span.FromBounds(first.Start, second.End), text, second.Length + first.LineBreakLength + (s.InsertionPoint.Position - line.Start));
            }, null);
        }

        public bool TransposeWord() {
            return EditAll("Transpose word", s => {
                ITextStructureNavigator navigator = NavigatorFor();
                SnapshotPoint at = s.InsertionPoint.Position;
                TextExtent current = navigator.GetExtentOfWord(at);
                if (!current.IsSignificant && at.Position > 0) {
                    current = navigator.GetExtentOfWord(at - 1);
                }
                if (!current.IsSignificant) {
                    return null;
                }
                SnapshotPoint probe = current.Span.End;
                ITextSnapshotLine line = at.GetContainingLine();
                while (probe < line.End && !navigator.GetExtentOfWord(probe).IsSignificant) {
                    probe += 1;
                }
                if (probe >= line.End) {
                    return null;
                }
                TextExtent next = navigator.GetExtentOfWord(probe);
                string between = new SnapshotSpan(current.Span.End, next.Span.Start).GetText();
                string text = next.Span.GetText() + between + current.Span.GetText();
                return new Plan(Span.FromBounds(current.Span.Start, next.Span.End), text, text.Length);
            }, null);
        }

        // ---------------------------------------------------------------------------------------------- lines (IEditorOperations2 and 3)

        public bool MoveSelectedLinesUp() => MoveSelectedLines(-1);

        public bool MoveSelectedLinesDown() => MoveSelectedLines(1);

        public bool DuplicateSelection() {
            return EditAll("Duplicate selection", s => {
                if (s.IsEmpty) {
                    ITextSnapshotLine line = s.InsertionPoint.Position.GetContainingLine();
                    string newLine = line.LineBreakLength == 0 ? NewLine(line) : line.GetLineBreakText();
                    string copy = line.LineBreakLength == 0 ? newLine + line.GetText() : line.GetTextIncludingLineBreak();
                    int caret = line.LineBreakLength == 0 ? newLine.Length + (s.InsertionPoint.Position - line.Start) : s.InsertionPoint.Position - line.Start;
                    Span at = line.LineBreakLength == 0 ? new Span(line.End, 0) : new Span(line.EndIncludingLineBreak, 0);
                    return new Plan(at, copy, caret);
                }
                string text = s.Extent.SnapshotSpan.GetText();
                return new Plan(new Span(s.End.Position, 0), text, -1, select: true);
            }, null);
        }

        public bool TrimTrailingWhiteSpace() {
            return Transact("Trim trailing white space", () => {
                using ITextEdit edit = Buffer.CreateEdit();
                foreach (ITextSnapshotLine line in Snapshot.Lines) {
                    SnapshotPoint end = line.End;
                    SnapshotPoint start = end;
                    while (start > line.Start && IsBlankChar((start - 1).GetChar())) {
                        start -= 1;
                    }
                    if (start < end) {
                        edit.Delete(Span.FromBounds(start, end));
                    }
                }
                if (!edit.HasEffectiveChanges) {
                    edit.Cancel();
                    return false;
                }
                edit.Apply();
                return !edit.Canceled;
            }, null);
        }

        public bool InsertFinalNewLine() {
            ITextSnapshot snapshot = Snapshot;
            ITextSnapshotLine last = snapshot.GetLineFromLineNumber(snapshot.LineCount - 1);
            if (last.Length == 0) {
                return false;
            }
            return Transact("Insert final new line", () => {
                using ITextEdit edit = Buffer.CreateEdit();
                edit.Insert(snapshot.Length, NewLine(last));
                edit.Apply();
                return !edit.Canceled;
            }, null);
        }

        public bool NormalizeLineEndings(string replacement) {
            Requires.NotNullOrEmpty(replacement, nameof(replacement));
            return Transact("Normalize line endings", () => {
                using ITextEdit edit = Buffer.CreateEdit();
                foreach (ITextSnapshotLine line in Snapshot.Lines) {
                    if (line.LineBreakLength > 0 && line.GetLineBreakText() != replacement) {
                        edit.Replace(Span.FromBounds(line.End, line.EndIncludingLineBreak), replacement);
                    }
                }
                if (!edit.HasEffectiveChanges) {
                    edit.Cancel();
                    return false;
                }
                edit.Apply();
                return !edit.Canceled;
            }, null);
        }

        // ---------------------------------------------------------------------------------------------- moving

        public void MoveToNextCharacter(bool extendSelection) => Move(extendSelection ? PredefinedSelectionTransformations.SelectToNextCaretPosition : PredefinedSelectionTransformations.MoveToNextCaretPosition);

        public void MoveToPreviousCharacter(bool extendSelection) => Move(extendSelection ? PredefinedSelectionTransformations.SelectToPreviousCaretPosition : PredefinedSelectionTransformations.MoveToPreviousCaretPosition);

        public void MoveToNextWord(bool extendSelection) => Move(extendSelection ? PredefinedSelectionTransformations.SelectToNextWord : PredefinedSelectionTransformations.MoveToNextWord);

        public void MoveToPreviousWord(bool extendSelection) => Move(extendSelection ? PredefinedSelectionTransformations.SelectToPreviousWord : PredefinedSelectionTransformations.MoveToPreviousWord);

        public void MoveToStartOfLine(bool extendSelection) => Move(extendSelection ? PredefinedSelectionTransformations.SelectToBeginningOfLine : PredefinedSelectionTransformations.MoveToBeginningOfLine);

        public void MoveToEndOfLine(bool extendSelection) => Move(extendSelection ? PredefinedSelectionTransformations.SelectToEndOfLine : PredefinedSelectionTransformations.MoveToEndOfLine);

        public void MoveToHome(bool extendSelection) => Move(extendSelection ? PredefinedSelectionTransformations.SelectToHome : PredefinedSelectionTransformations.MoveToHome);

        public void MoveLineUp(bool extendSelection) => Move(extendSelection ? PredefinedSelectionTransformations.SelectToPreviousLine : PredefinedSelectionTransformations.MoveToPreviousLine);

        public void MoveLineDown(bool extendSelection) => Move(extendSelection ? PredefinedSelectionTransformations.SelectToNextLine : PredefinedSelectionTransformations.MoveToNextLine);

        public void MoveToStartOfDocument(bool extendSelection) => Move(extendSelection ? PredefinedSelectionTransformations.SelectToStartOfDocument : PredefinedSelectionTransformations.MoveToStartOfDocument);

        public void MoveToEndOfDocument(bool extendSelection) => Move(extendSelection ? PredefinedSelectionTransformations.SelectToEndOfDocument : PredefinedSelectionTransformations.MoveToEndOfDocument);

        public void MoveToStartOfLineAfterWhiteSpace(bool extendSelection) {
            MoveEach(extendSelection, s => {
                ITextViewLine line = view.GetTextViewLineContainingBufferPosition(s.InsertionPoint.Position);
                return new VirtualSnapshotPoint(FirstNonBlank(line.Start, line.End));
            });
        }

        public void MoveToLastNonWhiteSpaceCharacter(bool extendSelection) {
            MoveEach(extendSelection, s => {
                ITextViewLine line = view.GetTextViewLineContainingBufferPosition(s.InsertionPoint.Position);
                SnapshotPoint end = line.End;
                while (end > line.Start && IsBlankChar((end - 1).GetChar())) {
                    end -= 1;
                }
                return new VirtualSnapshotPoint(end > line.Start ? end - 1 : line.Start);
            });
        }

        public void MoveToStartOfNextLineAfterWhiteSpace(bool extendSelection) {
            MoveEach(extendSelection, s => {
                ITextSnapshotLine line = s.InsertionPoint.Position.GetContainingLine();
                ITextSnapshotLine next = line.LineNumber + 1 < line.Snapshot.LineCount ? line.Snapshot.GetLineFromLineNumber(line.LineNumber + 1) : line;
                return new VirtualSnapshotPoint(FirstNonBlank(next.Start, next.End));
            });
        }

        public void MoveToStartOfPreviousLineAfterWhiteSpace(bool extendSelection) {
            MoveEach(extendSelection, s => {
                ITextSnapshotLine line = s.InsertionPoint.Position.GetContainingLine();
                ITextSnapshotLine previous = line.LineNumber > 0 ? line.Snapshot.GetLineFromLineNumber(line.LineNumber - 1) : line;
                return new VirtualSnapshotPoint(FirstNonBlank(previous.Start, previous.End));
            });
        }

        public void MoveToTopOfView(bool extendSelection) {
            ITextViewLine line = view.TextViewLines.FirstVisibleLine;
            if (line.VisibilityState == VisibilityState.PartiallyVisible && line.Top < view.ViewportTop) {
                line = NextVisible(line) ?? line;
            }
            MoveCaret(line, CaretX(), extendSelection);
        }

        public void MoveToBottomOfView(bool extendSelection) {
            ITextViewLine line = view.TextViewLines.LastVisibleLine;
            if (line.VisibilityState == VisibilityState.PartiallyVisible && line.Bottom > view.ViewportBottom) {
                line = PreviousVisible(line) ?? line;
            }
            MoveCaret(line, CaretX(), extendSelection);
        }

        public void MoveCaret(ITextViewLine textLine, double horizontalOffset, bool extendSelection) {
            Requires.NotNull(textLine, nameof(textLine));
            VirtualSnapshotPoint point = textLine.GetInsertionBufferPositionFromXCoordinate(horizontalOffset);
            if (!UseVirtualSpace) {
                point = new VirtualSnapshotPoint(point.Position);
            }
            Broker.ClearSecondarySelections();
            Broker.PerformActionOnAllSelections(t => t.MoveTo(point, extendSelection, PositionAffinity.Successor));
            view.Caret.EnsureVisible();
        }

        public void PageUp(bool extendSelection) => Page(ScrollDirection.Up, extendSelection);

        public void PageDown(bool extendSelection) => Page(ScrollDirection.Down, extendSelection);

        public void GotoLine(int lineNumber) {
            Requires.Range(lineNumber >= 0 && lineNumber < Snapshot.LineCount, nameof(lineNumber));
            ITextSnapshotLine line = Snapshot.GetLineFromLineNumber(lineNumber);
            Broker.SetSelection(new Selection(FirstNonBlank(line.Start, line.End)));
            view.ViewScroller.EnsureSpanVisible(new SnapshotSpan(line.Start, 0), EnsureSpanVisibleOptions.AlwaysCenter);
        }

        public void MoveCurrentLineToTop() {
            ITextViewLine line = view.Caret.ContainingTextViewLine;
            view.DisplayTextLineContainingBufferPosition(line.Start, 0, ViewRelativePosition.Top);
        }

        public void MoveCurrentLineToBottom() {
            ITextViewLine line = view.Caret.ContainingTextViewLine;
            view.DisplayTextLineContainingBufferPosition(line.Start, 0, ViewRelativePosition.Bottom);
        }

        // ---------------------------------------------------------------------------------------------- selecting

        public void SelectAll() {
            ITextSnapshot snapshot = Snapshot;
            SnapshotSpan all = new(snapshot, 0, snapshot.Length);
            Broker.SetSelection(new Selection(all, isReversed: false));
        }

        public void SelectAndMoveCaret(VirtualSnapshotPoint anchorPoint, VirtualSnapshotPoint activePoint) {
            SelectAndMoveCaret(anchorPoint, activePoint, TextSelectionMode.Stream, EnsureSpanVisibleOptions.MinimumScroll);
        }

        public void SelectAndMoveCaret(VirtualSnapshotPoint anchorPoint, VirtualSnapshotPoint activePoint, TextSelectionMode selectionMode) {
            SelectAndMoveCaret(anchorPoint, activePoint, selectionMode, EnsureSpanVisibleOptions.MinimumScroll);
        }

        public void SelectAndMoveCaret(VirtualSnapshotPoint anchorPoint, VirtualSnapshotPoint activePoint, TextSelectionMode selectionMode, EnsureSpanVisibleOptions? scrollOptions) {
            anchorPoint = anchorPoint.TranslateTo(Snapshot);
            activePoint = activePoint.TranslateTo(Snapshot);
            Selection selection = new(activePoint, anchorPoint, activePoint, PositionAffinity.Successor);
            if (selectionMode == TextSelectionMode.Box) {
                Broker.SetBoxSelection(selection);
            } else {
                Broker.SetSelection(selection);
            }
            if (scrollOptions.HasValue) {
                VirtualSnapshotSpan span = anchorPoint < activePoint ? new VirtualSnapshotSpan(anchorPoint, activePoint) : new VirtualSnapshotSpan(activePoint, anchorPoint);
                EnsureSpanVisibleOptions options = scrollOptions.Value;
                if (activePoint < anchorPoint) {
                    options |= EnsureSpanVisibleOptions.ShowStart;
                } else {
                    options &= ~EnsureSpanVisibleOptions.ShowStart;
                }
                view.ViewScroller.EnsureSpanVisible(span, options);
            }
        }

        public void SelectCurrentWord() => Move(PredefinedSelectionTransformations.SelectCurrentWord);

        public void SelectEnclosing() => SelectWithNavigator(n => n.GetSpanOfEnclosing, false);

        public void SelectFirstChild() => SelectWithNavigator(n => n.GetSpanOfFirstChild, false);

        public void SelectNextSibling(bool extendSelection) => SelectWithNavigator(n => n.GetSpanOfNextSibling, extendSelection);

        public void SelectPreviousSibling(bool extendSelection) => SelectWithNavigator(n => n.GetSpanOfPreviousSibling, extendSelection);

        public void SelectLine(ITextViewLine viewLine, bool extendSelection) {
            Requires.NotNull(viewLine, nameof(viewLine));
            if (extendSelection && !view.Selection.IsEmpty) {
                VirtualSnapshotPoint anchor = view.Selection.AnchorPoint;
                bool down = viewLine.Start >= anchor.Position;
                VirtualSnapshotPoint active = new(down ? viewLine.EndIncludingLineBreak : viewLine.Start);
                ITextViewLine anchorLine = view.GetTextViewLineContainingBufferPosition(anchor.Position);
                anchor = new VirtualSnapshotPoint(down ? anchorLine.Start : anchorLine.EndIncludingLineBreak);
                SelectAndMoveCaret(anchor, active);
                return;
            }
            SelectAndMoveCaret(new VirtualSnapshotPoint(viewLine.Start), new VirtualSnapshotPoint(viewLine.EndIncludingLineBreak));
        }

        public void ExtendSelection(int newEnd) {
            Requires.Range(newEnd >= 0 && newEnd <= Snapshot.Length, nameof(newEnd));
            VirtualSnapshotPoint anchor = view.Selection.IsEmpty ? view.Caret.Position.VirtualBufferPosition : view.Selection.AnchorPoint;
            SelectAndMoveCaret(anchor, new VirtualSnapshotPoint(Snapshot, newEnd));
        }

        public void ResetSelection() {
            Broker.ClearSecondarySelections();
            Broker.PerformActionOnAllSelections(PredefinedSelectionTransformations.ClearSelection);
        }

        public void SwapCaretAndAnchor() {
            Broker.PerformActionOnAllSelections(t => {
                Selection s = t.Selection;
                t.MoveTo(s.ActivePoint, s.AnchorPoint, s.AnchorPoint, PositionAffinity.Successor);
            });
            view.Caret.EnsureVisible();
        }

        // ---------------------------------------------------------------------------------------------- scrolling

        public void ScrollUpAndMoveCaretIfNecessary() => ScrollAndKeepCaret(ScrollDirection.Up);

        public void ScrollDownAndMoveCaretIfNecessary() => ScrollAndKeepCaret(ScrollDirection.Down);

        public void ScrollPageUp() => view.ViewScroller.ScrollViewportVerticallyByPage(ScrollDirection.Up);

        public void ScrollPageDown() => view.ViewScroller.ScrollViewportVerticallyByPage(ScrollDirection.Down);

        public void ScrollColumnLeft() => view.ViewScroller.ScrollViewportHorizontallyByPixels(-ColumnWidth());

        public void ScrollColumnRight() => view.ViewScroller.ScrollViewportHorizontallyByPixels(ColumnWidth());

        public void ScrollLineTop() => MoveCurrentLineToTop();

        public void ScrollLineBottom() => MoveCurrentLineToBottom();

        public void ScrollLineCenter() {
            ITextViewLine line = view.Caret.ContainingTextViewLine;
            view.DisplayTextLineContainingBufferPosition(line.Start, (view.ViewportHeight - line.Height) / 2, ViewRelativePosition.Top);
        }

        public void ZoomIn() => ZoomTo(Zoom * 1.1);

        public void ZoomOut() => ZoomTo(Zoom / 1.1);

        public void ZoomTo(double zoomLevel) {
            if (view is TextViewBase ours) {
                ours.ZoomLevel = zoomLevel;
            }
        }

        double Zoom => view is TextViewBase ours ? ours.ZoomLevel : 100;

        // ---------------------------------------------------------------------------------------------- helpers

        /// <summary>
        /// What an edit does to one selection: the text to put in place of a span, and where the caret goes.
        /// </summary>
        readonly struct Plan {
            public Plan(Span span, string text, int caretOffset, bool select = false) {
                Span = span;
                Text = text;
                CaretOffset = caretOffset;
                Select = select;
                Target = null;
            }

            Plan(VirtualSnapshotPoint target) {
                Span = default;
                Text = null;
                CaretOffset = 0;
                Select = false;
                Target = target;
            }

            public Span Span { get; }

            /// <summary>
            /// Gets the new text, or <see langword="null"/> when the plan only moves the caret.
            /// </summary>
            public string? Text { get; }

            /// <summary>
            /// Gets where the caret goes in the new text: an offset from its start, -1 for its end, or -2 to stay where it was.
            /// </summary>
            public int CaretOffset { get; }

            /// <summary>
            /// Gets whether to select the new text.
            /// </summary>
            public bool Select { get; }

            public VirtualSnapshotPoint? Target { get; }

            public static Plan MoveOnly(VirtualSnapshotPoint target) => new(target);
        }

        bool InsertText(string text, bool typing) {
            Span? replace = provisional?.GetSpan(Snapshot).Span;
            if (replace.HasValue) {
                provisional = null;
                view.ProvisionalTextHighlight = null;
            }
            bool overwrite = typing && view.Options.IsOverwriteModeEnabled();
            return EditAll(typing ? TypingDescription : "Insert text", s => {
                if (replace.HasValue && s == Broker.PrimarySelection) {
                    return new Plan(replace.Value, text, -1);
                }
                Span span = s.Extent.SnapshotSpan.Span;
                string prefix = GetWhitespaceForVirtualSpace(s.Start);
                if (overwrite && s.IsEmpty && !s.InsertionPoint.IsInVirtualSpace) {
                    SnapshotPoint at = s.InsertionPoint.Position;
                    SnapshotPoint end = at;
                    ITextSnapshotLine line = at.GetContainingLine();
                    for (int i = 0; i < text.Length && end < line.End; i++) {
                        end = view.GetTextElementSpan(end).End;
                    }
                    span = Span.FromBounds(at, end);
                }
                return new Plan(span, prefix + text, -1);
            }, typing ? TypingMergePolicy.Instance : null);
        }

        /// <summary>
        /// Edits every selection as <paramref name="plan"/> says, in one edit and undo unit, and puts each caret where its plan says.
        /// </summary>
        bool EditAll(string description, Func<Selection, Plan?> plan, IMergeTextUndoTransactionPolicy? policy) {
            return Transact(description, () => {
                IReadOnlyList<Selection> selections = Broker.AllSelections;
                Selection primary = Broker.PrimarySelection;
                bool wasBox = Broker.IsBoxSelection;
                List<(Selection Selection, Plan? Plan)> plans = selections.Select(s => (s, plan(s))).ToList();
                if (plans.All(p => p.Plan == null)) {
                    return false;
                }
                ITextSnapshot before = Snapshot;
                ITextSnapshot after = before;
                List<(Selection Selection, Plan? Plan)> applied = new();
                if (plans.Any(p => p.Plan?.Text != null)) {
                    using ITextEdit edit = Buffer.CreateEdit();
                    int lastEnd = -1;
                    foreach ((Selection selection, Plan? p) in plans.OrderBy(p => p.Plan?.Span.Start ?? -1)) {
                        if (p?.Text != null) {
                            if (p.Value.Span.Start < lastEnd || !edit.Replace(p.Value.Span, p.Value.Text)) {
                                if (p.Value.Span.Start >= lastEnd) {
                                    edit.Cancel();
                                    return false;
                                }
                                applied.Add((selection, null));
                                continue;
                            }
                            lastEnd = p.Value.Span.End;
                        }
                        applied.Add((selection, p));
                    }
                    before = edit.Snapshot;
                    after = edit.Apply();
                    if (edit.Canceled) {
                        return false;
                    }
                } else {
                    applied = plans;
                }
                List<Selection> carets = new(applied.Count);
                int primaryIndex = 0;
                foreach ((Selection selection, Plan? p) in applied) {
                    Selection result;
                    if (p == null) {
                        result = Broker.TransformSelection(selection, PredefinedSelectionTransformations.ClearSelection);
                        result = new Selection(result.InsertionPoint.TranslateTo(Snapshot));
                    } else if (p.Value.Target.HasValue) {
                        result = new Selection(p.Value.Target.Value.TranslateTo(Snapshot));
                    } else if (p.Value.CaretOffset == -2) {
                        result = new Selection(selection.InsertionPoint.TranslateTo(after, PointTrackingMode.Positive).TranslateTo(Snapshot));
                    } else {
                        string text = p.Value.Text!;
                        SnapshotPoint start = new SnapshotPoint(before, p.Value.Span.Start).TranslateTo(after, PointTrackingMode.Negative);
                        if (p.Value.Span.Length == 0 && text.Length > 0) {
                            // Another selection's insertion at the same position comes first.
                            start = new SnapshotPoint(before, p.Value.Span.Start).TranslateTo(after, PointTrackingMode.Positive) - text.Length;
                        }
                        int offset = p.Value.CaretOffset < 0 ? text.Length : Math.Min(p.Value.CaretOffset, text.Length);
                        SnapshotPoint caret = Translate(new SnapshotPoint(after, Math.Min(after.Length, start.Position + offset)));
                        result = p.Value.Select
                            ? new Selection(new SnapshotSpan(Translate(new SnapshotPoint(after, start.Position)), caret), false)
                            : new Selection(caret);
                    }
                    if (selection == primary) {
                        primaryIndex = carets.Count;
                    }
                    carets.Add(result);
                }
                if (wasBox && carets.Count > 1) {
                    Selection first = carets[0];
                    Selection last = carets[carets.Count - 1];
                    bool up = primaryIndex == 0;
                    Broker.SetBoxSelection(up ? new Selection(first.InsertionPoint, last.InsertionPoint, first.InsertionPoint, PositionAffinity.Successor) : new Selection(last.InsertionPoint, first.InsertionPoint, last.InsertionPoint, PositionAffinity.Successor));
                } else {
                    SetCarets(carets, primaryIndex);
                }
                return true;
            }, policy);
        }

        /// <summary>
        /// Edits the lines that the selections cover (all but a last line the selection only reaches the start of),
        /// replacing the first characters of each line as <paramref name="change"/> says; then reselects the lines.
        /// </summary>
        bool EditLines(string description, Func<ITextSnapshotLine, (int Length, string Text)?> change) {
            return Transact(description, () => {
                ITextSnapshot snapshot = Snapshot;
                SortedSet<int> numbers = new();
                foreach (Selection s in Broker.AllSelections) {
                    int first = s.Start.Position.GetContainingLine().LineNumber;
                    ITextSnapshotLine lastLine = s.End.Position.GetContainingLine();
                    int last = lastLine.LineNumber;
                    if (last > first && s.End.Position == lastLine.Start) {
                        last--;
                    }
                    for (int i = first; i <= last; i++) {
                        numbers.Add(i);
                    }
                }
                IReadOnlyList<Selection> selections = Broker.AllSelections;
                Selection primary = Broker.PrimarySelection;
                using ITextEdit edit = Buffer.CreateEdit();
                foreach (int number in numbers) {
                    ITextSnapshotLine line = snapshot.GetLineFromLineNumber(number);
                    (int Length, string Text)? replacement = change(line);
                    if (replacement.HasValue) {
                        edit.Replace(new Span(line.Start, replacement.Value.Length), replacement.Value.Text);
                    }
                }
                if (!edit.HasEffectiveChanges) {
                    edit.Cancel();
                    return false;
                }
                ITextSnapshot after = edit.Apply();
                if (edit.Canceled) {
                    return false;
                }
                List<Selection> moved = new();
                int primaryIndex = 0;
                foreach (Selection s in selections) {
                    if (s == primary) {
                        primaryIndex = moved.Count;
                    }
                    if (s.IsEmpty) {
                        moved.Add(new Selection(Translate(s.InsertionPoint.Position.TranslateTo(after, PointTrackingMode.Positive))));
                        continue;
                    }
                    ITextSnapshotLine startLine = s.Start.Position.TranslateTo(after, PointTrackingMode.Negative).GetContainingLine();
                    SnapshotPoint start = s.Start.Position == s.Start.Position.GetContainingLine().Start ? startLine.Start : s.Start.Position.TranslateTo(after, PointTrackingMode.Positive);
                    SnapshotPoint end = s.End.Position.TranslateTo(after, PointTrackingMode.Positive);
                    moved.Add(new Selection(new SnapshotSpan(Translate(start), Translate(end)), s.IsReversed));
                }
                SetCarets(moved, primaryIndex);
                return true;
            }, null);
        }

        bool ChangeCase(string description, Func<string, string> convert) {
            return EditAll(description, s => {
                if (s.IsEmpty) {
                    SnapshotPoint at = s.InsertionPoint.Position;
                    if (at >= at.GetContainingLine().End) {
                        return null;
                    }
                    SnapshotSpan element = view.GetTextElementSpan(at);
                    return new Plan(element.Span, convert(element.GetText()), -1);
                }
                SnapshotSpan span = s.Extent.SnapshotSpan;
                return new Plan(span.Span, convert(span.GetText()), s.IsReversed ? 0 : -1, select: true);
            }, null);
        }

        bool MoveSelectedLines(int direction) {
            return Transact(direction < 0 ? "Move selected lines up" : "Move selected lines down", () => {
                ITextSnapshot snapshot = Snapshot;
                Selection primary = Broker.PrimarySelection;
                IReadOnlyList<Selection> selections = Broker.AllSelections;
                int first = selections.Min(s => s.Start.Position.GetContainingLine().LineNumber);
                int last = selections.Max(s => {
                    ITextSnapshotLine line = s.End.Position.GetContainingLine();
                    return line.LineNumber > s.Start.Position.GetContainingLine().LineNumber && s.End.Position == line.Start ? line.LineNumber - 1 : line.LineNumber;
                });
                if ((direction < 0 && first == 0) || (direction > 0 && last >= snapshot.LineCount - 1)) {
                    return false;
                }
                ITextSnapshotLine firstLine = snapshot.GetLineFromLineNumber(first);
                ITextSnapshotLine lastLine = snapshot.GetLineFromLineNumber(last);
                ITextSnapshotLine other = snapshot.GetLineFromLineNumber(direction < 0 ? first - 1 : last + 1);
                string block = new SnapshotSpan(firstLine.Start, lastLine.End).GetText();
                string blockBreak = lastLine.GetLineBreakText();
                string otherText = other.GetText();
                string otherBreak = other.GetLineBreakText();
                string text;
                Span span;
                int shift;
                if (direction < 0) {
                    span = Span.FromBounds(other.Start, lastLine.End);
                    // The block's own last break goes between the block and the moved-down line.
                    text = block + otherBreak + otherText;
                    shift = -(other.LengthIncludingLineBreak);
                } else {
                    span = Span.FromBounds(firstLine.Start, other.End);
                    text = otherText + (blockBreak.Length > 0 ? blockBreak : NewLine()) + block;
                    shift = otherText.Length + (blockBreak.Length > 0 ? blockBreak.Length : NewLine().Length);
                }
                using ITextEdit edit = Buffer.CreateEdit();
                if (!edit.Replace(span, text)) {
                    edit.Cancel();
                    return false;
                }
                ITextSnapshot after = edit.Apply();
                if (edit.Canceled) {
                    return false;
                }
                List<Selection> moved = new();
                int primaryIndex = 0;
                foreach (Selection s in selections) {
                    if (s == primary) {
                        primaryIndex = moved.Count;
                    }
                    VirtualSnapshotPoint Shift(VirtualSnapshotPoint p) => new(Translate(new SnapshotPoint(after, Math.Max(0, Math.Min(after.Length, p.Position.Position + shift)))), p.VirtualSpaces);
                    moved.Add(new Selection(Shift(s.InsertionPoint), Shift(s.AnchorPoint), Shift(s.ActivePoint), s.InsertionPointAffinity));
                }
                SetCarets(moved, primaryIndex);
                return true;
            }, null);
        }

        bool DeleteSelections() {
            IReadOnlyList<Selection> selections = Broker.AllSelections;
            Selection primary = Broker.PrimarySelection;
            using ITextEdit edit = Buffer.CreateEdit();
            foreach (Selection s in selections) {
                if (!s.IsEmpty && !edit.Delete(s.Extent.SnapshotSpan.Span)) {
                    edit.Cancel();
                    return false;
                }
            }
            ITextSnapshot after = edit.HasEffectiveChanges ? edit.Apply() : edit.Snapshot;
            if (!edit.HasEffectiveChanges) {
                edit.Cancel();
            }
            if (edit.Canceled && edit.HasEffectiveChanges) {
                return false;
            }
            bool box = Broker.IsBoxSelection;
            List<Selection> carets = new();
            int primaryIndex = 0;
            foreach (Selection s in selections) {
                if (s == primary) {
                    primaryIndex = carets.Count;
                }
                VirtualSnapshotPoint start = s.Start.TranslateTo(after, PointTrackingMode.Negative);
                carets.Add(new Selection(new VirtualSnapshotPoint(Translate(start.Position), box ? start.VirtualSpaces : 0)));
            }
            if (box && carets.Count > 1) {
                Selection first = carets[0];
                Selection last = carets[carets.Count - 1];
                bool up = primaryIndex == 0;
                Broker.SetBoxSelection(up ? new Selection(first.InsertionPoint, last.InsertionPoint, first.InsertionPoint, PositionAffinity.Successor) : new Selection(last.InsertionPoint, first.InsertionPoint, last.InsertionPoint, PositionAffinity.Successor));
            } else {
                SetCarets(carets, primaryIndex);
            }
            return true;
        }

        /// <summary>
        /// Runs an edit in an undo transaction that puts back the selections on undo and redo.
        /// </summary>
        bool Transact(string description, Func<bool> action, IMergeTextUndoTransactionPolicy? policy) {
            ITextUndoHistory? history = factory.GetUndoHistory(Buffer);
            if (history == null) {
                bool done = action();
                if (done) {
                    view.Caret.EnsureVisible();
                }
                return done;
            }
            using ITextUndoTransaction transaction = history.CreateTransaction(description);
            if (policy != null) {
                transaction.MergePolicy = policy;
            }
            AddBeforeTextBufferChangePrimitive();
            bool result = action();
            if (!result) {
                transaction.Cancel();
                return false;
            }
            AddAfterTextBufferChangePrimitive();
            transaction.Complete();
            view.Caret.EnsureVisible();
            return true;
        }

        void SetCarets(IReadOnlyList<Selection> selections, int primaryIndex) {
            if (selections.Count == 0) {
                return;
            }
            List<Selection> others = selections.Where((s, i) => i != primaryIndex).ToList();
            Broker.SetSelectionRange(others, selections[Math.Min(primaryIndex, selections.Count - 1)]);
        }

        SnapshotPoint Translate(SnapshotPoint point) => point.Snapshot == Snapshot ? point : point.TranslateTo(Snapshot, PointTrackingMode.Positive);

        void Move(PredefinedSelectionTransformations transformation) {
            Broker.PerformActionOnAllSelections(transformation);
            view.Caret.EnsureVisible();
        }

        void MoveEach(bool extendSelection, Func<Selection, VirtualSnapshotPoint> target) {
            Broker.PerformActionOnAllSelections(t => t.MoveTo(target(t.Selection), extendSelection, PositionAffinity.Successor));
            view.Caret.EnsureVisible();
        }

        void Page(ScrollDirection direction, bool extendSelection) {
            double caretOffset = view.Caret.Top - view.ViewportTop;
            bool scrolled = view.ViewScroller.ScrollViewportVerticallyByPage(direction);
            if (!scrolled) {
                if (direction == ScrollDirection.Up) {
                    MoveToStartOfDocument(extendSelection);
                } else {
                    MoveToEndOfDocument(extendSelection);
                }
                return;
            }
            ITextViewLine? line = view.TextViewLines.GetTextViewLineContainingYCoordinate(view.ViewportTop + Math.Max(0, caretOffset) + 0.5)
                ?? (direction == ScrollDirection.Up ? view.TextViewLines.FirstVisibleLine : view.TextViewLines.LastVisibleLine);
            double x = CaretX();
            Broker.ClearSecondarySelections();
            VirtualSnapshotPoint point = line.GetInsertionBufferPositionFromXCoordinate(x);
            if (!UseVirtualSpace) {
                point = new VirtualSnapshotPoint(point.Position);
            }
            Broker.PerformActionOnAllSelections(t => t.MoveTo(point, extendSelection, PositionAffinity.Successor));
        }

        void ScrollAndKeepCaret(ScrollDirection direction) {
            view.ViewScroller.ScrollViewportVerticallyByLine(direction);
            ITextViewLine caretLine = view.Caret.ContainingTextViewLine;
            if (caretLine.VisibilityState == VisibilityState.FullyVisible) {
                return;
            }
            ITextViewLine? target = direction == ScrollDirection.Down ? view.TextViewLines.FirstVisibleLine : view.TextViewLines.LastVisibleLine;
            if (target.VisibilityState == VisibilityState.PartiallyVisible) {
                target = (direction == ScrollDirection.Down ? NextVisible(target) : PreviousVisible(target)) ?? target;
            }
            VirtualSnapshotPoint point = target.GetInsertionBufferPositionFromXCoordinate(CaretX());
            if (!UseVirtualSpace) {
                point = new VirtualSnapshotPoint(point.Position);
            }
            Broker.PerformActionOnAllSelections(t => t.MoveTo(point, false, PositionAffinity.Successor));
        }

        ITextViewLine? NextVisible(ITextViewLine line) {
            int index = view.TextViewLines.GetIndexOfTextLine(line);
            return index >= 0 && index + 1 < view.TextViewLines.Count ? view.TextViewLines[index + 1] : null;
        }

        ITextViewLine? PreviousVisible(ITextViewLine line) {
            int index = view.TextViewLines.GetIndexOfTextLine(line);
            return index > 0 ? view.TextViewLines[index - 1] : null;
        }

        double CaretX() {
            if (Broker.TryGetSelectionPresentationProperties(Broker.PrimarySelection, out AbstractSelectionPresentationProperties properties)) {
                return properties.PreferredXCoordinate;
            }
            return view.Caret.Left;
        }

        double ColumnWidth() => view is TextViewBase ours ? ours.Metrics.CharWidth : 8;

        void SelectWithNavigator(Func<ITextStructureNavigator, Func<SnapshotSpan, SnapshotSpan>> pick, bool extend) {
            ITextStructureNavigator navigator = NavigatorFor();
            SnapshotSpan current = view.Selection.StreamSelectionSpan.SnapshotSpan;
            SnapshotSpan target = pick(navigator)(current);
            if (extend) {
                target = new SnapshotSpan(current.Start < target.Start ? current.Start : target.Start, current.End > target.End ? current.End : target.End);
            }
            bool reversed = target.Start < current.Start && !extend;
            SelectAndMoveCaret(new VirtualSnapshotPoint(reversed ? target.End : target.Start), new VirtualSnapshotPoint(reversed ? target.Start : target.End));
        }

        ITextStructureNavigator NavigatorFor() => view is TextViewBase ours ? ours.TextStructureNavigator : factory.NavigatorSelector.GetTextStructureNavigator(Buffer);

        SnapshotSpan FullLines(Selection s) {
            ITextSnapshotLine first = s.Start.Position.GetContainingLine();
            ITextSnapshotLine last = s.End.Position.GetContainingLine();
            if (last.LineNumber > first.LineNumber && s.End.Position == last.Start && !s.IsEmpty) {
                last = last.Snapshot.GetLineFromLineNumber(last.LineNumber - 1);
            }
            if (last.LineBreakLength == 0 && first.LineNumber > 0) {
                // The last line has no break of its own: take the one before the first line.
                return new SnapshotSpan(first.Snapshot.GetLineFromLineNumber(first.LineNumber - 1).End, last.End);
            }
            return new SnapshotSpan(first.Start, last.EndIncludingLineBreak);
        }

        bool SpansLines() {
            return Broker.AllSelections.Any(s => !s.IsEmpty && s.Start.Position.GetContainingLine().LineNumber != s.End.Position.GetContainingLine().LineNumber);
        }

        bool IsReadOnlyAtCarets() {
            return Broker.AllSelections.Any(s => Buffer.IsReadOnly(s.Extent.SnapshotSpan.Span));
        }

        /// <summary>
        /// Gets the indentation to start a new line after the text before <paramref name="at"/> on <paramref name="line"/>.
        /// </summary>
        string IndentationFor(ITextSnapshotLine line, VirtualSnapshotPoint at) {
            IndentingStyle style = OptionValue(DefaultOptions.IndentStyleId, IndentingStyle.Smart);
            if (style == IndentingStyle.None) {
                return string.Empty;
            }
            if (style == IndentingStyle.Smart && factory.SmartIndentation != null) {
                // Ask about the line as it will be once the break is in: guess with the line after this one.
                int? desired = null;
                if (line.LineNumber + 1 < line.Snapshot.LineCount) {
                    desired = factory.SmartIndentation.GetDesiredIndentation(view, line.Snapshot.GetLineFromLineNumber(line.LineNumber + 1));
                }
                if (desired.HasValue) {
                    return Whitespace(0, desired.Value);
                }
            }
            string leading = Leading(line);
            int column = Columns(leading, 0);
            int caretColumn = Column(at);
            return Whitespace(0, Math.Min(column, caretColumn));
        }

        string NewLine(ITextSnapshotLine? line = null) {
            if (OptionValue(DefaultOptions.ReplicateNewLineCharacterOptionId, true)) {
                ITextSnapshot snapshot = Snapshot;
                if (line != null && line.LineBreakLength > 0) {
                    return line.GetLineBreakText();
                }
                if (line != null && line.LineNumber > 0) {
                    ITextSnapshotLine previous = snapshot.GetLineFromLineNumber(line.LineNumber - 1);
                    if (previous.LineBreakLength > 0) {
                        return previous.GetLineBreakText();
                    }
                }
                if (snapshot.LineCount > 1) {
                    return snapshot.GetLineFromLineNumber(0).GetLineBreakText();
                }
            }
            return OptionValue(DefaultOptions.NewLineCharacterOptionId, Environment.NewLine);
        }

        /// <summary>
        /// Gets the column of a point, expanding tabs; virtual space counts.
        /// </summary>
        int Column(VirtualSnapshotPoint point) {
            ITextSnapshotLine line = point.Position.GetContainingLine();
            return Columns(new SnapshotSpan(line.Start, point.Position).GetText(), 0) + point.VirtualSpaces;
        }

        int Columns(string text, int startColumn) {
            int column = startColumn;
            foreach (char c in text) {
                column += c == '\t' ? TabSize - (column % TabSize) : 1;
            }
            return column - startColumn;
        }

        /// <summary>
        /// Gets the whitespace that goes from one column to another, with tabs unless the options say spaces.
        /// </summary>
        string Whitespace(int fromColumn, int toColumn, bool forceTabs = false) {
            if (toColumn <= fromColumn) {
                return string.Empty;
            }
            if (InsertSpaces && !forceTabs) {
                return new string(' ', toColumn - fromColumn);
            }
            StringBuilder result = new();
            int column = fromColumn;
            while (true) {
                int nextStop = ((column / TabSize) + 1) * TabSize;
                if (nextStop > toColumn) {
                    break;
                }
                result.Append('\t');
                column = nextStop;
            }
            result.Append(' ', toColumn - column);
            return result.ToString();
        }

        /// <summary>
        /// Gets the point of a line at a column, and the spaces to add when the line is shorter.
        /// </summary>
        (SnapshotPoint Point, string Pad) PointAtColumn(ITextSnapshotLine line, int column) {
            string text = line.GetText();
            int current = 0;
            for (int i = 0; i < text.Length; i++) {
                int width = text[i] == '\t' ? TabSize - (current % TabSize) : 1;
                if (current + width > column) {
                    return (line.Start + i, string.Empty);
                }
                current += width;
                if (current == column) {
                    return (line.Start + i + 1, string.Empty);
                }
            }
            return (line.End, Whitespace(current, column));
        }

        static string Leading(ITextSnapshotLine line) {
            string text = line.GetText();
            int i = 0;
            while (i < text.Length && IsBlankChar(text[i])) {
                i++;
            }
            return text.Substring(0, i);
        }

        static SnapshotPoint FirstNonBlank(SnapshotPoint start, SnapshotPoint end) {
            SnapshotPoint p = start;
            while (p < end && IsBlankChar(p.GetChar())) {
                p += 1;
            }
            return p;
        }

        static bool IsBlank(ITextSnapshotLine line) => line.GetText().All(IsBlankChar);

        static bool IsBlankChar(char c) => c == ' ' || c == '\t' || (char.IsWhiteSpace(c) && c != '\r' && c != '\n' && c != (char)0x2028 && c != (char)0x2029 && c != (char)0x85);

        T OptionValue<T>(EditorOptionKey<T> key, T fallback) {
            try {
                return view.Options.GetOptionValue(key);
            } catch (ArgumentException) {
                return fallback;
            } catch (InvalidOperationException) {
                return fallback;
            }
        }
    }
}
