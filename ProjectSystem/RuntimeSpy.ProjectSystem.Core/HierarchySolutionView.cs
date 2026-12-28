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

using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.ImageCatalog;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// An item of Solution Explorer that stands for a node of the solution or of one of its projects.
    /// </summary>
    public sealed class SolutionHierarchyItem : HierarchyItem {
        internal SolutionHierarchyItem(VSHierarchyNode node, string caption, string icon) : base(caption) {
            Node = node;
            this.icon = icon;
            // The tag is the identity of an item, so an item rebuilt for the same node equals the old one.
            tag = node;
            isRenameable = node is SolutionItemNode { IsProject: false } or CustomHierarchyNode { CanRename: true };
        }

        public VSHierarchyNode Node { get; }

        /// <summary>
        /// Whether a double-click opens the item, even if it has children. Otherwise it expands or collapses it.
        /// </summary>
        public bool CanOpen => Node is SolutionItemNode { IsFile: true } or ProjectItemNode { IsFolder: false } or CustomHierarchyNode { CanOpen: true };

        /// <summary>
        /// Whether a single click does what a double-click does otherwise.
        /// </summary>
        public bool OpensOnClick => Node is CustomHierarchyNode { OpensOnClick: true };

        /// <summary>
        /// Whether the item is expanded. This is stored in the node, so it survives a rebuild of the view.
        /// </summary>
        public override bool IsExpanded => Node.IsExpanded;

        public override bool IsExpandable => Children.Count > 0 || Node is LazyHierarchyNode { IsLoaded: false };

        public override IEnumerable<string> Classes => Node.Classes;

        public override void Expand() {
            Node.IsExpanded = true;
            base.Expand();
        }

        public override void Collapse() {
            Node.IsExpanded = false;
            base.Collapse();
        }

        public override void Complement() {
            if (IsExpanded) {
                Collapse();
            } else {
                Expand();
            }
        }

        public override HierarchyItem RecreateWithChildren(IList<HierarchyItem> newChildren) {
            return new SolutionHierarchyItem(Node, name, icon!) { Children = newChildren };
        }
    }

    /// <summary>
    /// <para>
    ///   The solution view of Solution Explorer, over the hierarchy of a <see cref="Solution"/>. It follows
    ///   the solution by itself, and raises PropertyChanged for <see cref="VisibleItems"/> whenever the
    ///   items have to be drawn again.
    /// </para>
    /// </summary>
    public sealed class HierarchySolutionView : SolutionView {
        readonly Solution solution;
        readonly SolutionExplorer? explorer;
        readonly Func<string, string?>? getFileIcon;
        readonly HashSet<VSHierarchyNode> itemsBeingDeleted = new();
        readonly Dictionary<VSHierarchy, uint> projectSinks = new();
        readonly string solutionIcon = KnownImages.Application.GetWebDataUri();
        readonly string folderIcon = KnownImages.Folder.GetWebDataUri();
        readonly string fileIcon = KnownImages.Document.GetWebDataUri();
        VSHierarchyNode? scope;
        string? query;
        IReadOnlyList<HierarchyItem>? visibleItems;

        /// <summary>
        /// Creates the view.
        /// </summary>
        /// <param name="solution">The solution to show, open or not.</param>
        /// <param name="explorer">The Solution Explorer the view belongs to, or null.</param>
        /// <param name="getFileIcon">Gets the icon for a file extension without the dot, or null if it has none.</param>
        public HierarchySolutionView(Solution solution, SolutionExplorer? explorer = null, Func<string, string?>? getFileIcon = null) {
            this.solution = solution;
            this.explorer = explorer;
            this.getFileIcon = getFileIcon;
            solution.VSHierarchy.AdviseHierarchyEvents(new HierarchySink(this, solution.VSHierarchy), out _);
            ((IVsSolution)solution).AdviseSolutionEvents(new SolutionSink(this), out _);
        }

        /// <summary>
        /// Raised when the properties of an item (or, for null, of the solution) should be shown.
        /// </summary>
        public event Action<HierarchyItem?>? PropertiesRequested;

        /// <summary>
        /// The items to draw at the top level, after scoping and searching.
        /// </summary>
        public IReadOnlyList<HierarchyItem> VisibleItems => visibleItems ??= BuildVisibleItems();

        public bool IsSearching => !string.IsNullOrWhiteSpace(query);

        public override bool IsScoped => scope is not null;

        /// <summary>
        /// Gets an invisible root whose only child is the solution, or the item the view is scoped to.
        /// It has no children when no solution is open.
        /// </summary>
        /// <returns>The root.</returns>
        public override HierarchyItem GetHierarchy() {
            HierarchyItem root = new();
            if (solution.IsOpen) {
                if (scope is not null && (!scope.IsAttached || itemsBeingDeleted.Contains(scope))) {
                    scope = null;
                }
                root.Children.Add(CreateItem(scope ?? solution.VSHierarchy.Root));
            }
            return root;
        }

        public override void Refresh() {
            // Gone by now. Keeping them would keep everything below them in memory too.
            itemsBeingDeleted.RemoveWhere(x => !x.IsAttached);
            visibleItems = null;
            RaisePropertyChanged(nameof(VisibleItems));
        }

        /// <summary>
        /// Collapses everything below the top item.
        /// </summary>
        public override void CollapseAll() {
            VSHierarchyNode top = scope ?? solution.VSHierarchy.Root;
            foreach (VSHierarchyNode node in top.DescendantsAndSelf) {
                node.IsExpanded = node == top;
            }
            Refresh();
        }

        public override void ScopeToThis(HierarchyItem target) {
            if (target is SolutionHierarchyItem item) {
                scope = item.Node == solution.VSHierarchy.Root ? null : item.Node;
                item.Node.IsExpanded = true;
                Refresh();
            }
        }

        public override void Home() {
            scope = null;
            Refresh();
        }

        /// <summary>
        /// Does nothing: solution folders have no hidden files, and projects cannot be loaded in the IDE yet.
        /// </summary>
        public override void ShowAllFiles() {
        }

        public override void Properties() => PropertiesRequested?.Invoke(null);

        public override void Properties(HierarchyItem target) => PropertiesRequested?.Invoke(target);

        public override void Search(string? query) {
            this.query = query;
            Refresh();
        }

        IReadOnlyList<HierarchyItem> BuildVisibleItems() {
            HierarchyItem root = GetHierarchy();
            return IsSearching && root.Children.Count > 0
                ? SolutionExplorer.Search(root, query!.Trim(), new DefaultSearchEmpty()).ToArray()
                : root.Children.ToArray();
        }

        SolutionHierarchyItem CreateItem(VSHierarchyNode node) {
            SolutionHierarchyItem item = new(node, GetCaption(node), GetIcon(node));
            IEnumerable<VSHierarchyNode> children = node.Children;
            if (node is SolutionItemNode { IsProject: true, NestedHierarchy: VSHierarchy project }) {
                // The items of a project are in a hierarchy of its own, with its own events.
                children = project.Root.Children;
                if (!projectSinks.ContainsKey(project) && project.AdviseHierarchyEvents(new HierarchySink(this, project), out uint cookie) >= 0) {
                    projectSinks.Add(project, cookie);
                }
            }
            IEnumerable<VSHierarchyNode> visible = children
                .Where(x => !x.IsHidden && !itemsBeingDeleted.Contains(x))
                .OrderBy(GetSortOrder)
                .ThenBy(x => x is CustomHierarchyNode ? x.SortPriority : 0)
                .ThenBy(x => x.Caption, StringComparer.CurrentCultureIgnoreCase);
            foreach (VSHierarchyNode child in visible) {
                item.Children.Add(CreateItem(child));
            }
            return item;
        }

        // Custom items (like Dependencies), folders, projects, then files, as in Visual Studio.
        static int GetSortOrder(VSHierarchyNode node) => node switch {
            CustomHierarchyNode => -1,
            SolutionItemNode { IsFolder: true } => 0,
            SolutionItemNode { IsProject: true } => 1,
            ProjectItemNode { IsFolder: true } => 0,
            _ => 2
        };

        string GetCaption(VSHierarchyNode node) {
            if (node == solution.VSHierarchy.Root) {
                int total = solution.ProjectNodes.Count();
                int loaded = solution.ProjectNodes.Count(x => x.ProjectUnloadStatus is null);
                return $"Solution '{solution.SolutionName}' ({loaded} of {total} {(total == 1 ? "project" : "projects")})";
            }
            return node.ProjectUnloadStatus is null ? node.Caption : node.Caption + " (unavailable)";
        }

        string GetIcon(VSHierarchyNode node) {
            if (node is CustomHierarchyNode custom) {
                return custom.Icon ?? fileIcon;
            }
            if (node == solution.VSHierarchy.Root || node is SolutionItemNode { IsProject: true }) {
                return solutionIcon;
            }
            if (node is SolutionItemNode { IsFolder: true } or ProjectItemNode { IsFolder: true }) {
                return folderIcon;
            }
            int dot = node.Name.LastIndexOf('.');
            return (dot >= 0 ? getFileIcon?.Invoke(node.Name[(dot + 1)..]) : null) ?? fileIcon;
        }

        void OnSolutionOpenChanged(bool isOpen) {
            if (!isOpen) {
                foreach (KeyValuePair<VSHierarchy, uint> sink in projectSinks) {
                    sink.Key.UnadviseHierarchyEvents(sink.Value);
                }
                projectSinks.Clear();
            }
            itemsBeingDeleted.Clear();
            scope = null;
            query = null;
            if (explorer is not null) {
                explorer.ViewMode = isOpen ? SolutionExplorerViewMode.SolutionView : SolutionExplorerViewMode.Empty;
            }
            Refresh();
        }

        sealed class HierarchySink : VSHierarchyEvents {
            readonly HierarchySolutionView view;
            readonly VSHierarchy hierarchy;

            public HierarchySink(HierarchySolutionView view, VSHierarchy hierarchy) {
                this.view = view;
                this.hierarchy = hierarchy;
            }

            public override int OnItemAdded(uint itemidParent, uint itemidSiblingPrev, uint itemidAdded) {
                if (hierarchy.TryGetItem(itemidAdded, out VSHierarchyNode? node)) {
                    view.itemsBeingDeleted.Remove(node);    // a move raises OnItemDeleted first
                }
                return Refresh();
            }

            public override int OnItemsAppended(uint itemidParent) {
                if (hierarchy.TryGetItem(itemidParent, out VSHierarchyNode? parent)) {
                    view.itemsBeingDeleted.ExceptWith(parent.Children);     // removed before, and added again
                }
                return Refresh();
            }

            public override int OnItemDeleted(uint itemid) {
                // The item is still in the hierarchy at this point, so leave it out explicitly.
                if (hierarchy.TryGetItem(itemid, out VSHierarchyNode? node)) {
                    view.itemsBeingDeleted.Add(node);
                }
                return Refresh();
            }

            public override int OnPropertyChanged(uint itemid, int propid, uint flags) {
                return propid == (int)__VSHPROPID.VSHPROPID_Expanded ? HResult.S_OK : Refresh();
            }

            public override int OnInvalidateItems(uint itemidParent) => Refresh();

            int Refresh() {
                view.Refresh();
                return HResult.S_OK;
            }
        }

        sealed class SolutionSink : IVsSolutionEvents {
            readonly HierarchySolutionView view;

            public SolutionSink(HierarchySolutionView view) => this.view = view;

            public int OnAfterOpenSolution(object pUnkReserved, int fNewSolution) {
                view.OnSolutionOpenChanged(true);
                return HResult.S_OK;
            }

            public int OnAfterCloseSolution(object pUnkReserved) {
                view.OnSolutionOpenChanged(false);
                return HResult.S_OK;
            }

            public int OnAfterOpenProject(IVsHierarchy pHierarchy, int fAdded) => HResult.S_OK;
            public int OnQueryCloseProject(IVsHierarchy pHierarchy, int fRemoving, ref int pfCancel) => HResult.S_OK;
            public int OnBeforeCloseProject(IVsHierarchy pHierarchy, int fRemoved) => HResult.S_OK;
            public int OnAfterLoadProject(IVsHierarchy pStubHierarchy, IVsHierarchy pRealHierarchy) => HResult.S_OK;
            public int OnQueryUnloadProject(IVsHierarchy pRealHierarchy, ref int pfCancel) => HResult.S_OK;
            public int OnBeforeUnloadProject(IVsHierarchy pRealHierarchy, IVsHierarchy pStubHierarchy) => HResult.S_OK;
            public int OnQueryCloseSolution(object pUnkReserved, ref int pfCancel) => HResult.S_OK;
            public int OnBeforeCloseSolution(object pUnkReserved) => HResult.S_OK;
        }
    }

    /// <summary>
    /// Creates the <see cref="HierarchySolutionView"/> of a <see cref="SolutionExplorer"/>.
    /// </summary>
    public sealed class HierarchySolutionViewFactory : ISolutionViewFactoryService {
        readonly Solution solution;
        readonly Func<string, string?>? getFileIcon;

        /// <summary>
        /// Creates the factory.
        /// </summary>
        /// <param name="solution">The solution the views show.</param>
        /// <param name="getFileIcon">Gets the icon for a file extension without the dot, or null if it has none.</param>
        public HierarchySolutionViewFactory(Solution solution, Func<string, string?>? getFileIcon = null) {
            this.solution = solution;
            this.getFileIcon = getFileIcon;
        }

        public SolutionView CreateSolutionView(SolutionExplorer? explorer) => new HierarchySolutionView(solution, explorer, getFileIcon);
    }
}
