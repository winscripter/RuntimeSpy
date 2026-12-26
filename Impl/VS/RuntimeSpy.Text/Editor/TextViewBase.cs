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
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Text.Projection;
using Microsoft.VisualStudio.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;

namespace RuntimeSpy.Text.Editor {
    /// <summary>
    /// What every text view does, whatever shows it: its model and buffers, caret and selections, options,
    /// layout and events. A subclass connects it to a user interface.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The view lays out the lines of its visual snapshot (the edit buffer with collapsed regions hidden) in a
    /// monospace grid, from the <see cref="TextViewMetrics"/> the user interface gives with
    /// <see cref="UpdateMetrics"/>. It lays out again, and raises <see cref="LayoutChanged"/>, after the visual
    /// buffer changes and after the viewport moves; it does so right away, on the thread of the change.
    /// </para>
    /// <para>
    /// The user interface scrolls when asked by <see cref="RequestScroll"/>, and reports focus and mouse hover
    /// with <see cref="SetAggregateFocus"/> and <see cref="RaiseMouseHover"/>.
    /// </para>
    /// </remarks>
    public abstract class TextViewBase : ITextView2 {
        readonly List<Action> postLayoutActions = new();
        TextViewMetrics metrics;
        TextViewLineCollection? lines;
        double maxTextRight;
        bool closed;
        int layoutDepth;
        double zoomLevel = 100;

        /// <summary>
        /// Creates a view.
        /// </summary>
        /// <param name="services">The services the view uses.</param>
        /// <param name="viewModel">The buffers of the view.</param>
        /// <param name="roles">The roles of the view.</param>
        /// <param name="parentOptions">The options the view's options inherit from; the global options when <see langword="null"/>.</param>
        protected TextViewBase(TextViewServices services, ITextViewModel viewModel, ITextViewRoleSet roles, IEditorOptions? parentOptions) {
            Services = services ?? throw new ArgumentNullException(nameof(services));
            TextViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            Roles = roles ?? throw new ArgumentNullException(nameof(roles));
            metrics = TextViewMetrics.Default;
            BufferGraph = services.BufferGraphFactory.CreateBufferGraph(viewModel.VisualBuffer);
            Options = services.OptionsFactory.GetOptions(this);
            Options.Parent = parentOptions ?? services.OptionsFactory.GlobalOptions;
            Broker = new SelectionBroker(this);
            Caret = new TextCaret(this, Broker);
            Selection = new TextSelection(this, Broker);
            TextSnapshot = viewModel.EditBuffer.CurrentSnapshot;
            VisualSnapshot = viewModel.VisualBuffer.CurrentSnapshot;
            viewModel.VisualBuffer.ChangedLowPriority += OnVisualBufferChanged;
            viewModel.EditBuffer.ChangedLowPriority += OnEditBufferChanged;
            Options.OptionChanged += OnOptionChanged;
            PerformLayout(TextViewMetrics.Default);
        }

        /// <inheritdoc/>
        public event EventHandler<TextViewLayoutChangedEventArgs>? LayoutChanged;

        /// <inheritdoc/>
        public event EventHandler? ViewportLeftChanged;

        /// <inheritdoc/>
        public event EventHandler? ViewportHeightChanged;

        /// <inheritdoc/>
        public event EventHandler? ViewportWidthChanged;

        /// <inheritdoc/>
        public event EventHandler<MouseHoverEventArgs>? MouseHover;

        /// <inheritdoc/>
        public event EventHandler? Closed;

        /// <inheritdoc/>
        public event EventHandler? LostAggregateFocus;

        /// <inheritdoc/>
        public event EventHandler? GotAggregateFocus;

        /// <inheritdoc/>
        public event EventHandler? MaxTextRightCoordinateChanged;

        /// <summary>
        /// Gets the properties that extensions attach to the view.
        /// </summary>
        public PropertyCollection Properties { get; } = new();

        /// <inheritdoc/>
        public ITextViewModel TextViewModel { get; }

        /// <inheritdoc/>
        public ITextDataModel TextDataModel => TextViewModel.DataModel;

        /// <summary>
        /// Gets the edit buffer, which the caret, selection and edits are in.
        /// </summary>
        public ITextBuffer TextBuffer => TextViewModel.EditBuffer;

        /// <summary>
        /// Gets the snapshot of the edit buffer at the last layout.
        /// </summary>
        public ITextSnapshot TextSnapshot { get; private set; }

        /// <summary>
        /// Gets the snapshot of the visual buffer at the last layout.
        /// </summary>
        public ITextSnapshot VisualSnapshot { get; private set; }

        /// <inheritdoc/>
        public IBufferGraph BufferGraph { get; }

        /// <inheritdoc/>
        public ITextViewRoleSet Roles { get; }

        /// <inheritdoc/>
        public IEditorOptions Options { get; }

        /// <inheritdoc/>
        public ITextCaret Caret { get; }

        /// <inheritdoc/>
        public ITextSelection Selection { get; }

        /// <inheritdoc/>
        public IMultiSelectionBroker MultiSelectionBroker => Broker;

        /// <inheritdoc/>
        public IViewScroller ViewScroller => scroller ??= new ViewScroller(this);

        /// <inheritdoc/>
        public ITextViewLineCollection TextViewLines => lines!;

        /// <inheritdoc/>
        public double LineHeight => metrics.LineHeight;

        /// <inheritdoc/>
        public double ViewportLeft {
            get => metrics.ViewportLeft;
            set => ScrollTo(value, metrics.ViewportTop);
        }

        /// <inheritdoc/>
        public double ViewportTop => metrics.ViewportTop;

        /// <inheritdoc/>
        public double ViewportRight => metrics.ViewportLeft + metrics.ViewportWidth;

        /// <inheritdoc/>
        public double ViewportBottom => metrics.ViewportTop + metrics.ViewportHeight;

        /// <inheritdoc/>
        public double ViewportWidth => metrics.ViewportWidth;

        /// <inheritdoc/>
        public double ViewportHeight => metrics.ViewportHeight;

        /// <inheritdoc/>
        public double MaxTextRightCoordinate => maxTextRight;

        /// <inheritdoc/>
        public bool InLayout => layoutDepth > 0;

        /// <inheritdoc/>
        public bool InOuterLayout => layoutDepth > 0;

        /// <inheritdoc/>
        public bool IsClosed => closed;

        /// <inheritdoc/>
        public bool HasAggregateFocus { get; private set; }

        /// <inheritdoc/>
        public bool IsMouseOverViewOrAdornments { get; protected set; }

        /// <inheritdoc/>
        public ITrackingSpan? ProvisionalTextHighlight { get; set; }

        /// <summary>
        /// Gets the metrics of the last layout.
        /// </summary>
        public TextViewMetrics Metrics => metrics;

        /// <summary>
        /// Gets the services of the view.
        /// </summary>
        public TextViewServices Services { get; }

        /// <summary>
        /// Gets the word navigation of the edit buffer.
        /// </summary>
        public ITextStructureNavigator TextStructureNavigator => Services.NavigatorSelector.GetTextStructureNavigator(TextBuffer);

        /// <summary>
        /// Gets or sets the zoom level, in percent, from 20 to 400.
        /// </summary>
        public double ZoomLevel {
            get => zoomLevel;
            set {
                double clamped = double.IsNaN(value) ? 100 : Math.Max(20, Math.Min(400, value));
                if (!clamped.Equals(zoomLevel)) {
                    zoomLevel = clamped;
                    OnZoomLevelChanged();
                }
            }
        }

        internal SelectionBroker Broker { get; }

        internal int LayoutGeneration { get; private set; }

        ViewScroller? scroller;

        /// <inheritdoc/>
        public void Close() {
            if (closed) {
                throw new InvalidOperationException("The text view is already closed.");
            }
            closed = true;
            TextViewModel.VisualBuffer.ChangedLowPriority -= OnVisualBufferChanged;
            TextViewModel.EditBuffer.ChangedLowPriority -= OnEditBufferChanged;
            Options.OptionChanged -= OnOptionChanged;
            Broker.Detach();
            OnClosed();
            Raise(Closed, EventArgs.Empty);
        }

        /// <inheritdoc/>
        public void DisplayTextLineContainingBufferPosition(SnapshotPoint bufferPosition, double verticalDistance, ViewRelativePosition relativeTo) {
            DisplayTextLineContainingBufferPosition(bufferPosition, verticalDistance, relativeTo, null, null);
        }

        /// <inheritdoc/>
        public void DisplayTextLineContainingBufferPosition(SnapshotPoint bufferPosition, double verticalDistance, ViewRelativePosition relativeTo, double? viewportWidthOverride, double? viewportHeightOverride) {
            ITextViewLine line = GetTextViewLineContainingBufferPosition(bufferPosition);
            double height = viewportHeightOverride ?? metrics.ViewportHeight;
            double top = relativeTo == ViewRelativePosition.Top ? line.Top - verticalDistance : (line.Bottom + verticalDistance) - height;
            ScrollTo(metrics.ViewportLeft, top);
        }

        /// <inheritdoc/>
        public SnapshotSpan GetTextElementSpan(SnapshotPoint point) {
            CheckEditPoint(point);
            ITextSnapshotLine line = point.GetContainingLine();
            if (point >= line.End) {
                return new SnapshotSpan(line.End, line.EndIncludingLineBreak);
            }
            string text = line.GetText();
            int index = point - line.Start;
            int start = 0;
            while (start < text.Length) {
                int length = StringInfo.GetNextTextElementLength(text.AsSpan(start));
                if (index < start + length) {
                    return new SnapshotSpan(line.Start + start, length);
                }
                start += length;
            }
            return new SnapshotSpan(point, 1);
        }

        /// <inheritdoc/>
        public ITextViewLine GetTextViewLineContainingBufferPosition(SnapshotPoint bufferPosition) {
            CheckEditPoint(bufferPosition);
            ITextViewLine? formatted = lines?.GetTextViewLineContainingBufferPosition(bufferPosition);
            if (formatted != null) {
                return formatted;
            }
            SnapshotPoint visual = TextViewModel.GetNearestPointInVisualSnapshot(bufferPosition, VisualSnapshot, PointTrackingMode.Positive);
            return FormatLine(visual.GetContainingLine().LineNumber);
        }

        /// <inheritdoc/>
        public bool TryGetTextViewLineContainingBufferPosition(SnapshotPoint bufferPosition, [NotNullWhen(true)] out ITextViewLine? textViewLine) {
            if (closed || !ReferenceEquals(bufferPosition.Snapshot, TextSnapshot)) {
                textViewLine = null;
                return false;
            }
            textViewLine = GetTextViewLineContainingBufferPosition(bufferPosition);
            return true;
        }

        /// <inheritdoc/>
        public bool TryGetTextViewLines([NotNullWhen(true)] out ITextViewLineCollection? textViewLines) {
            textViewLines = closed ? null : lines;
            return textViewLines != null;
        }

        /// <inheritdoc/>
        public void QueueSpaceReservationStackRefresh() {
        }

        /// <inheritdoc/>
        public void QueuePostLayoutAction(Action action) {
            Requires.NotNull(action, nameof(action));
            if (InLayout) {
                postLayoutActions.Add(action);
            } else {
                action();
            }
        }

        /// <summary>
        /// Gets the visual line at a line number of the visual snapshot, laid out if it is not in the viewport.
        /// </summary>
        /// <param name="visualLineNumber">The line number, clamped to the snapshot.</param>
        /// <returns>The line.</returns>
        public ITextViewLine GetTextViewLineAtVisualLine(int visualLineNumber) {
            int number = Math.Max(0, Math.Min(visualLineNumber, VisualSnapshot.LineCount - 1));
            TextViewLine? formatted = lines?.Lines.FirstOrDefault(l => l.VisualLineNumber == number);
            return formatted ?? FormatLine(number);
        }

        /// <summary>
        /// Gets the visual line number of a view line.
        /// </summary>
        /// <param name="line">A line of this view.</param>
        /// <returns>The line number in the visual snapshot.</returns>
        public int GetVisualLineNumber(ITextViewLine line) {
            Requires.NotNull(line, nameof(line));
            return line is TextViewLine ours ? ours.VisualLineNumber : TextViewModel.GetNearestPointInVisualSnapshot(line.Start, VisualSnapshot, PointTrackingMode.Positive).GetContainingLine().LineNumber;
        }

        /// <summary>
        /// Scrolls the viewport: asks the user interface to, and lays out for the new position right away.
        /// </summary>
        /// <param name="left">The new left of the viewport.</param>
        /// <param name="top">The new top of the viewport.</param>
        public void ScrollTo(double left, double top) {
            double maxTop = Math.Max(0, ((VisualSnapshot.LineCount - 1) * metrics.LineHeight));
            TextViewMetrics next = metrics.WithViewport(Math.Max(0, left), Math.Max(0, Math.Min(top, maxTop)));
            if (next.Equals(metrics)) {
                return;
            }
            RequestScroll(next.ViewportLeft, next.ViewportTop);
            PerformLayout(next);
        }

        /// <summary>
        /// Gets a description, for the debugger.
        /// </summary>
        /// <returns>The description.</returns>
        public override string ToString() => "Text view of " + TextBuffer.ContentType.TypeName + " (" + Roles + ")";

        /// <summary>
        /// Called when the view lays out with metrics the user interface did not give, such as after
        /// <see cref="ScrollTo"/>: the user interface should scroll to show that viewport.
        /// </summary>
        /// <param name="left">The new left of the viewport.</param>
        /// <param name="top">The new top of the viewport.</param>
        protected abstract void RequestScroll(double left, double top);

        /// <summary>
        /// Called when <see cref="ZoomLevel"/> changes: the user interface should scale the text, and give new metrics.
        /// </summary>
        protected virtual void OnZoomLevelChanged() {
        }

        /// <summary>
        /// Called once, when the view closes, before <see cref="Closed"/> is raised.
        /// </summary>
        protected virtual void OnClosed() {
        }

        /// <summary>
        /// Tells the view how the user interface shows it; lays out again if anything changed.
        /// </summary>
        /// <param name="newMetrics">The metrics.</param>
        protected void UpdateMetrics(TextViewMetrics newMetrics) {
            if (!closed && !newMetrics.Equals(metrics)) {
                PerformLayout(newMetrics);
            }
        }

        /// <summary>
        /// Tells the view whether it, or something in it, has the keyboard focus.
        /// </summary>
        /// <param name="hasFocus">Whether it has the focus.</param>
        protected void SetAggregateFocus(bool hasFocus) {
            if (closed || hasFocus == HasAggregateFocus) {
                return;
            }
            HasAggregateFocus = hasFocus;
            Raise(hasFocus ? GotAggregateFocus : LostAggregateFocus, EventArgs.Empty);
        }

        /// <summary>
        /// Tells the view the mouse rests over a position of the edit buffer.
        /// </summary>
        /// <param name="position">The position.</param>
        protected void RaiseMouseHover(int position) {
            EventHandler<MouseHoverEventArgs>? handler = MouseHover;
            if (handler == null || closed) {
                return;
            }
            SnapshotPoint point = new(TextSnapshot, Math.Max(0, Math.Min(position, TextSnapshot.Length)));
            Raise(handler, new MouseHoverEventArgs(this, position, BufferGraph.CreateMappingPoint(point, PointTrackingMode.Positive)));
        }

        /// <summary>
        /// Maps a point of the visual snapshot to the edit buffer.
        /// </summary>
        internal SnapshotPoint MapVisualToEdit(SnapshotPoint visualPoint, PositionAffinity affinity) {
            if (ReferenceEquals(TextViewModel.VisualBuffer, TextViewModel.EditBuffer)) {
                return visualPoint.TranslateTo(TextSnapshot, PointTrackingMode.Positive);
            }
            if (TextViewModel is TextViewModel ours) {
                return ours.MapToEditBuffer(visualPoint, affinity).TranslateTo(TextSnapshot, PointTrackingMode.Positive);
            }
            return BufferGraph.MapDownToBuffer(visualPoint, PointTrackingMode.Positive, TextBuffer, affinity) ?? new SnapshotPoint(TextSnapshot, 0);
        }

        internal int TabSize {
            get {
                try {
                    return Options.GetOptionValue(DefaultOptions.TabSizeOptionId);
                } catch (ArgumentException) {
                    return 4;
                }
            }
        }

        internal void Raise<TArgs>(EventHandler<TArgs>? handlers, TArgs args) {
            if (handlers == null) {
                return;
            }
            foreach (EventHandler<TArgs> handler in handlers.GetInvocationList()) {
                try {
                    handler(this, args);
                } catch (Exception e) {
                    Services.ErrorHandler.HandleError(handler, e);
                }
            }
        }

        internal void Raise(EventHandler? handlers, EventArgs args) {
            if (handlers == null) {
                return;
            }
            foreach (EventHandler handler in handlers.GetInvocationList()) {
                try {
                    handler(this, args);
                } catch (Exception e) {
                    Services.ErrorHandler.HandleError(handler, e);
                }
            }
        }

        TextViewLine FormatLine(int visualLineNumber) {
            return new TextViewLine(this, VisualSnapshot.GetLineFromLineNumber(visualLineNumber), metrics, LayoutGeneration, TabSize);
        }

        void PerformLayout(TextViewMetrics next) {
            ViewState before = lines == null ? null! : new ViewState(this);
            TextViewMetrics previous = metrics;
            List<TextViewLine>? previousLines = lines?.Lines.ToList();
            ITextSnapshot previousSnapshot = TextSnapshot;
            layoutDepth++;
            try {
                metrics = next;
                TextSnapshot = TextViewModel.EditBuffer.CurrentSnapshot;
                VisualSnapshot = TextViewModel.VisualBuffer.CurrentSnapshot;
                LayoutGeneration++;
                int count = VisualSnapshot.LineCount;
                int first = Math.Max(0, Math.Min(count - 1, (int)Math.Floor(metrics.ViewportTop / metrics.LineHeight)));
                int last = Math.Max(first, Math.Min(count - 1, (int)Math.Ceiling((metrics.ViewportTop + metrics.ViewportHeight) / metrics.LineHeight)));
                List<TextViewLine> formatted = new(last - first + 1);
                List<ITextViewLine> fresh = new();
                List<ITextViewLine> translated = new();
                bool sameText = ReferenceEquals(previousSnapshot, TextSnapshot) && previous.CharWidth.Equals(metrics.CharWidth);
                for (int i = first; i <= last; i++) {
                    TextViewLine line = FormatLine(i);
                    bool wasThere = sameText && previousLines != null && previousLines.Any(p => p.VisualLineNumber == i);
                    line.Change = wasThere ? TextViewLineChange.Translated : TextViewLineChange.NewOrReformatted;
                    (wasThere ? translated : fresh).Add(line);
                    formatted.Add(line);
                }
                lines = new TextViewLineCollection(this, formatted, LayoutGeneration);
                double right = formatted.Count == 0 ? 0 : formatted.Max(l => l.TextRight);
                bool rightChanged = !right.Equals(maxTextRight);
                maxTextRight = right;
                if (before != null) {
                    Raise(LayoutChanged, new TextViewLayoutChangedEventArgs(before, new ViewState(this), fresh, translated));
                }
                if (!previous.ViewportLeft.Equals(metrics.ViewportLeft)) {
                    Raise(ViewportLeftChanged, EventArgs.Empty);
                }
                if (!previous.ViewportWidth.Equals(metrics.ViewportWidth)) {
                    Raise(ViewportWidthChanged, EventArgs.Empty);
                }
                if (!previous.ViewportHeight.Equals(metrics.ViewportHeight)) {
                    Raise(ViewportHeightChanged, EventArgs.Empty);
                }
                if (rightChanged) {
                    Raise(MaxTextRightCoordinateChanged, EventArgs.Empty);
                }
            } finally {
                layoutDepth--;
            }
            if (layoutDepth == 0 && postLayoutActions.Count > 0) {
                List<Action> actions = postLayoutActions.ToList();
                postLayoutActions.Clear();
                foreach (Action action in actions) {
                    try {
                        action();
                    } catch (Exception e) {
                        Services.ErrorHandler.HandleError(action, e);
                    }
                }
            }
        }

        void OnVisualBufferChanged(object? sender, TextContentChangedEventArgs e) {
            if (!closed) {
                PerformLayout(metrics);
            }
        }

        void OnEditBufferChanged(object? sender, TextContentChangedEventArgs e) {
            // The visual buffer lays out on its own changes; a change of the edit buffer that is hidden in
            // the visual buffer still gives the view a new edit snapshot.
            if (!closed && !ReferenceEquals(TextSnapshot, e.After) && ReferenceEquals(TextViewModel.VisualBuffer.CurrentSnapshot, VisualSnapshot)) {
                PerformLayout(metrics);
            }
        }

        void OnOptionChanged(object? sender, EditorOptionChangedEventArgs e) {
            if (!closed && e.OptionId == DefaultOptions.TabSizeOptionId.Name) {
                PerformLayout(metrics);
            }
        }

        void CheckEditPoint(SnapshotPoint point) {
            Requires.Argument(point.Snapshot != null && ReferenceEquals(point.Snapshot.TextBuffer, TextBuffer), nameof(point), "The point is not in the edit buffer of the view.");
        }
    }
}
