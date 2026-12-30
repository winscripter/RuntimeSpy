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

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Formatting;
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Text.Outlining;
using RuntimeSpy.Text.Commanding;
using RuntimeSpy.Text.Editor;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace RuntimeSpy.Text.Razor {
    /// <summary>
    /// A text view shown with CodeMirror 5.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The view is the source of truth. CodeMirror's document holds the same lines as the view's edit buffer,
    /// and positions pass between them as line numbers and columns. Keys and typing go to the view through
    /// synchronous calls, run as commands, and the call returns what CodeMirror must do to catch up: edits,
    /// selections, scrolling, the marks that color classified text, and the folds of collapsed regions.
    /// Changes the view makes on its own, such as an edit of the buffer by other code, are sent right after.
    /// </para>
    /// <para>
    /// The view needs Blazor WebAssembly, whose calls from JavaScript to .NET can be synchronous. Show it with
    /// <see cref="CodeMirrorEditor"/>; it can be shown by one editor at a time, and lives on after the editor
    /// is removed until it is closed.
    /// </para>
    /// </remarks>
    public sealed class CodeMirrorTextView : TextViewBase {
        const int MarkMarginLines = 20;
        readonly TextEditorHost host;
        readonly List<JsonObject> outbox = new();
        readonly IClassifier classifier;
        readonly IOutliningManager? outlining;
        readonly ITextUndoHistory? history;
        IJSObjectReference? handle;
        DotNetObjectReference<CodeMirrorBridge>? bridgeReference;
        ITextSnapshot? composeBase;
        bool inCall;
        bool flushScheduled;
        bool selectionDirty = true;
        bool marksDirty = true;
        bool foldsDirty = true;

        internal CodeMirrorTextView(TextEditorHost host, TextViewServices services, ITextViewModel viewModel, ITextViewRoleSet roles, IEditorOptions? parentOptions)
            : base(services, viewModel, roles, parentOptions) {
            this.host = host;
            Operations = host.Operations.GetEditorOperations(this);
            history = host.UndoProvider?.GetTextBufferUndoManager(TextBuffer).TextBufferUndoHistory;
            Router = new EditorCommandRouter(this, host.Commands.GetService(this), Operations, history);
            classifier = host.Classifiers.GetClassifier(this);
            outlining = host.Outlining.GetOutliningManager(this);

            TextBuffer.Changed += OnTextBufferChanged;
            MultiSelectionBroker.MultiSelectionSessionChanged += OnSelectionsChanged;
            LayoutChanged += OnLayoutChanged;
            classifier.ClassificationChanged += OnClassificationChanged;
            Options.OptionChanged += OnOptionChanged;
            if (outlining != null) {
                outlining.RegionsChanged += OnRegionsChanged;
                outlining.RegionsCollapsed += OnRegionsCollapsed;
                outlining.RegionsExpanded += OnRegionsExpanded;
            }
            if (host.Clipboard is InMemoryEditorClipboard clipboard) {
                clipboard.Changed += OnClipboardChanged;
            }
        }

        /// <summary>
        /// Gets the editor operations of the view.
        /// </summary>
        public IEditorOperations Operations { get; }

        /// <summary>
        /// Gets the router that turns keys and typing into commands.
        /// </summary>
        public EditorCommandRouter Router { get; }

        /// <summary>
        /// Gets the outlining manager of the view, if it can fold text.
        /// </summary>
        public IOutliningManager? OutliningManager => outlining;

        /// <summary>
        /// Gets whether an editor shows the view.
        /// </summary>
        public bool IsConnected => handle != null;

        /// <summary>
        /// Gets or sets what sees each key before the editor's commands: it returns <see langword="true"/> for a key it
        /// handled, such as Ctrl+S for the host's Save. It runs during the key press, so it must not wait.
        /// </summary>
        public Func<EditorKey, bool>? KeyPreview { get; set; }

        /// <summary>
        /// Gets or sets the CodeMirror mode that colors the text where no classifier does, such as <c>text/x-csharp</c>.
        /// </summary>
        public string FallbackMode { get; set; } = "text/plain";

        /// <summary>
        /// Shows the view in an element, with the module of <c>codemirror.textview.js</c>.
        /// </summary>
        /// <param name="module">The module.</param>
        /// <param name="element">The element.</param>
        /// <returns>A task that completes when CodeMirror shows the view.</returns>
        public async Task ConnectAsync(IJSObjectReference module, ElementReference element) {
            ArgumentNullException.ThrowIfNull(module);
            if (IsClosed) {
                throw new InvalidOperationException("The text view is closed.");
            }
            if (handle != null) {
                throw new InvalidOperationException("The text view is already shown by an editor.");
            }
            bridgeReference = DotNetObjectReference.Create(new CodeMirrorBridge(this));
            JsonObject init = new() {
                ["text"] = TextSnapshot.GetText(),
                ["mode"] = FallbackMode,
                ["tabSize"] = TabSizeOption,
                ["readOnly"] = !Roles.Contains(PredefinedTextViewRoles.Editable),
                ["lineNumbers"] = true,
            };
            outbox.Clear();
            handle = await module.InvokeAsync<IJSObjectReference>("create", element, bridgeReference, init.ToJsonString());
            selectionDirty = marksDirty = foldsDirty = true;
            await FlushAsync();
        }

        /// <summary>
        /// Stops showing the view. The view stays open.
        /// </summary>
        /// <returns>A task that completes when CodeMirror is gone.</returns>
        public async Task DisconnectAsync() {
            IJSObjectReference? old = handle;
            handle = null;
            outbox.Clear();
            bridgeReference?.Dispose();
            bridgeReference = null;
            SetAggregateFocus(false);
            if (old != null) {
                try {
                    await old.InvokeVoidAsync("dispose");
                    await old.DisposeAsync();
                } catch (JSDisconnectedException) {
                }
            }
        }

        /// <summary>
        /// Gives the keyboard focus to the view.
        /// </summary>
        public void Focus() {
            Enqueue(new JsonObject { ["t"] = "focus" });
        }

        /// <inheritdoc/>
        protected override void RequestScroll(double left, double top) {
            Enqueue(new JsonObject { ["t"] = "scroll", ["left"] = left, ["top"] = top });
        }

        /// <inheritdoc/>
        protected override void OnZoomLevelChanged() {
            Enqueue(new JsonObject { ["t"] = "zoom", ["level"] = ZoomLevel });
        }

        /// <inheritdoc/>
        protected override void OnClosed() {
            TextBuffer.Changed -= OnTextBufferChanged;
            MultiSelectionBroker.MultiSelectionSessionChanged -= OnSelectionsChanged;
            LayoutChanged -= OnLayoutChanged;
            classifier.ClassificationChanged -= OnClassificationChanged;
            Options.OptionChanged -= OnOptionChanged;
            if (outlining != null) {
                outlining.RegionsChanged -= OnRegionsChanged;
                outlining.RegionsCollapsed -= OnRegionsCollapsed;
                outlining.RegionsExpanded -= OnRegionsExpanded;
            }
            if (host.Clipboard is InMemoryEditorClipboard clipboard) {
                clipboard.Changed -= OnClipboardChanged;
            }
            _ = DisconnectAsync();
        }

        // ------------------------------------------------------------------------------------- calls from CodeMirror

        internal string Call(Func<bool> action) {
            bool handled = false;
            inCall = true;
            try {
                if (!IsClosed) {
                    handled = action();
                }
            } catch (Exception e) {
                Services.ErrorHandler.HandleError(this, e);
            } finally {
                inCall = false;
            }
            JsonObject result = new() { ["handled"] = handled, ["ops"] = TakeOps() };
            return result.ToJsonString();
        }

        internal bool OnKey(string key, int modifiers) {
            EditorKey editorKey = new(key, (EditorModifiers)modifiers);
            if (KeyPreview != null && KeyPreview(editorKey)) {
                return true;
            }
            return Router.HandleKey(editorKey);
        }

        internal bool OnType(string text) {
            Router.TypeText(text);
            return true;
        }

        internal bool OnPaste(string text) {
            if (host.Clipboard.Text != text) {
                host.Clipboard.SetText(text, EditorClipboardKind.Stream);
            }
            Router.Execute((v, b) => new Microsoft.VisualStudio.Text.Editor.Commanding.Commands.PasteCommandArgs(v, b), () => Operations.Paste());
            return true;
        }

        internal bool OnCompose(int fromLine, int fromColumn, int toLine, int toColumn, string text) {
            ITextSnapshot snapshot = TextBuffer.CurrentSnapshot;
            SnapshotPoint from = Point(snapshot, fromLine, fromColumn);
            SnapshotPoint to = Point(snapshot, toLine, toColumn);
            if (to < from) {
                (from, to) = (to, from);
            }
            // CodeMirror already shows this edit, and the caret after it.
            composeBase = snapshot;
            try {
                using ITextEdit edit = TextBuffer.CreateEdit();
                edit.Replace(Span.FromBounds(from, to), text);
                ITextSnapshot after = edit.Apply();
                if (!edit.Canceled) {
                    SnapshotPoint caret = new SnapshotPoint(after, from.Position + text.Length).TranslateTo(TextSnapshot, PointTrackingMode.Positive);
                    MultiSelectionBroker.SetSelection(new Selection(caret));
                }
            } finally {
                composeBase = null;
            }
            selectionDirty = false;
            return true;
        }

        internal bool OnSelections(int[] flat, int primaryIndex) {
            if (flat.Length < 4) {
                return false;
            }
            ITextSnapshot snapshot = TextSnapshot;
            List<Selection> selections = new();
            for (int i = 0; i + 3 < flat.Length; i += 4) {
                SnapshotPoint anchor = Point(snapshot, flat[i], flat[i + 1]);
                SnapshotPoint active = Point(snapshot, flat[i + 2], flat[i + 3]);
                selections.Add(new Selection(active, anchor, active, PositionAffinity.Successor));
            }
            int primary = Math.Max(0, Math.Min(primaryIndex, selections.Count - 1));
            Selection main = selections[primary];
            selections.RemoveAt(primary);
            MultiSelectionBroker.SetSelectionRange(selections, main);
            // CodeMirror shows these selections already.
            selectionDirty = false;
            return true;
        }

        internal bool OnViewport(double left, double top, double width, double height, double lineHeight, double charWidth) {
            UpdateMetrics(new TextViewMetrics(lineHeight, charWidth, left, top, width, height));
            return true;
        }

        internal bool OnFocus(bool focused) {
            SetAggregateFocus(focused);
            return true;
        }

        internal bool OnToggleRegion(int line) {
            if (outlining == null || line < 0 || line >= TextSnapshot.LineCount) {
                return false;
            }
            ITextSnapshotLine snapshotLine = TextSnapshot.GetLineFromLineNumber(line);
            ICollapsible? region = outlining.GetAllRegions(snapshotLine.Extent)
                .Where(r => r.Extent.GetStartPoint(TextSnapshot).GetContainingLine().LineNumber == line)
                .OrderByDescending(r => r.Extent.GetSpan(TextSnapshot).Length)
                .FirstOrDefault();
            if (region == null) {
                return false;
            }
            if (region is ICollapsed collapsed) {
                outlining.Expand(collapsed);
            } else {
                outlining.TryCollapse(region);
            }
            return true;
        }

        internal bool OnExpandAt(int line, int column) {
            if (outlining == null) {
                return false;
            }
            SnapshotPoint point = Point(TextSnapshot, line, column);
            ICollapsed? region = outlining.GetCollapsedRegions(new SnapshotSpan(point, 0), true)
                .FirstOrDefault(c => c.Extent.GetStartPoint(TextSnapshot) == point) ?? outlining.GetCollapsedRegions(new SnapshotSpan(point, 0), true).FirstOrDefault();
            if (region == null) {
                return false;
            }
            outlining.Expand(region);
            return true;
        }

        internal bool OnHover(int line, int column) {
            RaiseMouseHover(Point(TextSnapshot, line, column).Position);
            return true;
        }

        // ------------------------------------------------------------------------------------- what CodeMirror must do

        void Enqueue(JsonObject op) {
            if (handle == null || IsClosedSafe()) {
                return;
            }
            outbox.Add(op);
            ScheduleFlush();
        }

        void ScheduleFlush() {
            if (inCall || flushScheduled || handle == null) {
                return;
            }
            flushScheduled = true;
            _ = FlushLaterAsync();
        }

        async Task FlushLaterAsync() {
            // After the code that changed the view is done, on the same synchronization context.
            await Task.Yield();
            await FlushAsync();
        }

        async Task FlushAsync() {
            flushScheduled = false;
            IJSObjectReference? target = handle;
            if (target == null || IsClosed) {
                return;
            }
            JsonArray ops = TakeOps();
            if (ops.Count == 0) {
                return;
            }
            try {
                await target.InvokeVoidAsync("apply", new JsonObject { ["handled"] = true, ["ops"] = ops }.ToJsonString());
            } catch (JSDisconnectedException) {
            } catch (ObjectDisposedException) {
            }
        }

        /// <summary>
        /// Takes the waiting edits, and works out the selections, marks and folds CodeMirror must show.
        /// </summary>
        JsonArray TakeOps() {
            JsonArray ops = new();
            foreach (JsonObject op in outbox) {
                ops.Add(op);
            }
            outbox.Clear();
            if (handle == null || IsClosed) {
                return ops;
            }
            if (foldsDirty) {
                foldsDirty = false;
                ops.Add(FoldsOp());
            }
            if (marksDirty) {
                marksDirty = false;
                ops.Add(MarksOp());
                ops.Add(RegionsOp());
            }
            if (selectionDirty) {
                selectionDirty = false;
                ops.Add(SelectionOp());
            }
            return ops;
        }

        JsonObject SelectionOp() {
            JsonArray ranges = new();
            IReadOnlyList<Selection> all = MultiSelectionBroker.AllSelections;
            Selection primary = MultiSelectionBroker.PrimarySelection;
            int primaryIndex = 0;
            for (int i = 0; i < all.Count; i++) {
                if (all[i] == primary) {
                    primaryIndex = i;
                }
                (int al, int ac) = Position(all[i].AnchorPoint.Position);
                (int hl, int hc) = Position(all[i].ActivePoint.Position);
                ranges.Add(new JsonArray(al, ac, hl, hc));
            }
            return new JsonObject { ["t"] = "sel", ["ranges"] = ranges, ["primary"] = primaryIndex };
        }

        JsonObject MarksOp() {
            JsonArray spans = new();
            (int firstLine, int lastLine) = MarkedLines();
            ITextSnapshot snapshot = TextSnapshot;
            SnapshotSpan range = new(snapshot.GetLineFromLineNumber(firstLine).Start, snapshot.GetLineFromLineNumber(lastLine).EndIncludingLineBreak);
            try {
                foreach (ClassificationSpan span in classifier.GetClassificationSpans(range)) {
                    SnapshotSpan s = span.Span.TranslateTo(snapshot, SpanTrackingMode.EdgeExclusive);
                    if (s.IsEmpty) {
                        continue;
                    }
                    (int fl, int fc) = Position(s.Start);
                    (int tl, int tc) = Position(s.End);
                    spans.Add(new JsonArray(fl, fc, tl, tc, CssClasses(span.ClassificationType)));
                }
            } catch (Exception e) {
                Services.ErrorHandler.HandleError(classifier, e);
            }
            return new JsonObject { ["t"] = "marks", ["spans"] = spans };
        }

        JsonObject FoldsOp() {
            JsonArray folds = new();
            if (outlining != null) {
                ITextSnapshot snapshot = TextSnapshot;
                foreach (ICollapsed region in outlining.GetCollapsedRegions(new SnapshotSpan(snapshot, 0, snapshot.Length), exposedRegionsOnly: true)) {
                    SnapshotSpan extent = region.Extent.GetSpan(snapshot);
                    (int fl, int fc) = Position(extent.Start);
                    (int tl, int tc) = Position(extent.End);
                    folds.Add(new JsonArray(fl, fc, tl, tc, Describe(region.CollapsedForm, "..."), Describe(region.CollapsedHintForm, string.Empty)));
                }
            }
            return new JsonObject { ["t"] = "folds", ["folds"] = folds };
        }

        JsonObject RegionsOp() {
            JsonArray regions = new();
            if (outlining != null && outlining.Enabled) {
                (int firstLine, int lastLine) = MarkedLines();
                ITextSnapshot snapshot = TextSnapshot;
                SnapshotSpan range = new(snapshot.GetLineFromLineNumber(firstLine).Start, snapshot.GetLineFromLineNumber(lastLine).EndIncludingLineBreak);
                HashSet<int> seen = new();
                foreach (ICollapsible region in outlining.GetAllRegions(range, exposedRegionsOnly: true)) {
                    SnapshotSpan extent = region.Extent.GetSpan(snapshot);
                    int line = extent.Start.GetContainingLine().LineNumber;
                    if (line >= firstLine && line <= lastLine && extent.End.GetContainingLine().LineNumber > line && seen.Add(line)) {
                        regions.Add(new JsonArray(line, region.IsCollapsed));
                    }
                }
            }
            return new JsonObject { ["t"] = "regions", ["regions"] = regions };
        }

        (int First, int Last) MarkedLines() {
            ITextSnapshot snapshot = TextSnapshot;
            int first = 0;
            int last = Math.Min(snapshot.LineCount - 1, MarkMarginLines * 3);
            if (TryGetTextViewLines(out ITextViewLineCollection? lines) && lines.Count > 0 && ReferenceEquals(lines[0].Snapshot, snapshot)) {
                first = lines[0].Start.GetContainingLine().LineNumber;
                last = lines[lines.Count - 1].End.GetContainingLine().LineNumber;
            }
            return (Math.Max(0, first - MarkMarginLines), Math.Min(snapshot.LineCount - 1, last + MarkMarginLines));
        }

        /// <summary>
        /// Gets the CSS classes of a classification: <c>rs-c-</c> and its name, and those of its bases for a transient one.
        /// </summary>
        static string CssClasses(IClassificationType type) {
            HashSet<string> names = new(StringComparer.Ordinal);
            void Add(IClassificationType t) {
                if (IsTransient(t)) {
                    foreach (IClassificationType b in t.BaseTypes) {
                        Add(b);
                    }
                    return;
                }
                names.Add("rs-c-" + CssName(t.Classification));
            }
            Add(type);
            return string.Join(' ', names);
        }

        static bool IsTransient(IClassificationType type) => type is RuntimeSpy.Text.Classification.ClassificationType { IsTransient: true };

        static string CssName(string classification) {
            StringBuilder name = new(classification.Length);
            foreach (char c in classification.ToLowerInvariant()) {
                name.Append(char.IsLetterOrDigit(c) ? c : '-');
            }
            return name.ToString();
        }

        static string Describe(object? form, string fallback) {
            return form switch {
                null => fallback,
                string s => s,
                _ => Convert.ToString(form, CultureInfo.CurrentCulture) ?? fallback,
            };
        }

        (int Line, int Column) Position(SnapshotPoint point) {
            ITextSnapshotLine line = point.GetContainingLine();
            return (line.LineNumber, Math.Min(point - line.Start, line.Length));
        }

        static SnapshotPoint Point(ITextSnapshot snapshot, int line, int column) {
            if (line >= snapshot.LineCount) {
                return new SnapshotPoint(snapshot, snapshot.Length);
            }
            ITextSnapshotLine snapshotLine = snapshot.GetLineFromLineNumber(Math.Max(0, line));
            return snapshotLine.Start + Math.Max(0, Math.Min(column, snapshotLine.Length));
        }

        bool IsClosedSafe() => IsClosed;

        int TabSizeOption {
            get {
                try {
                    return Options.GetOptionValue(DefaultOptions.TabSizeOptionId);
                } catch (ArgumentException) {
                    return 4;
                }
            }
        }

        // ------------------------------------------------------------------------------------- events of the view

        void OnTextBufferChanged(object? sender, TextContentChangedEventArgs e) {
            marksDirty = true;
            foldsDirty = true;
            selectionDirty = true;
            if (handle == null) {
                return;
            }
            if (composeBase != null && ReferenceEquals(e.Before, composeBase)) {
                composeBase = null;
                return;
            }
            // Later changes first, so that the positions of earlier ones still hold.
            ITextSnapshot before = e.Before;
            for (int i = e.Changes.Count - 1; i >= 0; i--) {
                ITextChange change = e.Changes[i];
                (int fl, int fc) = PositionIn(before, change.OldPosition);
                (int tl, int tc) = PositionIn(before, change.OldEnd);
                outbox.Add(new JsonObject {
                    ["t"] = "replace",
                    ["from"] = new JsonArray(fl, fc),
                    ["to"] = new JsonArray(tl, tc),
                    ["text"] = change.NewText,
                });
            }
            ScheduleFlush();
        }

        static (int Line, int Column) PositionIn(ITextSnapshot snapshot, int position) {
            ITextSnapshotLine line = snapshot.GetLineFromPosition(position);
            return (line.LineNumber, Math.Min(position - line.Start.Position, line.Length));
        }

        void OnSelectionsChanged(object? sender, EventArgs e) {
            selectionDirty = true;
            ScheduleFlush();
        }

        void OnLayoutChanged(object? sender, TextViewLayoutChangedEventArgs e) {
            if (e.VerticalTranslation || e.NewOrReformattedLines.Count > 0 || !ReferenceEquals(e.OldSnapshot, e.NewSnapshot)) {
                marksDirty = true;
                ScheduleFlush();
            }
        }

        void OnClassificationChanged(object? sender, ClassificationChangedEventArgs e) {
            marksDirty = true;
            ScheduleFlush();
        }

        void OnRegionsChanged(object? sender, RegionsChangedEventArgs e) {
            marksDirty = true;
            ScheduleFlush();
        }

        void OnRegionsCollapsed(object? sender, RegionsCollapsedEventArgs e) {
            foldsDirty = true;
            marksDirty = true;
            ScheduleFlush();
        }

        void OnRegionsExpanded(object? sender, RegionsExpandedEventArgs e) {
            foldsDirty = true;
            marksDirty = true;
            ScheduleFlush();
        }

        void OnOptionChanged(object? sender, EditorOptionChangedEventArgs e) {
            if (e.OptionId == DefaultOptions.TabSizeOptionId.Name) {
                Enqueue(new JsonObject { ["t"] = "options", ["tabSize"] = TabSizeOption });
            }
        }

        void OnClipboardChanged(object? sender, EventArgs e) {
            string? text = host.Clipboard.Text;
            if (text != null && HasAggregateFocus) {
                Enqueue(new JsonObject { ["t"] = "clipboard", ["text"] = text });
            }
        }
    }

    /// <summary>
    /// What CodeMirror calls in a <see cref="CodeMirrorTextView"/>. Each call returns, as JSON, whether it was
    /// handled and what CodeMirror must do to catch up with the view.
    /// </summary>
    public sealed class CodeMirrorBridge {
        readonly CodeMirrorTextView view;

        internal CodeMirrorBridge(CodeMirrorTextView view) {
            this.view = view;
        }

        /// <summary>
        /// A key was pressed.
        /// </summary>
        [JSInvokable]
        public string Key(string key, int modifiers) => view.Call(() => view.OnKey(key, modifiers));

        /// <summary>
        /// Text was typed.
        /// </summary>
        [JSInvokable]
        public string Type(string text) => view.Call(() => view.OnType(text));

        /// <summary>
        /// Text was pasted from the system clipboard.
        /// </summary>
        [JSInvokable]
        public string Paste(string text) => view.Call(() => view.OnPaste(text));

        /// <summary>
        /// CodeMirror changed its text itself, as an input method composes.
        /// </summary>
        [JSInvokable]
        public string Compose(int fromLine, int fromColumn, int toLine, int toColumn, string text) => view.Call(() => view.OnCompose(fromLine, fromColumn, toLine, toColumn, text));

        /// <summary>
        /// The user selected with the mouse: anchor line, anchor column, head line and head column of each selection.
        /// </summary>
        [JSInvokable]
        public string Selections(int[] ranges, int primary) => view.Call(() => view.OnSelections(ranges, primary));

        /// <summary>
        /// The visible area or the size of the text changed.
        /// </summary>
        [JSInvokable]
        public string Viewport(double left, double top, double width, double height, double lineHeight, double charWidth) {
            return view.Call(() => view.OnViewport(left, top, width, height, lineHeight, charWidth));
        }

        /// <summary>
        /// The view got or lost the focus.
        /// </summary>
        [JSInvokable]
        public string Focus(bool focused) => view.Call(() => view.OnFocus(focused));

        /// <summary>
        /// The fold marker of a line was clicked.
        /// </summary>
        [JSInvokable]
        public string ToggleRegion(int line) => view.Call(() => view.OnToggleRegion(line));

        /// <summary>
        /// The collapsed form of a region was clicked.
        /// </summary>
        [JSInvokable]
        public string ExpandAt(int line, int column) => view.Call(() => view.OnExpandAt(line, column));

        /// <summary>
        /// The mouse rests over a position.
        /// </summary>
        [JSInvokable]
        public string Hover(int line, int column) => view.Call(() => view.OnHover(line, column));
    }
}
