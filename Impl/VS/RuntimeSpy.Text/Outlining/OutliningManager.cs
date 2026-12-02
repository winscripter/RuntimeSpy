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
using Microsoft.VisualStudio.Text.Outlining;
using Microsoft.VisualStudio.Text.Projection;
using Microsoft.VisualStudio.Text.Tagging;
using RuntimeSpy.Text.Projection;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;

namespace RuntimeSpy.Text.Outlining {
    /// <summary>
    /// Gives the outlining manager of a text view whose visual buffer is an elision buffer over its edit buffer.
    /// </summary>
    [Export(typeof(IOutliningManagerService))]
    public sealed class OutliningManagerService : IOutliningManagerService {
        readonly IBufferTagAggregatorFactoryService tagAggregatorFactory;

        /// <summary>
        /// Creates the service.
        /// </summary>
        /// <param name="tagAggregatorFactory">Creates the aggregators of outlining region tags.</param>
        [ImportingConstructor]
        public OutliningManagerService(IBufferTagAggregatorFactoryService tagAggregatorFactory) {
            this.tagAggregatorFactory = tagAggregatorFactory ?? throw new ArgumentNullException(nameof(tagAggregatorFactory));
        }

        /// <summary>
        /// Gets the outlining manager of a view, made the first time and disposed when the view closes.
        /// </summary>
        /// <param name="textView">The view.</param>
        /// <returns>The manager, or <see langword="null"/> when the view cannot hide text: its visual buffer is not an elision buffer over its edit buffer.</returns>
        public IOutliningManager? GetOutliningManager(ITextView textView) {
            Requires.NotNull(textView, nameof(textView));
            if (textView.IsClosed || textView.TextViewModel.VisualBuffer is not IElisionBuffer elision || !ReferenceEquals(elision.SourceBuffer, textView.TextViewModel.EditBuffer)) {
                return null;
            }
            return textView.Properties.GetOrCreateSingletonProperty(typeof(OutliningManager), () => {
                OutliningManager manager = new(textView, elision, tagAggregatorFactory.CreateTagAggregator<IOutliningRegionTag>(textView.TextViewModel.EditBuffer));
                textView.Closed += (sender, e) => manager.Dispose();
                return manager;
            });
        }
    }

    /// <summary>
    /// Collapses and expands the outlining regions of a view by hiding their text in the view's elision buffer.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The regions are the <see cref="IOutliningRegionTag"/> tags of the edit buffer. A collapsed region hides
    /// its whole extent; its <see cref="ICollapsible.CollapsedForm"/> is for the user interface to show in its
    /// place. Regions collapsed inside a collapsed region stay collapsed when it expands.
    /// </para>
    /// <para>
    /// A collapsed region expands when its text is edited, and when its tagger stops reporting it. Regions that
    /// are collapsed by default are collapsed the first time the taggers report any region.
    /// </para>
    /// </remarks>
    sealed class OutliningManager : IOutliningManager {
        readonly ITextView view;
        readonly IElisionBuffer elision;
        readonly ITagAggregator<IOutliningRegionTag> tags;
        readonly List<Collapsed> collapsed = new();
        bool enabled = true;
        bool defaultsApplied;
        bool disposed;

        public OutliningManager(ITextView view, IElisionBuffer elision, ITagAggregator<IOutliningRegionTag> tags) {
            this.view = view;
            this.elision = elision;
            this.tags = tags;
            tags.BatchedTagsChanged += OnTagsChanged;
            elision.SourceBuffer.Changed += OnSourceChanged;
            ApplyDefaults();
        }

        public event EventHandler<RegionsChangedEventArgs>? RegionsChanged;

        public event EventHandler<RegionsExpandedEventArgs>? RegionsExpanded;

        public event EventHandler<RegionsCollapsedEventArgs>? RegionsCollapsed;

        public event EventHandler<OutliningEnabledEventArgs>? OutliningEnabledChanged;

        public bool Enabled {
            get => enabled;
            set {
                CheckOpen();
                if (enabled == value) {
                    return;
                }
                if (!value) {
                    ExpandAll(new SnapshotSpan(Snapshot, 0, Snapshot.Length), _ => true);
                }
                enabled = value;
                Raise(OutliningEnabledChanged, new OutliningEnabledEventArgs(value));
                Raise(RegionsChanged, new RegionsChangedEventArgs(new SnapshotSpan(Snapshot, 0, Snapshot.Length)));
            }
        }

        ITextSnapshot Snapshot => elision.SourceBuffer.CurrentSnapshot;

        public IEnumerable<ICollapsible> GetAllRegions(SnapshotSpan span) => GetAllRegions(span, false);

        public IEnumerable<ICollapsible> GetAllRegions(SnapshotSpan span, bool exposedRegionsOnly) {
            return GetAllRegions(new NormalizedSnapshotSpanCollection(span), exposedRegionsOnly);
        }

        public IEnumerable<ICollapsible> GetAllRegions(NormalizedSnapshotSpanCollection spans) => GetAllRegions(spans, false);

        public IEnumerable<ICollapsible> GetAllRegions(NormalizedSnapshotSpanCollection spans, bool exposedRegionsOnly) {
            Requires.NotNull(spans, nameof(spans));
            CheckOpen();
            if (!enabled || spans.Count == 0) {
                return Array.Empty<ICollapsible>();
            }
            ITextSnapshot snapshot = Snapshot;
            NormalizedSnapshotSpanCollection current = Translate(spans, snapshot);
            List<ICollapsible> result = new();
            foreach ((SnapshotSpan extent, IOutliningRegionTag tag) in Regions(current, snapshot)) {
                Collapsed? existing = collapsed.FirstOrDefault(c => c.Extent.GetSpan(snapshot) == extent);
                if (exposedRegionsOnly && IsHidden(extent, existing)) {
                    continue;
                }
                result.Add((ICollapsible?)existing ?? new Collapsible(snapshot.CreateTrackingSpan(extent, SpanTrackingMode.EdgeExclusive), tag, false));
            }
            return result.OrderBy(r => r.Extent.GetStartPoint(snapshot).Position).ThenByDescending(r => r.Extent.GetEndPoint(snapshot).Position).ToList();
        }

        public IEnumerable<ICollapsed> GetCollapsedRegions(SnapshotSpan span) => GetCollapsedRegions(span, false);

        public IEnumerable<ICollapsed> GetCollapsedRegions(SnapshotSpan span, bool exposedRegionsOnly) {
            return GetCollapsedRegions(new NormalizedSnapshotSpanCollection(span), exposedRegionsOnly);
        }

        public IEnumerable<ICollapsed> GetCollapsedRegions(NormalizedSnapshotSpanCollection spans) => GetCollapsedRegions(spans, false);

        public IEnumerable<ICollapsed> GetCollapsedRegions(NormalizedSnapshotSpanCollection spans, bool exposedRegionsOnly) {
            Requires.NotNull(spans, nameof(spans));
            CheckOpen();
            if (spans.Count == 0) {
                return Array.Empty<ICollapsed>();
            }
            ITextSnapshot snapshot = Snapshot;
            NormalizedSnapshotSpanCollection current = Translate(spans, snapshot);
            return collapsed
                .Where(c => current.IntersectsWith(new NormalizedSnapshotSpanCollection(c.Extent.GetSpan(snapshot))))
                .Where(c => !exposedRegionsOnly || !IsHidden(c.Extent.GetSpan(snapshot), c))
                .OrderBy(c => c.Extent.GetStartPoint(snapshot).Position)
                .Cast<ICollapsed>()
                .ToList();
        }

        public ICollapsed? TryCollapse(ICollapsible collapsible) {
            Requires.NotNull(collapsible, nameof(collapsible));
            CheckOpen();
            if (!enabled || collapsible.IsCollapsed || !collapsible.IsCollapsible) {
                return null;
            }
            Collapsed region = Collapse(collapsible);
            UpdateElision();
            Raise(RegionsCollapsed, new RegionsCollapsedEventArgs(new ICollapsed[] { region }));
            return region;
        }

        public ICollapsible Expand(ICollapsed collapsible) {
            Requires.NotNull(collapsible, nameof(collapsible));
            CheckOpen();
            if (collapsible is not Collapsed region || !collapsed.Contains(region)) {
                throw new InvalidOperationException("The region is not collapsed in this outlining manager.");
            }
            ICollapsible expanded = Remove(region);
            UpdateElision();
            Raise(RegionsExpanded, new RegionsExpandedEventArgs(new[] { expanded }));
            return expanded;
        }

        public IEnumerable<ICollapsed> CollapseAll(SnapshotSpan match, Predicate<ICollapsible> collapsiblePredicate) {
            Requires.NotNull(collapsiblePredicate, nameof(collapsiblePredicate));
            CheckOpen();
            if (!enabled) {
                return Array.Empty<ICollapsed>();
            }
            List<ICollapsed> done = new();
            foreach (ICollapsible region in GetAllRegions(match)) {
                if (!region.IsCollapsed && region.IsCollapsible && collapsiblePredicate(region)) {
                    done.Add(Collapse(region));
                }
            }
            if (done.Count > 0) {
                UpdateElision();
                Raise(RegionsCollapsed, new RegionsCollapsedEventArgs(done));
            }
            return done;
        }

        public IEnumerable<ICollapsible> ExpandAll(SnapshotSpan match, Predicate<ICollapsed> collapsedPredicate) {
            Requires.NotNull(collapsedPredicate, nameof(collapsedPredicate));
            CheckOpen();
            List<ICollapsible> done = new();
            foreach (Collapsed region in GetCollapsedRegions(match).Cast<Collapsed>().ToList()) {
                if (collapsedPredicate(region)) {
                    done.Add(Remove(region));
                }
            }
            if (done.Count > 0) {
                UpdateElision();
                Raise(RegionsExpanded, new RegionsExpandedEventArgs(done));
            }
            return done;
        }

        public void Dispose() {
            if (disposed) {
                return;
            }
            disposed = true;
            tags.BatchedTagsChanged -= OnTagsChanged;
            elision.SourceBuffer.Changed -= OnSourceChanged;
            tags.Dispose();
        }

        /// <summary>
        /// Gets the regions the taggers report in some spans, once each, at their extents in a snapshot.
        /// </summary>
        IEnumerable<(SnapshotSpan Extent, IOutliningRegionTag Tag)> Regions(NormalizedSnapshotSpanCollection spans, ITextSnapshot snapshot) {
            HashSet<Span> seen = new();
            foreach (IMappingTagSpan<IOutliningRegionTag> tagSpan in tags.GetTags(spans)) {
                NormalizedSnapshotSpanCollection mapped = tagSpan.Span.GetSpans(snapshot);
                if (mapped.Count == 0) {
                    continue;
                }
                SnapshotSpan extent = new(mapped[0].Start, mapped[mapped.Count - 1].End);
                if (!extent.IsEmpty && seen.Add(extent.Span)) {
                    yield return (extent, tagSpan.Tag);
                }
            }
        }

        bool IsHidden(SnapshotSpan extent, Collapsed? self) {
            ITextSnapshot snapshot = extent.Snapshot;
            foreach (Collapsed c in collapsed) {
                if (ReferenceEquals(c, self)) {
                    continue;
                }
                SnapshotSpan other = c.Extent.GetSpan(snapshot);
                if (other.Contains(extent) && other != extent) {
                    return true;
                }
            }
            return false;
        }

        Collapsed Collapse(ICollapsible collapsible) {
            Collapsed region = new(collapsible.Extent, collapsible.Tag, this);
            collapsed.Add(region);
            return region;
        }

        ICollapsible Remove(Collapsed region) {
            collapsed.Remove(region);
            region.Expanded = true;
            return new Collapsible(region.Extent, region.Tag, false);
        }

        /// <summary>
        /// Hides exactly the text of the collapsed regions.
        /// </summary>
        void UpdateElision() {
            ITextSnapshot snapshot = Snapshot;
            NormalizedSpanCollection hide = new(collapsed.Select(c => c.Extent.GetSpan(snapshot).Span));
            NormalizedSpanCollection show = NormalizedSpanCollection.Difference(new NormalizedSpanCollection(new Span(0, snapshot.Length)), hide);
            elision.ModifySpans(hide.Count == 0 ? null : hide, show.Count == 0 ? null : show);
        }

        void ApplyDefaults() {
            if (defaultsApplied || !enabled) {
                return;
            }
            ITextSnapshot snapshot = Snapshot;
            List<(SnapshotSpan Extent, IOutliningRegionTag Tag)> regions = Regions(new NormalizedSnapshotSpanCollection(new SnapshotSpan(snapshot, 0, snapshot.Length)), snapshot).ToList();
            if (regions.Count == 0) {
                return;
            }
            defaultsApplied = true;
            List<ICollapsed> done = new();
            foreach ((SnapshotSpan extent, IOutliningRegionTag tag) in regions) {
                if (tag.IsDefaultCollapsed) {
                    done.Add(Collapse(new Collapsible(snapshot.CreateTrackingSpan(extent, SpanTrackingMode.EdgeExclusive), tag, false)));
                }
            }
            if (done.Count > 0) {
                UpdateElision();
                Raise(RegionsCollapsed, new RegionsCollapsedEventArgs(done));
            }
        }

        void OnTagsChanged(object? sender, BatchedTagsChangedEventArgs e) {
            if (disposed) {
                return;
            }
            ITextSnapshot snapshot = Snapshot;
            List<SnapshotSpan> changed = e.Spans.SelectMany(s => s.GetSpans(snapshot)).ToList();
            if (changed.Count == 0) {
                return;
            }
            NormalizedSnapshotSpanCollection spans = new(changed);
            // A collapsed region the taggers no longer report is gone.
            HashSet<Span> reported = new(Regions(spans, snapshot).Select(r => r.Extent.Span));
            List<ICollapsible> removed = new();
            foreach (Collapsed region in collapsed.ToList()) {
                SnapshotSpan extent = region.Extent.GetSpan(snapshot);
                if (spans.IntersectsWith(new NormalizedSnapshotSpanCollection(extent)) && !reported.Contains(extent.Span)) {
                    removed.Add(Remove(region));
                }
            }
            if (removed.Count > 0) {
                UpdateElision();
                Raise(RegionsExpanded, new RegionsExpandedEventArgs(removed, true));
            }
            ApplyDefaults();
            if (enabled) {
                Raise(RegionsChanged, new RegionsChangedEventArgs(new SnapshotSpan(spans[0].Start, spans[spans.Count - 1].End)));
            }
        }

        void OnSourceChanged(object? sender, TextContentChangedEventArgs e) {
            if (disposed || collapsed.Count == 0) {
                return;
            }
            ITextSnapshot after = e.After;
            List<ICollapsible> touched = new();
            foreach (Collapsed region in collapsed.ToList()) {
                SnapshotSpan extent = region.Extent.GetSpan(after);
                foreach (ITextChange change in e.Changes) {
                    Span edited = new(change.NewPosition, change.NewLength);
                    bool inside = edited.Length == 0 ? (edited.Start > extent.Start && edited.Start < extent.End) : extent.Span.IntersectsWith(edited) && edited.Start < extent.End && edited.End > extent.Start;
                    if (inside || extent.IsEmpty) {
                        touched.Add(Remove(region));
                        break;
                    }
                }
            }
            if (touched.Count == 0) {
                return;
            }
            if (elision is ProjectionBufferBase { IsApplyingEdit: true } projection) {
                // The edit came through the elision buffer: change its spans once the edit is done.
                void Settled(object? s, EventArgs a) {
                    projection.EditSettled -= Settled;
                    if (!disposed) {
                        UpdateElision();
                        Raise(RegionsExpanded, new RegionsExpandedEventArgs(touched));
                    }
                }
                projection.EditSettled += Settled;
                return;
            }
            UpdateElision();
            Raise(RegionsExpanded, new RegionsExpandedEventArgs(touched));
        }

        void Raise<TArgs>(EventHandler<TArgs>? handlers, TArgs args) where TArgs : EventArgs {
            if (handlers == null) {
                return;
            }
            foreach (EventHandler<TArgs> handler in handlers.GetInvocationList()) {
                try {
                    handler(this, args);
                } catch (Exception ex) {
                    ExtensionErrorHandler.Default.HandleError(handler, ex);
                }
            }
        }

        void CheckOpen() {
            if (disposed) {
                throw new ObjectDisposedException(nameof(OutliningManager));
            }
        }

        static NormalizedSnapshotSpanCollection Translate(NormalizedSnapshotSpanCollection spans, ITextSnapshot snapshot) {
            if (ReferenceEquals(spans[0].Snapshot, snapshot)) {
                return spans;
            }
            return new NormalizedSnapshotSpanCollection(spans.Select(s => s.TranslateTo(snapshot, SpanTrackingMode.EdgeInclusive)));
        }

        /// <summary>
        /// A region that is not collapsed.
        /// </summary>
        sealed class Collapsible : ICollapsible {
            public Collapsible(ITrackingSpan extent, IOutliningRegionTag tag, bool isCollapsed) {
                Extent = extent;
                Tag = tag;
                IsCollapsed = isCollapsed;
            }

            public ITrackingSpan Extent { get; }

            public bool IsCollapsed { get; }

            public bool IsCollapsible => true;

            public object CollapsedForm => Tag.CollapsedForm!;

            public object CollapsedHintForm => Tag.CollapsedHintForm!;

            public IOutliningRegionTag Tag { get; }
        }

        /// <summary>
        /// A collapsed region.
        /// </summary>
        sealed class Collapsed : ICollapsed {
            readonly OutliningManager owner;

            public Collapsed(ITrackingSpan extent, IOutliningRegionTag tag, OutliningManager owner) {
                Extent = extent;
                Tag = tag;
                this.owner = owner;
            }

            public ITrackingSpan Extent { get; }

            public bool IsCollapsed => !Expanded;

            public bool IsCollapsible => true;

            public object CollapsedForm => Tag.CollapsedForm!;

            public object CollapsedHintForm => Tag.CollapsedHintForm!;

            public IOutliningRegionTag Tag { get; }

            public bool Expanded { get; set; }

            public IEnumerable<ICollapsed> CollapsedChildren {
                get {
                    ITextSnapshot snapshot = owner.Snapshot;
                    SnapshotSpan extent = Extent.GetSpan(snapshot);
                    return owner.collapsed.Where(c => !ReferenceEquals(c, this) && extent.Contains(c.Extent.GetSpan(snapshot))).ToList();
                }
            }
        }
    }
}
