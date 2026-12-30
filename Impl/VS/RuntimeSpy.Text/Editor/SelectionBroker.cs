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
using Microsoft.VisualStudio.Text.Formatting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// The carets and selections of a text view.
    /// </summary>
    /// <remarks>
    /// The selections are kept sorted and never overlap: selections that come to overlap are merged. They are
    /// in the snapshot of the view's last layout, and are moved to the new snapshot when the view lays out
    /// after an edit. In a box selection, the selections are the parts of the box on each line, and are worked
    /// out again from the box's anchor and active points whenever those change.
    /// </remarks>
    sealed class SelectionBroker : IMultiSelectionBroker {
        readonly TextViewBase view;
        List<Entry> entries = new();
        int primary;
        Entry? box;
        bool active;
        bool tracksFocus = true;
        int batchDepth;
        bool sessionChanged;
        Selection reportedPrimary;
        bool spansChanged;

        public SelectionBroker(TextViewBase view) {
            this.view = view;
            ITextSnapshot snapshot = view.TextViewModel.EditBuffer.CurrentSnapshot;
            entries.Add(new Entry(new Selection(new SnapshotPoint(snapshot, 0))));
            reportedPrimary = entries[0].Selection;
            Snapshot = snapshot;
            view.LayoutChanged += OnLayoutChanged;
            view.GotAggregateFocus += OnFocusChanged;
            view.LostAggregateFocus += OnFocusChanged;
        }

        public event EventHandler? MultiSelectionSessionChanged;

        public ITextView TextView => view;

        public ITextSnapshot CurrentSnapshot {
            get {
                Translate();
                return Snapshot;
            }
        }

        public IReadOnlyList<Selection> AllSelections {
            get {
                Translate();
                return entries.Select(e => e.Selection).ToList();
            }
        }

        public bool HasMultipleSelections {
            get {
                Translate();
                return entries.Count > 1;
            }
        }

        public Selection PrimarySelection {
            get {
                Translate();
                return entries[primary].Selection;
            }
        }

        public Selection BoxSelection {
            get {
                Translate();
                return box?.Selection ?? Selection.Invalid;
            }
        }

        public bool IsBoxSelection => box != null;

        public NormalizedSnapshotSpanCollection SelectedSpans {
            get {
                Translate();
                return new NormalizedSnapshotSpanCollection(entries.Select(e => e.Selection.Extent.SnapshotSpan));
            }
        }

        public IReadOnlyList<VirtualSnapshotSpan> VirtualSelectedSpans {
            get {
                Translate();
                return entries.Select(e => e.Selection.Extent).ToList();
            }
        }

        public VirtualSnapshotSpan SelectionExtent {
            get {
                Translate();
                return new VirtualSnapshotSpan(entries[0].Selection.Start, entries[entries.Count - 1].Selection.End);
            }
        }

        public bool AreSelectionsActive {
            get => active;
            set {
                if (active != value) {
                    active = value;
                    sessionChanged = true;
                    spansChanged = true;
                    RaiseIfDone();
                }
            }
        }

        public bool ActivationTracksFocus {
            get => tracksFocus;
            set {
                tracksFocus = value;
                if (value) {
                    AreSelectionsActive = view.HasAggregateFocus;
                }
            }
        }

        internal ITextSnapshot Snapshot { get; private set; }

        internal TextCaret? Caret { get; set; }

        internal TextSelection? Selection1 { get; set; }

        internal bool UseVirtualSpace {
            get {
                if (box != null) {
                    return true;
                }
                try {
                    return view.Options.GetOptionValue(DefaultTextViewOptions.UseVirtualSpaceId);
                } catch (ArgumentException) {
                    return false;
                }
            }
        }

        internal TextViewBase View => view;

        internal Entry PrimaryEntry {
            get {
                Translate();
                return entries[primary];
            }
        }

        public IReadOnlyList<Selection> GetSelectionsIntersectingSpan(SnapshotSpan span) {
            Translate();
            span = span.TranslateTo(Snapshot, SpanTrackingMode.EdgeInclusive);
            return entries.Select(e => e.Selection).Where(s => Intersects(s, span)).ToList();
        }

        public IReadOnlyList<Selection> GetSelectionsIntersectingSpans(NormalizedSnapshotSpanCollection spanCollection) {
            Requires.NotNull(spanCollection, nameof(spanCollection));
            Translate();
            List<SnapshotSpan> spans = spanCollection.Select(s => s.TranslateTo(Snapshot, SpanTrackingMode.EdgeInclusive)).ToList();
            return entries.Select(e => e.Selection).Where(s => spans.Any(span => Intersects(s, span))).ToList();
        }

        public void AddSelection(Selection selection) {
            Translate();
            CheckValid(selection);
            BreakBox();
            Entry entry = new(ToCurrent(selection));
            entries.Add(entry);
            Normalize(entry);
            Changed();
        }

        public void AddSelectionRange(IEnumerable<Selection> range) {
            Requires.NotNull(range, nameof(range));
            Translate();
            BreakBox();
            Entry keep = entries[primary];
            foreach (Selection selection in range) {
                CheckValid(selection);
                entries.Add(new Entry(ToCurrent(selection)));
            }
            Normalize(keep);
            Changed();
        }

        public void SetSelection(Selection selection) {
            Translate();
            CheckValid(selection);
            BreakBox();
            Entry entry = new(ToCurrent(selection));
            entries = new List<Entry> { entry };
            primary = 0;
            Changed();
        }

        public void SetSelectionRange(IEnumerable<Selection>? range, Selection primarySelection) {
            Translate();
            CheckValid(primarySelection);
            BreakBox();
            Entry first = new(ToCurrent(primarySelection));
            entries = new List<Entry> { first };
            if (range != null) {
                foreach (Selection selection in range) {
                    CheckValid(selection);
                    Selection current = ToCurrent(selection);
                    if (current != first.Selection) {
                        entries.Add(new Entry(current));
                    }
                }
            }
            Normalize(first);
            Changed();
        }

        public bool TryRemoveSelection(Selection selection) {
            Translate();
            int index = IndexOf(selection);
            if (index < 0 || entries.Count == 1) {
                return false;
            }
            BreakBox();
            Entry keep = index == primary ? entries[index == 0 ? 1 : index - 1] : entries[primary];
            entries.RemoveAt(index);
            primary = entries.IndexOf(keep);
            Changed();
            return true;
        }

        public bool TrySetAsPrimarySelection(Selection candidate) {
            Translate();
            int index = IndexOf(candidate);
            if (index < 0) {
                return false;
            }
            if (index != primary) {
                primary = index;
                Changed();
            }
            return true;
        }

        public void ClearSecondarySelections() {
            Translate();
            if (entries.Count == 1 && box == null) {
                return;
            }
            Entry keep = entries[primary];
            box = null;
            entries = new List<Entry> { keep };
            primary = 0;
            Changed();
        }

        public void PerformActionOnAllSelections(PredefinedSelectionTransformations action) {
            PerformActionOnAllSelections(t => t.PerformAction(action));
        }

        public void PerformActionOnAllSelections(Action<ISelectionTransformer> action) {
            Requires.NotNull(action, nameof(action));
            Translate();
            if (box != null) {
                Selection before = box.Selection;
                action(new SelectionTransformer(this, box));
                if (box.Selection.IsEmpty) {
                    Entry single = box;
                    box = null;
                    entries = new List<Entry> { single };
                    primary = 0;
                } else if (box.Selection != before) {
                    LayOutBox();
                }
                Changed();
                return;
            }
            Entry keep = entries[primary];
            foreach (Entry entry in entries.ToList()) {
                action(new SelectionTransformer(this, entry));
            }
            Normalize(keep);
            Changed();
        }

        public bool TryPerformActionOnSelection(Selection before, PredefinedSelectionTransformations action, out Selection after) {
            return TryPerformActionOnSelection(before, t => t.PerformAction(action), out after);
        }

        public bool TryPerformActionOnSelection(Selection before, Action<ISelectionTransformer> action, out Selection after) {
            Requires.NotNull(action, nameof(action));
            Translate();
            int index = IndexOf(before);
            if (index < 0) {
                after = Selection.Invalid;
                return false;
            }
            BreakBox();
            Entry entry = entries[index];
            action(new SelectionTransformer(this, entry));
            Normalize(entries[primary]);
            Entry? merged = entries.FirstOrDefault(e => ReferenceEquals(e, entry)) ?? entries.FirstOrDefault(e => Intersects(e.Selection, entry.Selection.Extent.SnapshotSpan));
            after = (merged ?? entries[primary]).Selection;
            Changed();
            return true;
        }

        public Selection TransformSelection(Selection source, PredefinedSelectionTransformations transformation) {
            CheckValid(source);
            Translate();
            Entry entry = new(ToCurrent(source));
            new SelectionTransformer(this, entry).PerformAction(transformation);
            return entry.Selection;
        }

        public bool TryEnsureVisible(Selection selection, EnsureSpanVisibleOptions options) {
            if (!selection.IsValid || view.IsClosed) {
                return false;
            }
            Translate();
            Selection current = ToCurrent(selection);
            VirtualSnapshotSpan span = new(current.InsertionPoint, current.InsertionPoint);
            if (!current.IsEmpty) {
                span = current.Extent;
                if (current.IsReversed) {
                    options |= EnsureSpanVisibleOptions.ShowStart;
                }
            }
            view.ViewScroller.EnsureSpanVisible(span, options);
            return true;
        }

        public void SetBoxSelection(Selection selection) {
            Translate();
            CheckValid(selection);
            box = new Entry(ToCurrent(selection));
            LayOutBox();
            Changed();
        }

        public void BreakBoxSelection() {
            Translate();
            if (box == null) {
                return;
            }
            Entry keep = box;
            box = null;
            entries = new List<Entry> { keep };
            primary = 0;
            Changed();
        }

        public IDisposable BeginBatchOperation() {
            batchDepth++;
            return new Batch(this);
        }

        public bool TryGetSelectionPresentationProperties(Selection selection, out AbstractSelectionPresentationProperties properties) {
            Translate();
            if (view.IsClosed) {
                properties = null!;
                return false;
            }
            int index = IndexOf(selection);
            Entry entry = index >= 0 ? entries[index] : box != null && box.Selection == selection ? box : new Entry(ToCurrent(selection));
            properties = new SelectionPresentation(this, entry);
            return true;
        }

        /// <summary>
        /// Moves the selections to the view's current snapshot.
        /// </summary>
        internal void Translate() {
            ITextSnapshot target = view.TextSnapshot;
            if (ReferenceEquals(target, Snapshot)) {
                return;
            }
            Entry keep = entries[primary];
            foreach (Entry entry in entries) {
                entry.Selection = TranslateSelection(entry.Selection, target);
            }
            if (box != null) {
                box.Selection = TranslateSelection(box.Selection, target);
            }
            Snapshot = target;
            if (box != null) {
                LayOutBox();
            } else {
                Normalize(keep);
            }
            spansChanged = true;
        }

        internal void Detach() {
            view.LayoutChanged -= OnLayoutChanged;
            view.GotAggregateFocus -= OnFocusChanged;
            view.LostAggregateFocus -= OnFocusChanged;
        }

        /// <summary>
        /// Notes that the selections changed, and raises the events unless a batch is open.
        /// </summary>
        internal void Changed() {
            sessionChanged = true;
            spansChanged = true;
            RaiseIfDone();
        }

        /// <summary>
        /// Gives a selection in the current snapshot.
        /// </summary>
        internal Selection ToCurrent(Selection selection) {
            return ReferenceEquals(selection.InsertionPoint.Position.Snapshot, Snapshot) ? selection : TranslateSelection(selection, Snapshot);
        }

        static Selection TranslateSelection(Selection selection, ITextSnapshot target) {
            if (selection.IsEmpty) {
                VirtualSnapshotPoint point = selection.InsertionPoint.TranslateTo(target, PointTrackingMode.Positive);
                return new Selection(point, selection.InsertionPointAffinity);
            }
            PointTrackingMode anchorMode = selection.IsReversed ? PointTrackingMode.Negative : PointTrackingMode.Positive;
            PointTrackingMode activeMode = selection.IsReversed ? PointTrackingMode.Positive : PointTrackingMode.Negative;
            VirtualSnapshotPoint anchor = selection.AnchorPoint.TranslateTo(target, anchorMode);
            VirtualSnapshotPoint activePoint = selection.ActivePoint.TranslateTo(target, activeMode);
            VirtualSnapshotPoint insertion = selection.InsertionPoint == selection.ActivePoint ? activePoint : selection.InsertionPoint.TranslateTo(target, activeMode);
            if (selection.IsReversed ? anchor < activePoint : activePoint < anchor) {
                activePoint = anchor;
                insertion = anchor;
            }
            return new Selection(insertion, anchor, activePoint, selection.InsertionPointAffinity);
        }

        static bool Intersects(Selection selection, SnapshotSpan span) {
            SnapshotSpan extent = selection.Extent.SnapshotSpan;
            return extent.IntersectsWith(span) || (span.IsEmpty && extent.Contains(span.Start)) || (extent.IsEmpty && span.Contains(extent.Start));
        }

        static bool Overlap(Selection a, Selection b) {
            if (a.IsEmpty && b.IsEmpty) {
                return a.InsertionPoint == b.InsertionPoint;
            }
            if (a.IsEmpty) {
                return a.Start > b.Start && a.Start < b.End;
            }
            if (b.IsEmpty) {
                return b.Start > a.Start && b.Start < a.End;
            }
            return a.Start < b.End && b.Start < a.End;
        }

        void CheckValid(Selection selection) {
            Requires.Argument(selection.IsValid, nameof(selection), "The selection is not valid.");
            Requires.Argument(ReferenceEquals(selection.InsertionPoint.Position.Snapshot.TextBuffer, view.TextBuffer), nameof(selection), "The selection is not in the edit buffer of the view.");
        }

        int IndexOf(Selection selection) {
            if (!selection.IsValid) {
                return -1;
            }
            Selection current = ToCurrent(selection);
            for (int i = 0; i < entries.Count; i++) {
                if (entries[i].Selection == current) {
                    return i;
                }
            }
            return -1;
        }

        void BreakBox() {
            if (box != null) {
                Entry keep = entries[primary];
                box = null;
                entries = new List<Entry> { keep };
                primary = 0;
            }
        }

        /// <summary>
        /// Sorts the selections and merges the ones that overlap, keeping <paramref name="keep"/>, or what it merged into, primary.
        /// </summary>
        void Normalize(Entry keep) {
            List<Entry> sorted = entries.OrderBy(e => e.Selection.Start).ThenBy(e => e.Selection.End).ToList();
            List<Entry> merged = new(sorted.Count);
            Entry primaryEntry = keep;
            foreach (Entry entry in sorted) {
                Entry? last = merged.Count == 0 ? null : merged[merged.Count - 1];
                if (last == null || !Overlap(last.Selection, entry.Selection)) {
                    merged.Add(entry);
                    continue;
                }
                bool entryLeads = ReferenceEquals(entry, keep);
                Entry lead = entryLeads ? entry : last;
                VirtualSnapshotPoint start = last.Selection.Start < entry.Selection.Start ? last.Selection.Start : entry.Selection.Start;
                VirtualSnapshotPoint end = last.Selection.End > entry.Selection.End ? last.Selection.End : entry.Selection.End;
                lead.Selection = start == end ? new Selection(start, lead.Selection.InsertionPointAffinity) : new Selection(new VirtualSnapshotSpan(start, end), lead.Selection.IsReversed);
                if (ReferenceEquals(last, keep) || entryLeads) {
                    primaryEntry = lead;
                }
                merged[merged.Count - 1] = lead;
            }
            entries = merged;
            primary = Math.Max(0, entries.IndexOf(primaryEntry));
        }

        /// <summary>
        /// Works out the selections of each line of the box.
        /// </summary>
        void LayOutBox() {
            Selection extent = box!.Selection;
            ITextViewLine anchorLine = view.GetTextViewLineContainingBufferPosition(extent.AnchorPoint.Position);
            ITextViewLine activeLine = view.GetTextViewLineContainingBufferPosition(extent.ActivePoint.Position);
            double anchorX = anchorLine.GetCharacterBounds(extent.AnchorPoint).Left;
            double activeX = activeLine.GetCharacterBounds(extent.ActivePoint).Left;
            double left = Math.Min(anchorX, activeX);
            double right = Math.Max(anchorX, activeX);
            bool reversed = activeX < anchorX;
            int first = view.GetVisualLineNumber(anchorLine);
            int last = view.GetVisualLineNumber(activeLine);
            int step = first <= last ? 1 : -1;
            List<Entry> lines = new();
            Entry? activeEntry = null;
            for (int number = first; ; number += step) {
                ITextViewLine line = view.GetTextViewLineAtVisualLine(number);
                VirtualSnapshotPoint start = line.GetInsertionBufferPositionFromXCoordinate(left);
                VirtualSnapshotPoint end = line.GetInsertionBufferPositionFromXCoordinate(right);
                Selection selection = start == end ? new Selection(start) : new Selection(new VirtualSnapshotSpan(start, end), reversed);
                Entry entry = new(selection);
                lines.Add(entry);
                if (number == last) {
                    activeEntry = entry;
                    break;
                }
            }
            entries = lines.OrderBy(e => e.Selection.Start).ToList();
            primary = Math.Max(0, entries.IndexOf(activeEntry!));
        }

        void RaiseIfDone() {
            if (batchDepth > 0) {
                return;
            }
            Translate();
            Selection now = entries[primary].Selection;
            Selection before = reportedPrimary;
            reportedPrimary = now;
            bool caretMoved = before.InsertionPoint != now.InsertionPoint || before.InsertionPointAffinity != now.InsertionPointAffinity;
            bool raiseSpans = spansChanged;
            bool raiseSession = sessionChanged;
            spansChanged = false;
            sessionChanged = false;
            if (caretMoved) {
                Caret?.RaisePositionChanged(before, now);
            }
            if (raiseSpans) {
                Selection1?.RaiseSelectionChanged();
            }
            if (raiseSession) {
                view.Raise(MultiSelectionSessionChanged, EventArgs.Empty);
            }
        }

        void OnLayoutChanged(object? sender, TextViewLayoutChangedEventArgs e) {
            if (!ReferenceEquals(e.OldSnapshot, e.NewSnapshot)) {
                Translate();
                RaiseIfDone();
            }
        }

        void OnFocusChanged(object? sender, EventArgs e) {
            if (tracksFocus) {
                AreSelectionsActive = view.HasAggregateFocus;
            }
        }

        /// <summary>
        /// A selection and where its caret prefers to be.
        /// </summary>
        internal sealed class Entry {
            public Entry(Selection selection) {
                Selection = selection;
            }

            public Selection Selection { get; set; }

            public double? PreferredX { get; set; }

            public double? PreferredY { get; set; }
        }

        sealed class Batch : IDisposable {
            SelectionBroker? broker;

            public Batch(SelectionBroker broker) {
                this.broker = broker;
            }

            public void Dispose() {
                SelectionBroker? owner = broker;
                broker = null;
                if (owner != null) {
                    owner.batchDepth--;
                    owner.RaiseIfDone();
                }
            }
        }
    }
}
