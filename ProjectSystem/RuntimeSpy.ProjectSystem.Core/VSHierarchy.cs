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
using Microsoft.VisualStudio.Shell.Interop;
using RuntimeSpy.ProjectSystem.Core.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using OLEServiceProvider = Microsoft.VisualStudio.OLE.Interop.IServiceProvider;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Reserved item ids (VSITEMID).
    /// </summary>
    static class VSItemID {
        public const uint Nil = 0xFFFFFFFF;
        public const uint Root = 0xFFFFFFFE;
        public const uint Selection = 0xFFFFFFFD;

        public static bool IsReserved(uint itemID) => itemID >= Selection;
    }

    /// <summary>
    /// An <see cref="IVsHierarchyEvents"/> sink that ignores every event. Derive from it and override only
    /// the events you need, then pass it to <see cref="IVsHierarchy.AdviseHierarchyEvents"/>.
    /// </summary>
    public class VSHierarchyEvents : IVsHierarchyEvents {
        public virtual int OnItemAdded(uint itemidParent, uint itemidSiblingPrev, uint itemidAdded) => HResult.S_OK;
        public virtual int OnItemsAppended(uint itemidParent) => HResult.S_OK;
        public virtual int OnItemDeleted(uint itemid) => HResult.S_OK;
        public virtual int OnPropertyChanged(uint itemid, int propid, uint flags) => HResult.S_OK;
        public virtual int OnInvalidateItems(uint itemidParent) => HResult.S_OK;
        public virtual int OnInvalidateIcon(nint hicon) => HResult.S_OK;
    }

    /// <summary>
    /// <para>
    ///   A managed, general-purpose implementation of <see cref="IVsHierarchy"/>. It is built
    ///   on top of the Visual Studio API while also providing helpful methods that make working
    ///   with hierarchies much easier. Nodes can be added, removed, and mutated. Advising sinks
    ///   provides a method of being notified when a node is added, removed, or edited.
    /// </para>
    /// <para>
    ///   The class is not thread-safe; use it from one thread (the UI thread in Blazor WebAssembly).
    /// </para>
    /// </summary>
    public class VSHierarchy : IVsHierarchy, IVsHierarchy2, IVsHierarchyDeleteHandler, IVsHierarchyDeleteHandler2, IVsHierarchyDeleteHandler3 {
        static readonly Guid IID_IUnknown = new("00000000-0000-0000-C000-000000000046");        // iid of IUnknown

        readonly Dictionary<uint, VSHierarchyNode> nodes = new();
        readonly Dictionary<uint, IVsHierarchyEvents> sinks = new();
        uint nextItemID = 1;
        uint nextCookie = 1;
        OLEServiceProvider? site;

        /// <summary>
        /// Creates a hierarchy whose root is a new <see cref="VSHierarchyNode"/>.
        /// </summary>
        /// <param name="rootName">The name of the root item.</param>
        public VSHierarchy(string rootName) : this(new VSHierarchyNode(rootName)) {
        }

        /// <summary>
        /// Creates a hierarchy around an existing root node. Any children the node already has are added too.
        /// </summary>
        /// <param name="root">A detached node with no parent; it receives the item ID <see cref="VSItemID.Root"/>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="root"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="root"/> is attached to a hierarchy or has a parent.</exception>
        public VSHierarchy(VSHierarchyNode root) {
            Requires.NotNull(root, nameof(root));
            if (root.IsAttached || root.Parent is not null) {
                throw new ArgumentException("The root node must be detached and have no parent", nameof(root));
            }
            Root = root;
            Attach(root, VSItemID.Root);
        }

        /// <summary>
        /// The root node.
        /// </summary>
        public VSHierarchyNode Root { get; }

        /// <summary>
        /// The service provider. It's null by default; it can be updated using the <see cref="SetSite(OLEServiceProvider)"/>
        /// method, which is part of the <see cref="IVsHierarchy"/> interface.
        /// </summary>
        public OLEServiceProvider? Site => site;

        /// <summary>
        /// Did this hierarchy close and is no longer usable?
        /// </summary>
        public bool IsClosed { get; private set; }

        /// <summary>
        /// The number of items, the root included.
        /// </summary>
        public int Count => nodes.Count;

        /// <summary>
        /// Every item, in display order.
        /// </summary>
        public IEnumerable<VSHierarchyNode> Items => Root.DescendantsAndSelf;

        /// <summary>
        /// Whether this hierarchy may be closed. True by default.
        /// </summary>
        protected virtual bool CanClose => true;

        /// <summary>
        /// Called by <see cref="Close"/> before the event sinks and the site are released.
        /// </summary>
        protected virtual void OnClosing() {
        }

        #region Lookup

        public bool Contains(VSHierarchyNode node) => node.Hierarchy == this;

        public bool TryGetItem(uint itemID, [NotNullWhen(true)] out VSHierarchyNode? node) {
            return nodes.TryGetValue(itemID, out node);
        }

        /// <summary>
        /// Gets the item with the given ID.
        /// </summary>
        /// <param name="itemID">The item ID.</param>
        /// <returns>The item.</returns>
        /// <exception cref="ArgumentException">No item has this ID.</exception>
        public VSHierarchyNode GetItem(uint itemID) {
            if (!nodes.TryGetValue(itemID, out VSHierarchyNode? node)) {
                throw new ArgumentException($"No hierarchy item has the ID 0x{itemID:X8}", nameof(itemID));
            }
            return node;
        }

        /// <summary>
        /// Finds an item by its canonical name, ignoring case.
        /// </summary>
        /// <param name="canonicalName">The canonical name, as returned by <see cref="VSHierarchyNode.GetCanonicalName"/>.</param>
        /// <returns>The item, or null.</returns>
        public VSHierarchyNode? FindByCanonicalName(string canonicalName) {
            foreach (VSHierarchyNode node in Items) {
                if (string.Equals(node.GetCanonicalName(), canonicalName, StringComparison.OrdinalIgnoreCase)) {
                    return node;
                }
            }
            return null;
        }

        #endregion

        #region Changing the tree

        /// <summary>
        /// Creates a <see cref="VSHierarchyNode"/> and appends it to <paramref name="parent"/>.
        /// </summary>
        /// <param name="parent">The parent item.</param>
        /// <param name="name">The name of the new item.</param>
        /// <returns>The new item.</returns>
        public VSHierarchyNode AddItem(VSHierarchyNode parent, string name) {
            return AddItem(parent, new VSHierarchyNode(name));
        }

        /// <summary>
        /// Appends a detached node (and any children it has) to <paramref name="parent"/> and raises OnItemAdded.
        /// </summary>
        /// <typeparam name="TNode">The type of the node.</typeparam>
        /// <param name="parent">The parent item.</param>
        /// <param name="node">The node to add.</param>
        /// <returns><paramref name="node"/>.</returns>
        public TNode AddItem<TNode>(VSHierarchyNode parent, TNode node) where TNode : VSHierarchyNode {
            return InsertItem(parent, node, parent.LastChild);
        }

        /// <summary>
        /// Inserts a detached node (and any children it has) under <paramref name="parent"/>, right after
        /// <paramref name="previousSibling"/>, and raises OnItemAdded.
        /// </summary>
        /// <typeparam name="TNode">The type of the node.</typeparam>
        /// <param name="parent">The parent item.</param>
        /// <param name="node">The node to add.</param>
        /// <param name="previousSibling">The child of <paramref name="parent"/> to insert after, or null to insert first.</param>
        /// <returns><paramref name="node"/>.</returns>
        public TNode InsertItem<TNode>(VSHierarchyNode parent, TNode node, VSHierarchyNode? previousSibling) where TNode : VSHierarchyNode {
            EnsureOpen();
            EnsureOwned(parent, nameof(parent));
            EnsureDetached(node, nameof(node));
            EnsureChildOf(previousSibling, parent, nameof(previousSibling));

            Link(parent, node, previousSibling);
            Attach(node, null);
            uint previousID = node.PreviousSibling?.ItemID ?? VSItemID.Nil;
            Raise(sink => sink.OnItemAdded(parent.ItemID, previousID, node.ItemID));
            return node;
        }

        /// <summary>
        /// Appends several detached nodes to <paramref name="parent"/> and raises a single OnItemsAppended.
        /// Use it to fill a folder in one go.
        /// </summary>
        /// <param name="parent">The parent item.</param>
        /// <param name="items">The nodes to append, in order.</param>
        public void AddItems(VSHierarchyNode parent, IEnumerable<VSHierarchyNode> items) {
            EnsureOpen();
            EnsureOwned(parent, nameof(parent));
            Requires.NotNull(items, nameof(items));

            bool anyAdded = false;
            try {
                foreach (VSHierarchyNode node in items) {
                    EnsureDetached(node, nameof(items));
                    Link(parent, node, parent.LastChild);
                    Attach(node, null);
                    anyAdded = true;
                }
            } finally {
                if (anyAdded) {
                    Raise(sink => sink.OnItemsAppended(parent.ItemID));
                }
            }
        }

        /// <summary>
        /// Removes an item and everything below it, raising OnItemDeleted for the item. The removed nodes are
        /// detached but keep their children, so the subtree can be added again.
        /// </summary>
        /// <param name="node">The item to remove.</param>
        /// <exception cref="InvalidOperationException"><paramref name="node"/> is the root.</exception>
        public void RemoveItem(VSHierarchyNode node) {
            EnsureOpen();
            EnsureOwned(node, nameof(node));
            if (node == Root) {
                throw new InvalidOperationException("The root of a hierarchy cannot be removed");
            }

            // Sinks are told first, so they can still look the item up while handling the event.
            uint itemID = node.ItemID;
            Raise(sink => sink.OnItemDeleted(itemID));
            Unlink(node);
            Detach(node);
        }

        /// <summary>
        /// Removes every child of <paramref name="parent"/>.
        /// </summary>
        /// <param name="parent">The item to empty.</param>
        public void RemoveChildren(VSHierarchyNode parent) {
            EnsureOwned(parent, nameof(parent));
            while (parent.LastChild is not null) {
                RemoveItem(parent.LastChild);
            }
        }

        /// <summary>
        /// Moves an item, keeping its item ID, and raises OnItemDeleted followed by OnItemAdded.
        /// </summary>
        /// <param name="node">The item to move.</param>
        /// <param name="newParent">The new parent.</param>
        /// <param name="previousSibling">The child of <paramref name="newParent"/> to insert after, or null to insert first.</param>
        /// <exception cref="InvalidOperationException"><paramref name="node"/> is the root, or <paramref name="newParent"/> lies inside <paramref name="node"/>.</exception>
        public void MoveItem(VSHierarchyNode node, VSHierarchyNode newParent, VSHierarchyNode? previousSibling) {
            EnsureOpen();
            EnsureOwned(node, nameof(node));
            EnsureOwned(newParent, nameof(newParent));
            EnsureChildOf(previousSibling, newParent, nameof(previousSibling));
            if (node == Root) {
                throw new InvalidOperationException("The root of a hierarchy cannot be moved");
            }
            if (newParent.IsSelfOrDescendantOf(node)) {
                throw new InvalidOperationException("An item cannot be moved into itself");
            }
            if (previousSibling == node || (node.Parent == newParent && node.PreviousSibling == previousSibling)) {
                return;
            }

            uint itemID = node.ItemID;
            Raise(sink => sink.OnItemDeleted(itemID));
            Unlink(node);
            Link(newParent, node, previousSibling);
            uint previousID = node.PreviousSibling?.ItemID ?? VSItemID.Nil;
            Raise(sink => sink.OnItemAdded(newParent.ItemID, previousID, itemID));
        }

        /// <summary>
        /// Raises OnInvalidateItems, telling sinks to throw away what they know about the children of
        /// <paramref name="node"/> and enumerate them again.
        /// </summary>
        /// <param name="node">The item whose children changed.</param>
        public void InvalidateItems(VSHierarchyNode node) {
            EnsureOwned(node, nameof(node));
            Raise(sink => sink.OnInvalidateItems(node.ItemID));
        }

        internal void RaisePropertyChanged(VSHierarchyNode node, int propID) {
            uint itemID = node.ItemID;
            Raise(sink => sink.OnPropertyChanged(itemID, propID, 0));
        }

        static void Link(VSHierarchyNode parent, VSHierarchyNode node, VSHierarchyNode? previousSibling) {
            VSHierarchyNode? nextSibling = previousSibling is null ? parent.FirstChild : previousSibling.NextSibling;
            node.Parent = parent;
            node.PreviousSibling = previousSibling;
            node.NextSibling = nextSibling;
            if (previousSibling is null) {
                parent.FirstChild = node;
            } else {
                previousSibling.NextSibling = node;
            }
            if (nextSibling is null) {
                parent.LastChild = node;
            } else {
                nextSibling.PreviousSibling = node;
            }
            parent.ChildCount++;
        }

        static void Unlink(VSHierarchyNode node) {
            VSHierarchyNode parent = node.Parent!;
            if (node.PreviousSibling is null) {
                parent.FirstChild = node.NextSibling;
            } else {
                node.PreviousSibling.NextSibling = node.NextSibling;
            }
            if (node.NextSibling is null) {
                parent.LastChild = node.PreviousSibling;
            } else {
                node.NextSibling.PreviousSibling = node.PreviousSibling;
            }
            node.Parent = null;
            node.PreviousSibling = null;
            node.NextSibling = null;
            parent.ChildCount--;
        }

        void Attach(VSHierarchyNode node, uint? itemID) {
            uint id = itemID ?? AllocateItemID();
            node.Hierarchy = this;
            node.ItemID = id;
            nodes.Add(id, node);
            node.OnAttached();
            for (VSHierarchyNode? child = node.FirstChild; child is not null; child = child.NextSibling) {
                // OnAttached may have added children, which are attached already.
                if (!child.IsAttached) {
                    Attach(child, null);
                }
            }
        }

        void Detach(VSHierarchyNode node) {
            for (VSHierarchyNode? child = node.FirstChild; child is not null; child = child.NextSibling) {
                Detach(child);
            }
            node.OnDetaching();
            nodes.Remove(node.ItemID);
            node.Hierarchy = null;
            node.ItemID = VSItemID.Nil;
        }

        uint AllocateItemID() {
            while (VSItemID.IsReserved(nextItemID) || nodes.ContainsKey(nextItemID)) {
                nextItemID = VSItemID.IsReserved(nextItemID) ? 1 : nextItemID + 1;
            }
            return nextItemID++;
        }

        void EnsureOpen() {
            if (IsClosed) {
                throw new InvalidOperationException("The hierarchy has been closed");
            }
        }

        void EnsureOwned(VSHierarchyNode node, string paramName) {
            if (node is null) {
                throw new ArgumentNullException(paramName);
            }
            if (node.Hierarchy != this) {
                throw new ArgumentException("The item does not belong to this hierarchy", paramName);
            }
        }

        static void EnsureDetached(VSHierarchyNode node, string paramName) {
            if (node is null) {
                throw new ArgumentNullException(paramName);
            }
            if (node.IsAttached || node.Parent is not null) {
                throw new ArgumentException("The item already belongs to a hierarchy; remove it first", paramName);
            }
        }

        static void EnsureChildOf(VSHierarchyNode? child, VSHierarchyNode parent, string paramName) {
            if (child is not null && child.Parent != parent) {
                throw new ArgumentException("The sibling is not a child of the given parent", paramName);
            }
        }

        #endregion

        #region Events

        void Raise(Func<IVsHierarchyEvents, int> callback) {
            if (sinks.Count == 0) {
                return;
            }
            // Copy, so a sink may advise or unadvise while handling the event.
            IVsHierarchyEvents[] targets = new IVsHierarchyEvents[sinks.Count];
            sinks.Values.CopyTo(targets, 0);
            foreach (IVsHierarchyEvents sink in targets) {
                callback(sink);
            }
        }

        /// <summary>
        /// <para>
        ///   Adds a new event sink to this hierarchy, and provides a cookie which identifies
        ///   the event sink, so it could be unadvised in the future.
        /// </para>
        /// <para>
        ///   When advised, any hierarchy operation, such as a node being added, or a node being
        ///   deleted, would notify that such operation happened via the provided event sink.
        /// </para>
        /// <para>
        ///   You can add multiple event sinks to a single <see cref="VSHierarchy"/> instance.
        ///   Notifications happen in the order in which event sinks were added.
        /// </para>
        /// </summary>
        /// <param name="pEventSink">The event sink.</param>
        /// <param name="pdwCookie">Cookie of the new event sink.</param>
        /// <returns>
        /// E_INVALIDARG if the event sink is null, otherwise S_OK and the cookie is placed into <paramref name="pdwCookie"/>.
        /// </returns>
        public int AdviseHierarchyEvents(IVsHierarchyEvents pEventSink, out uint pdwCookie) {
            pdwCookie = 0;
            if (pEventSink is null) {
                return HResult.E_INVALIDARG;
            }
            pdwCookie = nextCookie++;
            sinks.Add(pdwCookie, pEventSink);
            return HResult.S_OK;
        }

        /// <summary>
        /// <para>
        ///   Deletes an event sink that was previously added via <see cref="AdviseHierarchyEvents(IVsHierarchyEvents, out uint)"/>.
        /// </para>
        /// <para>
        ///   When event sinks were advised, a cookie was returned. Provide the cookie of an event sink that was previously advised
        ///   and has to be removed, and it will be unadvised (removed and will no longer be notified of hierarchy events).
        /// </para>
        /// </summary>
        /// <param name="dwCookie">Cookie of the event sink that needs to be removed.</param>
        /// <returns>
        /// S_OK if an event sink with such cookie existed and was removed; otherwise, E_INVALIDARG if there's no event sink
        /// that has such a cookie (probably because the cookie is incorrect, was never advised, or was already unadvised).
        /// </returns>
        public int UnadviseHierarchyEvents(uint dwCookie) {
            return sinks.Remove(dwCookie) ? HResult.S_OK : HResult.E_INVALIDARG;
        }

        #endregion

        #region IVsHierarchy

        /// <summary>
        /// Sets the backing service provider for this hierarchy instance.  This implements <see cref="IVsHierarchy.SetSite(OLEServiceProvider)"/>.
        /// It can also be accessed directly via <see cref="Site"/>.  By default, the site is null.
        /// </summary>
        /// <param name="psp">The service provider to set for this instance.</param>
        /// <returns>Always S_OK.</returns>
        public int SetSite([MaybeNull] OLEServiceProvider psp) {
            site = psp;
            return HResult.S_OK;
        }

        /// <summary>
        /// Returns the backing service provider for this hierarchy instance.  This implements <see cref="IVsHierarchy.GetSite(out OLEServiceProvider)"/>.
        /// It can also be accessed directly via <see cref="Site"/>.  By default, the site is null, and therefore, the result in <paramref name="ppSP"/>
        /// could also be null.
        /// </summary>
        /// <param name="ppSP">The service provider is placed here.  This may be null.</param>
        /// <returns>Always S_OK.</returns>
        public int GetSite([MaybeNull] out OLEServiceProvider ppSP) {
            ppSP = site;
            return HResult.S_OK;
        }

        /// <summary>
        /// Puts 1 in <paramref name="pfCanClose"/> if the hierarchy can be closed, otherwise puts a 0.
        /// </summary>
        /// <param name="pfCanClose">
        /// <list type="bullet">
        ///   <item>1 - hierarchy can be closed</item>
        ///   <item>0 - hierarchy cannot be closed</item>
        /// </list>
        /// </param>
        /// <returns>Always S_OK</returns>
        public int QueryClose(out int pfCanClose) {
            pfCanClose = CanClose ? 1 : 0;
            return HResult.S_OK;
        }

        /// <summary>
        /// Attempts to close this hierarchy.  Some hierarchies may not be closed; see <see cref="QueryClose(out int)"/> to verify that.
        /// </summary>
        /// <returns>
        /// <list type="bullet">
        ///   <para>S_OK - closed fine, or hierarchy was already closed</para>
        ///   <para>E_FAIL - hierarchy cannot be closed</para>
        /// </list>
        /// </returns>
        public int Close() {
            if (IsClosed) {
                return HResult.S_OK;
            }
            if (!CanClose) {
                return HResult.E_FAIL;
            }
            OnClosing();
            IsClosed = true;
            sinks.Clear();
            site = null;
            return HResult.S_OK;
        }

        public int GetProperty(uint itemid, int propid, out object pvar) {
            pvar = null!;
            if (!nodes.TryGetValue(itemid, out VSHierarchyNode? node)) {
                return HResult.E_INVALIDARG;
            }
            if (!node.TryGetProperty(propid, out object? value)) {
                return HResult.DISP_E_MEMBERNOTFOUND;
            }
            pvar = value!;
            return HResult.S_OK;
        }

        public int SetProperty(uint itemid, int propid, object var) {
            if (!nodes.TryGetValue(itemid, out VSHierarchyNode? node)) {
                return HResult.E_INVALIDARG;
            }
            return node.TrySetProperty(propid, var) ? HResult.S_OK : HResult.E_NOTIMPL;
        }

        public int GetGuidProperty(uint itemid, int propid, out Guid pguid) {
            pguid = Guid.Empty;
            if (!nodes.TryGetValue(itemid, out VSHierarchyNode? node)) {
                return HResult.E_INVALIDARG;
            }
            if (!node.TryGetProperty(propid, out object? value) || value is not Guid guid) {
                return HResult.DISP_E_MEMBERNOTFOUND;
            }
            pguid = guid;
            return HResult.S_OK;
        }

        public int SetGuidProperty(uint itemid, int propid, ref Guid rguid) {
            if (!nodes.TryGetValue(itemid, out VSHierarchyNode? node)) {
                return HResult.E_INVALIDARG;
            }
            return node.TrySetProperty(propid, rguid) ? HResult.S_OK : HResult.E_NOTIMPL;
        }

        /// <summary>
        /// <para>
        ///   Gets the hierarchy nested at an item. Because there is no COM in the browser,
        ///   <paramref name="ppHierarchyNested"/> is not a real IUnknown pointer: it is a handle from
        ///   <see cref="ObjectHandleTable"/>, which turns it back into the object.
        /// </para>
        /// <code>
        /// Guid iid = typeof(IVsHierarchy).GUID;
        /// if (hierarchy.GetNestedHierarchy(itemid, ref iid, out nint handle, out uint nestedItemID) &gt;= 0) {
        ///     IVsHierarchy nested = VSObjectHandleTable.GetObject&lt;IVsHierarchy&gt;(handle)!;
        /// }
        /// </code>
        /// </summary>
        /// <param name="itemid">The item that holds the nested hierarchy.</param>
        /// <param name="iidHierarchyNested">The interface the nested hierarchy must implement.</param>
        /// <param name="ppHierarchyNested">A <see cref="ObjectHandleTable"/> handle to the nested hierarchy.</param>
        /// <param name="pitemidNested">The item ID inside the nested hierarchy, usually <see cref="VSItemID.Root"/>.</param>
        /// <returns>S_OK, E_FAIL if the item has no nested hierarchy, E_NOINTERFACE or E_INVALIDARG.</returns>
        public int GetNestedHierarchy(uint itemid, ref Guid iidHierarchyNested, out nint ppHierarchyNested, out uint pitemidNested) {
            ppHierarchyNested = 0;
            pitemidNested = VSItemID.Nil;
            if (!nodes.TryGetValue(itemid, out VSHierarchyNode? node)) {
                return HResult.E_INVALIDARG;
            }
            IVsHierarchy? nested = node.NestedHierarchy;
            if (nested is null) {
                return HResult.E_FAIL;
            }
            if (!Implements(nested, iidHierarchyNested)) {
                return HResult.E_NOINTERFACE;
            }
            ppHierarchyNested = ObjectHandleTable.GetHandle(nested);
            pitemidNested = node.NestedItemID;
            return HResult.S_OK;
        }

        public int GetCanonicalName(uint itemid, out string pbstrName) {
            pbstrName = null!;
            if (!nodes.TryGetValue(itemid, out VSHierarchyNode? node)) {
                return HResult.E_INVALIDARG;
            }
            pbstrName = node.GetCanonicalName();
            return HResult.S_OK;
        }

        public int ParseCanonicalName(string pszName, out uint pitemid) {
            VSHierarchyNode? node = pszName is null ? null : FindByCanonicalName(pszName);
            pitemid = node?.ItemID ?? VSItemID.Nil;
            return node is null ? HResult.E_FAIL : HResult.S_OK;
        }

        public int Unused0() => HResult.E_NOTIMPL;
        public int Unused1() => HResult.E_NOTIMPL;
        public int Unused2() => HResult.E_NOTIMPL;
        public int Unused3() => HResult.E_NOTIMPL;
        public int Unused4() => HResult.E_NOTIMPL;

        static bool Implements(object obj, Guid iid) {
            if (iid == IID_IUnknown) {
                return true;
            }
            foreach (Type type in obj.GetType().GetInterfaces()) {
                if (type.GUID == iid) {
                    return true;
                }
            }
            return false;
        }

        #endregion

        #region IVsHierarchy2

        public void GetProperties(uint itemid, int count, int[] propids, object[] vars, int[] results) {
            for (int i = 0; i < count; i++) {
                results[i] = GetProperty(itemid, propids[i], out vars[i]);
            }
        }

        public void GetGuidProperties(uint itemid, int count, int[] propids, Guid[] rgGuids, int[] results) {
            for (int i = 0; i < count; i++) {
                results[i] = GetGuidProperty(itemid, propids[i], out rgGuids[i]);
            }
        }

        #endregion

        #region Delete handlers

        public int QueryDeleteItem(uint dwDelItemOp, uint itemid, out int pfCanDelete) {
            pfCanDelete = 0;
            if (!nodes.TryGetValue(itemid, out VSHierarchyNode? node)) {
                return HResult.E_INVALIDARG;
            }
            pfCanDelete = node.CanDelete(dwDelItemOp) ? 1 : 0;
            return HResult.S_OK;
        }

        public int DeleteItem(uint dwDelItemOp, uint itemid) {
            if (!nodes.TryGetValue(itemid, out VSHierarchyNode? node)) {
                return HResult.E_INVALIDARG;
            }
            if (!node.CanDelete(dwDelItemOp) || !node.OnDeleting(dwDelItemOp)) {
                return HResult.E_FAIL;
            }
            RemoveItem(node);
            return HResult.S_OK;
        }

        public int QueryDeleteItems(uint cItems, uint dwDelItemOp, uint[] itemid, bool[] pfCanDelete) {
            for (int i = 0; i < cItems; i++) {
                pfCanDelete[i] = nodes.TryGetValue(itemid[i], out VSHierarchyNode? node) && node.CanDelete(dwDelItemOp);
            }
            return HResult.S_OK;
        }

        public int DeleteItems(uint cItems, uint dwDelItemOp, uint[] itemid, uint dwFlags) {
            int result = HResult.S_OK;
            for (int i = 0; i < cItems; i++) {
                // An earlier item may have been the parent of this one, which removed it already.
                if (!nodes.ContainsKey(itemid[i])) {
                    continue;
                }
                if (DeleteItem(dwDelItemOp, itemid[i]) < 0) {
                    result = HResult.E_FAIL;
                }
            }
            return result;
        }

        /// <summary>
        /// Lets the shell show its standard confirmation. There are no modal dialogs in RuntimeSpy, so a
        /// subclass that wants its own message should show an iron window and set
        /// <paramref name="pfShowStandardMessage"/> to 0.
        /// </summary>
        /// <param name="dwDelItemOps">The __VSDELETEITEMOPERATION values that are allowed.</param>
        /// <param name="cDelItems">The number of items.</param>
        /// <param name="rgDelItems">The items to delete.</param>
        /// <param name="pfShowStandardMessage">1 to let the shell show the standard message.</param>
        /// <param name="pdwDelItemOp">The operation chosen when no standard message is shown.</param>
        /// <returns>S_OK</returns>
        public virtual int ShowSpecificDeleteRemoveMessage(uint dwDelItemOps, uint cDelItems, uint[] rgDelItems, out int pfShowStandardMessage, out uint pdwDelItemOp) {
            pfShowStandardMessage = 1;
            pdwDelItemOp = 0;
            return HResult.S_OK;
        }

        public virtual int ShowMultiSelDeleteOrRemoveMessage(uint dwDelItemOp, uint cDelItems, uint[] rgDelItems, out int pfCancelOperation) {
            pfCancelOperation = 0;
            return HResult.S_OK;
        }

        #endregion
    }
}
