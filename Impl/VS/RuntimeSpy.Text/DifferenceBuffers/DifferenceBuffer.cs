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
using Microsoft.VisualStudio.Text.Differencing;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Projection;
using Microsoft.VisualStudio.Utilities;
using RuntimeSpy.Text.Buffers;
using RuntimeSpy.Text.Differencing;
using RuntimeSpy.Text.Projection;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.Text.DifferenceBuffers {
    /// <summary>
    /// Compares two buffers line by line (and word by word inside changed lines) as they change, and shows the
    /// result in an inline buffer. Create one with <see cref="DifferenceBufferFactoryService"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The inline buffer is a projection buffer: matched and added lines come from <see cref="RightBuffer"/>, and
    /// removed lines from <see cref="LeftBuffer"/>, each removed block before the lines that replaced it. Editing
    /// the inline buffer edits the right buffer.
    /// </para>
    /// <para>
    /// The comparison runs again, on the thread that changed them, right after either buffer changes, and
    /// after the options, transforms or predicates change; <see cref="CurrentSnapshotDifference"/> is therefore
    /// never behind. (Visual Studio compares on a background thread; in the browser there is only one thread,
    /// and the line comparison skips the unchanged start and end of the texts, so typing stays cheap.) An edit
    /// made through the inline buffer is compared once it has fully reached the right buffer. Only the part of
    /// the inline buffer that changed gets new source spans, so tracking points in it survive typing.
    /// </para>
    /// </remarks>
    public sealed class DifferenceBuffer : IDifferenceBuffer2 {
        readonly DifferenceBufferFactoryService factory;
        readonly ITextDataModel rightModel;
        readonly List<SnapshotLineTransform> transforms = new();
        readonly List<IgnoreDifferencePredicate> predicates = new();
        readonly Action<IProjectionBuffer, IDifferenceBuffer2, ITextDataModel>? updateLeftProjection;
        readonly bool wrapLeft;
        readonly string lineBreak;
        StringDifferenceOptions differenceOptions;
        ITextDataModel? innerLeftModel;
        bool waitingForEdit;
        bool disposed;

        internal DifferenceBuffer(
            DifferenceBufferFactoryService factory,
            ITextDataModel? innerLeftModel,
            ITextDataModel rightModel,
            StringDifferenceOptions options,
            bool disableEditing,
            bool wrapLeft,
            bool wrapRight,
            bool fixedBaseLeftBuffer,
            IProjectionBuffer? leftEditBuffer,
            Action<IProjectionBuffer, IDifferenceBuffer2, ITextDataModel>? updateLeftProjection,
            IProjectionBuffer? rightEditBuffer) {
            this.factory = factory;
            this.innerLeftModel = innerLeftModel;
            this.rightModel = rightModel;
            this.updateLeftProjection = updateLeftProjection;
            this.wrapLeft = wrapLeft || !fixedBaseLeftBuffer || innerLeftModel == null;
            differenceOptions = options;
            IsEditingDisabled = disableEditing;
            HasFixedBaseLeftBuffer = fixedBaseLeftBuffer;
            lineBreak = rightModel.DataBuffer.CurrentSnapshot.GetText().Contains("\r\n") ? "\r\n" : "\n";

            LeftBuffer = leftEditBuffer ?? (this.wrapLeft ? factory.WrapReadOnly(innerLeftModel?.DataBuffer) : innerLeftModel!.DataBuffer);
            RightBuffer = rightEditBuffer ?? (disableEditing && wrapRight ? factory.WrapReadOnly(rightModel.DataBuffer) : rightModel.DataBuffer);
            InlineBuffer = factory.ProjectionFactory.CreateProjectionBuffer(null, new List<object>(), ProjectionBufferOptions.None);
            if (disableEditing) {
                MakeReadOnly(InlineBuffer);
            }
            foreach (ITextBuffer owned in new[] { LeftBuffer, RightBuffer, InlineBuffer }) {
                if (owned is IProjectionBufferBase projection && !projection.Properties.ContainsProperty(typeof(IDifferenceBuffer))) {
                    projection.Properties.AddProperty(typeof(IDifferenceBuffer), this);
                }
            }
            Options = factory.OptionsFactory.GetOptions(this);
            Options.OptionChanged += OnOptionChanged;
            Attach(LeftBuffer);
            Attach(RightBuffer);
            if (InlineBuffer is ProjectionBufferBase inline) {
                inline.EditSettled += OnInlineEditSettled;
            }
            Update();
        }

        /// <summary>
        /// Raised right before <see cref="CurrentSnapshotDifference"/> and the inline buffer change.
        /// </summary>
        public event EventHandler<SnapshotDifferenceChangeEventArgs>? SnapshotDifferenceChanging;

        /// <summary>
        /// Raised after <see cref="CurrentSnapshotDifference"/> and the inline buffer changed.
        /// </summary>
        public event EventHandler<SnapshotDifferenceChangeEventArgs>? SnapshotDifferenceChanged;

        /// <summary>
        /// Raised after setting <see cref="InnerLeftDataModel"/> changed the left buffer.
        /// </summary>
        public event EventHandler<BaseLeftBufferChangedEventArgs>? BaseLeftBufferChanged;

        /// <summary>
        /// Gets the properties that extensions attach to the difference buffer.
        /// </summary>
        public PropertyCollection Properties { get; } = new();

        /// <summary>
        /// Gets the buffer the left side shows, or <see langword="null"/> when the left side is empty.
        /// </summary>
        public ITextBuffer? BaseLeftBuffer => innerLeftModel?.DataBuffer;

        /// <summary>
        /// Gets the buffer the right side shows.
        /// </summary>
        public ITextBuffer BaseRightBuffer => rightModel.DataBuffer;

        /// <summary>
        /// Gets the left side: a read-only projection of <see cref="BaseLeftBuffer"/>, or that buffer itself.
        /// </summary>
        public ITextBuffer LeftBuffer { get; private set; }

        /// <summary>
        /// Gets the right side: <see cref="BaseRightBuffer"/>, or a read-only projection of it.
        /// </summary>
        public ITextBuffer RightBuffer { get; }

        /// <summary>
        /// Gets the buffer that shows the differences inline.
        /// </summary>
        public IProjectionBuffer InlineBuffer { get; }

        /// <summary>
        /// Gets the snapshot of the inline buffer that <see cref="CurrentSnapshotDifference"/> describes.
        /// </summary>
        public IProjectionSnapshot? CurrentInlineBufferSnapshot => CurrentSnapshotDifference?.InlineBufferSnapshot;

        /// <summary>
        /// Gets the last comparison.
        /// </summary>
        public ISnapshotDifference? CurrentSnapshotDifference { get; private set; }

        /// <summary>
        /// Gets or sets how the buffers are compared. Setting it compares them again.
        /// </summary>
        public StringDifferenceOptions DifferenceOptions {
            get => differenceOptions;
            set {
                differenceOptions = value;
                Schedule();
            }
        }

        /// <summary>
        /// Gets the options of the difference buffer, such as <see cref="DifferenceBufferOptions.IgnoreCaseId"/>.
        /// </summary>
        public IEditorOptions Options { get; }

        /// <summary>
        /// Gets whether the right and inline buffers may not be edited through this difference buffer.
        /// </summary>
        public bool IsEditingDisabled { get; }

        /// <summary>
        /// Gets whether the left side always shows the same buffer.
        /// </summary>
        public bool HasFixedBaseLeftBuffer { get; }

        /// <summary>
        /// Gets or sets the data model of the left side as given, or <see langword="null"/> for an empty left side.
        /// Setting it, when the left side is not fixed, shows the new buffer and compares again.
        /// </summary>
        /// <exception cref="InvalidOperationException">The setter is used while the left side is fixed.</exception>
        public ITextDataModel? InnerLeftDataModel {
            get => innerLeftModel;
            set => SetInnerLeftDataModel(value);
        }

        /// <summary>
        /// Gets the data model of the left side, whose data buffer is <see cref="LeftBuffer"/>.
        /// </summary>
        public ITextDataModel LeftDataModel => new TextDataModel(innerLeftModel?.DocumentBuffer ?? LeftBuffer, LeftBuffer);

        /// <summary>
        /// Gets the data model of the right side, whose data buffer is <see cref="RightBuffer"/>.
        /// </summary>
        public ITextDataModel RightDataModel => new TextDataModel(rightModel.DocumentBuffer, RightBuffer);

        /// <summary>
        /// Gets the data model of the inline buffer.
        /// </summary>
        public ITextDataModel InlineDataModel => new TextDataModel(rightModel.DocumentBuffer, InlineBuffer);

        /// <summary>
        /// Adds a predicate that hides some differences. Compares the buffers again.
        /// </summary>
        /// <param name="predicate">The predicate.</param>
        public void AddIgnoreDifferencePredicate(IgnoreDifferencePredicate predicate) {
            Requires.NotNull(predicate, nameof(predicate));
            predicates.Add(predicate);
            Schedule();
        }

        /// <summary>
        /// Removes a predicate. Compares the buffers again.
        /// </summary>
        /// <param name="predicate">The predicate.</param>
        /// <returns>Whether it was there.</returns>
        public bool RemoveIgnoreDifferencePredicate(IgnoreDifferencePredicate predicate) {
            bool removed = predicates.Remove(predicate);
            if (removed) {
                Schedule();
            }
            return removed;
        }

        /// <summary>
        /// Adds a transform of line texts before they are compared. Compares the buffers again.
        /// </summary>
        /// <param name="transform">The transform.</param>
        public void AddSnapshotLineTransform(SnapshotLineTransform transform) {
            Requires.NotNull(transform, nameof(transform));
            transforms.Add(transform);
            Schedule();
        }

        /// <summary>
        /// Removes a transform. Compares the buffers again.
        /// </summary>
        /// <param name="transform">The transform.</param>
        /// <returns>Whether it was there.</returns>
        public bool RemoveSnapshotLineTransform(SnapshotLineTransform transform) {
            bool removed = transforms.Remove(transform);
            if (removed) {
                Schedule();
            }
            return removed;
        }

        /// <summary>
        /// Shows another buffer on the left side, when the left side is not fixed.
        /// </summary>
        /// <param name="model">The data model of the new left buffer, or <see langword="null"/> for an empty left side.</param>
        /// <exception cref="InvalidOperationException">The left side is fixed.</exception>
        void SetInnerLeftDataModel(ITextDataModel? model) {
            if (HasFixedBaseLeftBuffer) {
                throw new InvalidOperationException("The left side of this difference buffer is fixed.");
            }
            ITextBuffer? old = BaseLeftBuffer;
            innerLeftModel = model;
            if (updateLeftProjection != null && LeftBuffer is IProjectionBuffer edit) {
                updateLeftProjection(edit, this, LeftDataModel);
            } else {
                Detach(LeftBuffer);
                LeftBuffer = factory.WrapReadOnly(model?.DataBuffer);
                LeftBuffer.Properties.AddProperty(typeof(IDifferenceBuffer), this);
                Attach(LeftBuffer);
            }
            BaseLeftBufferChanged?.Invoke(this, new BaseLeftBufferChangedEventArgs(old, BaseLeftBuffer));
            Update();
        }

        /// <summary>
        /// Stops comparing.
        /// </summary>
        public void Dispose() {
            if (disposed) {
                return;
            }
            disposed = true;
            Detach(LeftBuffer);
            Detach(RightBuffer);
            Options.OptionChanged -= OnOptionChanged;
            if (InlineBuffer is ProjectionBufferBase inline) {
                inline.EditSettled -= OnInlineEditSettled;
            }
        }

        void Attach(ITextBuffer buffer) => buffer.PostChanged += OnSourcePostChanged;

        void Detach(ITextBuffer buffer) => buffer.PostChanged -= OnSourcePostChanged;

        void OnSourcePostChanged(object? sender, EventArgs e) => Schedule();

        void OnOptionChanged(object? sender, EditorOptionChangedEventArgs e) => Schedule();

        void OnInlineEditSettled(object? sender, EventArgs e) {
            if (waitingForEdit) {
                waitingForEdit = false;
                Schedule();
            }
        }

        void Schedule() {
            if (disposed) {
                return;
            }
            if (InlineBuffer is ProjectionBufferBase inline && inline.IsApplyingEdit) {
                waitingForEdit = true;
                return;
            }
            Update();
        }

        /// <summary>
        /// Compares the buffers and updates the inline buffer.
        /// </summary>
        void Update() {
            ITextSnapshot left = LeftBuffer.CurrentSnapshot;
            ITextSnapshot right = RightBuffer.CurrentSnapshot;
            List<SnapshotLineTransform> transformsNow = transforms.ToList();
            List<IgnoreDifferencePredicate> predicatesNow = predicates.ToList();
            StringDifferenceOptions options = EffectiveOptions(out IEqualityComparer<string>? comparer);
            IHierarchicalDifferenceCollection raw = Compare(left, right, options, comparer, transformsNow);
            IHierarchicalDifferenceCollection lines = predicatesNow.Count == 0
                ? raw
                : new FilteredDifferenceCollection(raw, d => predicatesNow.Any(p => p(d, left, right)));

            ISnapshotDifference? before = CurrentSnapshotDifference;
            SnapshotDifference after = new(this, left, right, InlineBuffer.CurrentSnapshot, lines, differenceOptions, transformsNow, predicatesNow);
            SnapshotDifferenceChanging?.Invoke(this, new SnapshotDifferenceChangeEventArgs(before!, after));
            after.InlineBufferSnapshot = ApplyInlineSpans(BuildInlineSpans(left, right, lines));
            CurrentSnapshotDifference = after;
            SnapshotDifferenceChanged?.Invoke(this, new SnapshotDifferenceChangeEventArgs(before!, after));
        }

        StringDifferenceOptions EffectiveOptions(out IEqualityComparer<string>? comparer) {
            StringDifferenceOptions options = new(differenceOptions);
            if (options.DifferenceType == 0) {
                options.DifferenceType = StringDifferenceTypes.Line | StringDifferenceTypes.Word;
            }
            IgnoreWhiteSpaceBehavior whiteSpace = ReadOption(DifferenceBufferOptions.IgnoreWhiteSpaceBehaviorId, IgnoreWhiteSpaceBehavior.None);
            bool ignoreCase = ReadOption(DifferenceBufferOptions.IgnoreCaseId, false);
            if (whiteSpace == IgnoreWhiteSpaceBehavior.IgnoreTrimWhiteSpace) {
                options.IgnoreTrimWhiteSpace = true;
            }
            comparer = null;
            if (whiteSpace == IgnoreWhiteSpaceBehavior.IgnoreAllWhiteSpace || ignoreCase) {
                comparer = new LineComparer(whiteSpace == IgnoreWhiteSpaceBehavior.IgnoreAllWhiteSpace, ignoreCase);
            }
            return options;
        }

        T ReadOption<T>(EditorOptionKey<T> key, T fallback) {
            try {
                return Options.GetOptionValue(key);
            } catch (ArgumentException) {
                return fallback;
            }
        }

        IHierarchicalDifferenceCollection Compare(ITextSnapshot left, ITextSnapshot right, StringDifferenceOptions options, IEqualityComparer<string>? comparer, List<SnapshotLineTransform> transformsNow) {
            Func<ITextSnapshotLine, string> lineText = line => {
                string text = line.GetText();
                foreach (SnapshotLineTransform transform in transformsNow) {
                    text = transform(line, text);
                }
                return text;
            };
            SnapshotSpan leftAll = new(left, 0, left.Length);
            SnapshotSpan rightAll = new(right, 0, right.Length);
            ITextDifferencingService service = factory.DifferencingSelector.GetTextDifferencingService(right.ContentType);
            if (service is ITextDifferencingService2 service2) {
                return service2.DiffSnapshotSpans(leftAll, rightAll, options, lineText, comparer);
            }
            return comparer == null
                ? service.DiffSnapshotSpans(leftAll, rightAll, options, lineText)
                : new TextDifferencingService().DiffSnapshotSpans(leftAll, rightAll, options, lineText, comparer);
        }

        /// <summary>
        /// Lists the source spans of the inline buffer: matched lines from the right, then for each difference the
        /// removed lines from the left and the added lines from the right.
        /// </summary>
        List<object> BuildInlineSpans(ITextSnapshot left, ITextSnapshot right, IHierarchicalDifferenceCollection lines) {
            List<object> spans = new();
            int rightLine = 0;
            foreach (Difference d in lines.Differences) {
                AddLines(spans, right, Span.FromBounds(rightLine, d.Right.Start));
                AddLines(spans, left, d.Left);
                AddLines(spans, right, d.Right);
                rightLine = d.Right.End;
            }
            AddLines(spans, right, Span.FromBounds(rightLine, Math.Max(rightLine, right.LineCount)));
            return spans;
        }

        void AddLines(List<object> spans, ITextSnapshot snapshot, Span lines) {
            SnapshotSpan extent = SnapshotDifference.LineSpan(snapshot, lines);
            if (extent.IsEmpty) {
                return;
            }
            // A block that ends without a line break (the end of its buffer) gets one, so the next block starts on a line of its own.
            if (spans.Count > 0 && spans[spans.Count - 1] is SnapshotSpan previous && !EndsWithLineBreak(previous)) {
                spans.Add(lineBreak);
            }
            spans.Add(extent);
        }

        static bool EndsWithLineBreak(SnapshotSpan span) {
            if (span.IsEmpty) {
                return true;
            }
            char last = span.Snapshot[span.End.Position - 1];
            return last == '\n' || last == '\r' || last == (char)0x0085 || last == (char)0x2028 || last == (char)0x2029;
        }

        /// <summary>
        /// Gives the inline buffer the new source spans, replacing only those that differ from the current ones.
        /// </summary>
        IProjectionSnapshot ApplyInlineSpans(List<object> entries) {
            IProjectionSnapshot current = InlineBuffer.CurrentSnapshot;
            IList<SnapshotSpan> old = current.GetSourceSpans();
            int prefix = 0;
            while (prefix < old.Count && prefix < entries.Count && Same(old[prefix], entries[prefix])) {
                prefix++;
            }
            int suffix = 0;
            while (suffix < (old.Count - prefix) && suffix < (entries.Count - prefix) && Same(old[old.Count - 1 - suffix], entries[entries.Count - 1 - suffix])) {
                suffix++;
            }
            int replaced = old.Count - prefix - suffix;
            List<object> inserted = new();
            for (int i = prefix; i < entries.Count - suffix; i++) {
                inserted.Add(entries[i] is SnapshotSpan s ? s.Snapshot.CreateTrackingSpan(s.Span, SpanTrackingMode.EdgeExclusive) : entries[i]);
            }
            if (replaced == 0 && inserted.Count == 0) {
                return current;
            }
            return InlineBuffer.ReplaceSpans(prefix, replaced, inserted, EditOptions.None, this);
        }

        bool Same(SnapshotSpan old, object entry) {
            ITextBuffer source = old.Snapshot.TextBuffer;
            if (entry is SnapshotSpan span) {
                return ReferenceEquals(source, span.Snapshot.TextBuffer) && old.Span == span.Span;
            }
            // A literal line break is the same as one that is already there.
            return !ReferenceEquals(source, LeftBuffer) && !ReferenceEquals(source, RightBuffer) && old.GetText() == (string)entry;
        }

        static void MakeReadOnly(ITextBuffer buffer) {
            using IReadOnlyRegionEdit edit = buffer.CreateReadOnlyRegionEdit();
            edit.CreateReadOnlyRegion(new Span(0, buffer.CurrentSnapshot.Length), SpanTrackingMode.EdgeInclusive, EdgeInsertionMode.Deny);
            edit.Apply();
        }

        /// <summary>
        /// Compares lines ignoring case, all white space, or both.
        /// </summary>
        sealed class LineComparer : IEqualityComparer<string> {
            readonly bool ignoreWhiteSpace;
            readonly StringComparer inner;

            public LineComparer(bool ignoreWhiteSpace, bool ignoreCase) {
                this.ignoreWhiteSpace = ignoreWhiteSpace;
                inner = ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            }

            public bool Equals(string? x, string? y) => inner.Equals(Normalize(x), Normalize(y));

            public int GetHashCode(string obj) => inner.GetHashCode(Normalize(obj)!);

            string? Normalize(string? s) => s == null || !ignoreWhiteSpace ? s : new string(s.Where(c => !char.IsWhiteSpace(c)).ToArray());
        }
    }
}
