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

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation.Analysis {
    /// <summary>
    /// Where the types and members of the Analyzer window come from: a project.
    /// </summary>
    public interface IAnalyzerSource {
        /// <summary>
        /// Finds out something about a type or member. See <see cref="AnalysisRequest"/>.
        /// </summary>
        Task<AnalysisResult> AnalyzeAsync(string path, int token, AnalysisKind kind, Action<string> reportStep, CancellationToken cancellationToken);

        /// <summary>
        /// Shows the code of a type or member.
        /// </summary>
        /// <param name="item">The type or member.</param>
        /// <param name="use">What to scroll to in its code, or null for its definition.</param>
        /// <param name="newTab">Whether to use a new tab.</param>
        Task OpenAsync(AnalyzedItem item, AnalyzedItem? use, bool newTab);
    }

    /// <summary>
    /// What the Analyzer window shows: types and members, what can be found out about each, and below that the
    /// results, which are types and members again. Searches run when they are expanded.
    /// </summary>
    public sealed class AnalyzerTree {
        readonly List<AnalyzerNode> roots = [];

        public IReadOnlyList<AnalyzerNode> Roots => roots;
        public AnalyzerNode? Selected { get; set; }

        /// <summary>
        /// Raised when nodes were added, removed, or look different.
        /// </summary>
        public event Action? Changed;

        /// <summary>
        /// Adds a type or member. If it is there already, it is just selected.
        /// </summary>
        /// <returns>A task that completes when it is known what can be found out about it. It does not fail.</returns>
        public Task AddAsync(IAnalyzerSource source, string path, int token, string title) {
            if (roots.OfType<AnalyzedItemNode>().FirstOrDefault(x => x.Source == source && x.Path == path && x.Token == token) is AnalyzedItemNode known) {
                Selected = known;
                known.IsExpanded = true;
                Changed?.Invoke();
                return Task.CompletedTask;
            }
            AnalyzedItemNode node = new(this, source, path, token, title);
            roots.Add(node);
            Selected = node;
            return node.LoadAsync();
        }

        /// <summary>
        /// Removes a type or member that was added, and stops its searches.
        /// </summary>
        public void Remove(AnalyzerNode node) {
            int index = roots.IndexOf(node);
            if (index < 0) {
                return;
            }
            roots.RemoveAt(index);
            node.Cancel();
            Selected = roots.Count == 0 ? null : roots[Math.Min(index, roots.Count - 1)];
            Changed?.Invoke();
        }

        public void Clear() {
            AnalyzerNode[] removed = [.. roots];
            roots.Clear();
            Selected = null;
            foreach (AnalyzerNode node in removed) {
                node.Cancel();
            }
            Changed?.Invoke();
        }

        /// <summary>
        /// Gets the nodes that are not below a collapsed one, from top to bottom.
        /// </summary>
        public List<AnalyzerNode> GetVisibleNodes() {
            List<AnalyzerNode> visible = [];
            Add(roots);
            return visible;

            void Add(IEnumerable<AnalyzerNode> nodes) {
                foreach (AnalyzerNode node in nodes) {
                    visible.Add(node);
                    if (node.IsExpanded) {
                        Add(node.Children);
                    }
                }
            }
        }

        internal void OnChanged() => Changed?.Invoke();
    }

    /// <summary>
    /// A row of the Analyzer window.
    /// </summary>
    public abstract class AnalyzerNode {
        private protected AnalyzerNode(AnalyzerTree tree, AnalyzerNode? parent) {
            Tree = tree;
            Parent = parent;
            Depth = parent is null ? 0 : parent.Depth + 1;
        }

        public AnalyzerTree Tree { get; }
        public AnalyzerNode? Parent { get; }
        public int Depth { get; }
        public IReadOnlyList<AnalyzerNode> Children { get; private protected set; } = [];
        public virtual bool IsExpandable => Children.Count > 0;
        public bool IsExpanded { get; internal set; }

        /// <summary>
        /// Expands the node, or collapses it.
        /// </summary>
        /// <returns>A task that completes when its children are there. It does not fail.</returns>
        public virtual Task ToggleAsync() {
            IsExpanded = !IsExpanded && IsExpandable;
            Tree.OnChanged();
            return Task.CompletedTask;
        }

        /// <summary>
        /// Stops the searches of the node and those below it.
        /// </summary>
        public virtual void Cancel() {
            foreach (AnalyzerNode child in Children) {
                child.Cancel();
            }
        }
    }

    /// <summary>
    /// A type or member.
    /// </summary>
    public sealed class AnalyzedItemNode : AnalyzerNode {
        readonly CancellationTokenSource cancellation = new();

        internal AnalyzedItemNode(AnalyzerTree tree, IAnalyzerSource source, string path, int token, string title) : base(tree, null) {
            Source = source;
            Path = path;
            Token = token;
            Title = title;
        }

        internal AnalyzedItemNode(AnalysisNode parent, AnalyzedItem item) : base(parent.Tree, parent) {
            Source = parent.Owner.Source;
            Path = item.Path;
            Token = item.Token;
            Title = item.Name;
            Show(item);
        }

        public IAnalyzerSource Source { get; }
        public string Path { get; }
        public int Token { get; }
        public string Title { get; }

        /// <summary>
        /// The type or member, or null while it is looked up.
        /// </summary>
        public AnalyzedItem? Item { get; private set; }

        /// <summary>
        /// Shows its code: for a result, the place that uses what was analyzed.
        /// </summary>
        /// <param name="newTab">Whether to use a new tab.</param>
        public Task OpenAsync(bool newTab) {
            if (Item is null) {
                return Task.CompletedTask;
            }
            AnalyzedItem? use = Parent is AnalysisNode { Kind: AnalysisKind.UsedBy or AnalysisKind.ReadBy or AnalysisKind.AssignedBy
                or AnalysisKind.RaisedBy or AnalysisKind.InstantiatedBy } analysis ? analysis.Owner.Item : null;
            return Source.OpenAsync(Item, use, newTab);
        }

        public override void Cancel() {
            cancellation.Cancel();
            base.Cancel();
        }

        internal async Task LoadAsync() {
            MessageNode message = new(this, "Loading...", MessageKind.Progress);
            Children = [message];
            IsExpanded = true;
            Tree.OnChanged();
            try {
                AnalysisResult result = await Source.AnalyzeAsync(Path, Token, AnalysisKind.None, step => {
                    message.Text = step;
                    Tree.OnChanged();
                }, cancellation.Token);
                Show(result.Items[0]);
            } catch (OperationCanceledException) when (cancellation.IsCancellationRequested) {
                Tree.Remove(this);
            } catch (Exception ex) {
                Console.WriteLine(ex);
                Children = [new MessageNode(this, ex.Message, MessageKind.Error)];
            }
            Tree.OnChanged();
        }

        void Show(AnalyzedItem item) {
            Item = item;
            Children = item.Kind is AsmItemKind.Constant or AsmItemKind.EnumMember
                ? [new MessageNode(this, "Compilers copy the value of a constant to where it is used, so its uses cannot be found.", MessageKind.Note)]
                : [.. Enum.GetValues<AnalysisKind>().Where(x => x != AnalysisKind.None && item.Analyses.HasFlag(x)).Select(x => new AnalysisNode(this, x))];
        }
    }

    /// <summary>
    /// Something that can be found out about a type or member. Its children are the results.
    /// </summary>
    public sealed class AnalysisNode : AnalyzerNode {
        CancellationTokenSource? cancellation;

        internal AnalysisNode(AnalyzedItemNode owner, AnalysisKind kind) : base(owner.Tree, owner) {
            Owner = owner;
            Kind = kind;
        }

        public AnalyzedItemNode Owner { get; }
        public AnalysisKind Kind { get; }
        public override bool IsExpandable => true;

        /// <summary>
        /// How many results there are, or null if it is not known yet.
        /// </summary>
        public int? Count { get; private set; }

        /// <summary>
        /// Whether there are more results than <see cref="Count"/>, which are not shown.
        /// </summary>
        public bool IsTruncated { get; private set; }

        public string Label => Kind switch {
            AnalysisKind.UsedBy => "Used By",
            AnalysisKind.Uses => "Uses",
            AnalysisKind.ReadBy => "Read By",
            AnalysisKind.AssignedBy => "Assigned By",
            AnalysisKind.RaisedBy => "Raised By",
            AnalysisKind.InstantiatedBy => "Instantiated By",
            AnalysisKind.DerivedTypes => "Derived Types",
            AnalysisKind.ImplementedBy => "Implemented By",
            AnalysisKind.Overrides => "Overrides",
            _ => "Overridden By"
        };

        public override async Task ToggleAsync() {
            if (cancellation is not null || Count is not null) {
                await base.ToggleAsync();       // a search goes on while it is collapsed
                return;
            }
            await SearchAsync();
        }

        /// <summary>
        /// Searches again, as the assemblies of the project may have changed.
        /// </summary>
        /// <returns>A task that completes when the search is over, however it ended. It does not fail.</returns>
        public async Task SearchAsync() {
            Cancel();
            CancellationTokenSource current = new();
            cancellation = current;
            Count = null;
            MessageNode message = new(this, "Searching...", MessageKind.Progress);
            Children = [message];
            IsExpanded = true;
            Tree.OnChanged();
            try {
                AnalysisResult result = await Owner.Source.AnalyzeAsync(Owner.Path, Owner.Token, Kind, step => {
                    message.Text = step;
                    Tree.OnChanged();
                }, current.Token);
                if (cancellation == current) {
                    Show(result);
                }
            } catch (OperationCanceledException) when (current.IsCancellationRequested) {
                if (cancellation == current) {
                    Children = [];
                    IsExpanded = false;
                }
            } catch (Exception ex) {
                Console.WriteLine(ex);
                if (cancellation == current) {
                    Children = [new MessageNode(this, ex.Message, MessageKind.Error)];
                }
            }
            if (cancellation == current) {
                cancellation = null;
                Tree.OnChanged();
            }
        }

        public override void Cancel() {
            cancellation?.Cancel();
            base.Cancel();
        }

        void Show(AnalysisResult result) {
            Count = result.Items.Count;
            IsTruncated = result.IsTruncated;
            List<AnalyzerNode> children = [.. result.Items.Select(x => new AnalyzedItemNode(this, x))];
            if (children.Count == 0) {
                children.Add(new MessageNode(this, Kind == AnalysisKind.UsedBy && Owner.Item!.Analyses.HasFlag(AnalysisKind.Overrides)
                    ? "Nothing found. Compilers write a call of an override as a call of the method it overrides: analyze that one, too."
                    : "Nothing found in the assemblies of the project.", MessageKind.Note));
            } else if (result.IsTruncated) {
                children.Add(new MessageNode(this, $"There are more. Only the first {result.Items.Count:N0} are shown.", MessageKind.Note));
            }
            Children = children;
        }
    }

    public enum MessageKind {
        Note,
        Error,

        /// <summary>
        /// Something is being done, which <see cref="AnalyzerNode.Cancel"/> of the parent stops.
        /// </summary>
        Progress
    }

    /// <summary>
    /// A text for the user, in the place of results.
    /// </summary>
    public sealed class MessageNode : AnalyzerNode {
        internal MessageNode(AnalyzerNode parent, string text, MessageKind kind) : base(parent.Tree, parent) {
            Text = text;
            Kind = kind;
        }

        public string Text { get; internal set; }
        public MessageKind Kind { get; }
    }
}
