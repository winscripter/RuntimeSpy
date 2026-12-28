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
using System;
using System.Collections.Generic;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   A single item of a <see cref="VSHierarchy"/>.
    /// </para>
    /// <para>
    ///   A node starts out detached (no hierarchy, item ID <see cref="VSItemID.Nil"/>). It gets its item ID
    ///   when it is added to a hierarchy through <see cref="VSHierarchy.AddItem{TNode}(VSHierarchyNode, TNode)"/>
    ///   or a related method, and loses it again when it is removed. Its children stay linked to it while it is
    ///   detached, so a removed subtree can be added again elsewhere.
    /// </para>
    /// <para>
    ///   Derive from this class to compute properties (override <see cref="TryGetProperty(int, out object?)"/>),
    ///   to restrict changes (override <see cref="TrySetProperty(int, object?)"/>) or to react to deletion.
    /// </para>
    /// </summary>
    public class VSHierarchyNode {
        readonly Dictionary<int, object?> properties = new();
        string name;
        IVsHierarchy? nestedHierarchy;
        uint nestedItemID = VSItemID.Root;

        /// <summary>
        /// Creates a detached node.
        /// </summary>
        /// <param name="name">The name of the item, as returned for VSHPROPID_Name and VSHPROPID_SaveName.</param>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
        public VSHierarchyNode(string name) {
            this.name = Requires.NotNull(name, nameof(name));
        }

        /// <summary>
        /// Class names.  In a web environment this refers to the CSS classes.  In any other
        /// environment it might refer to styles applied by the UI framework (e.g., in WPF
        /// it might refer to keys in a resource dictionary)
        /// </summary>
        public HashSet<string> Classes { get; } = new();

        /// <summary>
        /// The hierarchy this node belongs to, or null when it is detached.
        /// </summary>
        public VSHierarchy? Hierarchy { get; internal set; }

        /// <summary>
        /// The item ID of this node in <see cref="Hierarchy"/>, or <see cref="VSItemID.Nil"/> when it is detached.
        /// </summary>
        public uint ItemID { get; internal set; } = VSItemID.Nil;

        public VSHierarchyNode? Parent { get; internal set; }
        public VSHierarchyNode? FirstChild { get; set; }
        public VSHierarchyNode? LastChild { get; set; }
        public VSHierarchyNode? NextSibling { get; set; }
        public VSHierarchyNode? PreviousSibling { get; set; }
        public int ChildCount { get; internal set; }

        public bool IsAttached => Hierarchy is not null;
        public bool HasChildren => FirstChild is not null;

        /// <summary>
        /// The direct children of this node, in order.
        /// </summary>
        public IEnumerable<VSHierarchyNode> Children {
            get {
                for (VSHierarchyNode? child = FirstChild; child is not null; child = child.NextSibling) {
                    yield return child;
                }
            }
        }

        /// <summary>
        /// This node followed by all of its descendants, depth first, in display order.
        /// </summary>
        public IEnumerable<VSHierarchyNode> DescendantsAndSelf {
            get {
                Stack<VSHierarchyNode> pending = new();
                pending.Push(this);
                while (pending.Count > 0) {
                    VSHierarchyNode node = pending.Pop();
                    yield return node;
                    for (VSHierarchyNode? child = node.LastChild; child is not null; child = child.PreviousSibling) {
                        pending.Push(child);
                    }
                }
            }
        }

        /// <summary>
        /// Returns whether this node is <paramref name="ancestor"/> or lies below it.
        /// </summary>
        /// <param name="ancestor">The node to look for among the ancestors of this node.</param>
        /// <returns>True if this node is <paramref name="ancestor"/> or a descendant of it.</returns>
        public bool IsSelfOrDescendantOf(VSHierarchyNode ancestor) {
            for (VSHierarchyNode? node = this; node is not null; node = node.Parent) {
                if (node == ancestor) {
                    return true;
                }
            }
            return false;
        }

        #region Well-known properties

        /// <summary>
        /// The name of the item. Changing it raises IVsHierarchyEvents.OnPropertyChanged for
        /// VSHPROPID_Name, VSHPROPID_SaveName and (unless overridden) VSHPROPID_Caption.
        /// </summary>
        /// <exception cref="ArgumentNullException">The new value is null.</exception>
        public string Name {
            get => name;
            set {
                Requires.NotNull(value, nameof(value));
                if (name == value) {
                    return;
                }
                name = value;
                NotifyPropertyChanged((int)__VSHPROPID.VSHPROPID_Name);
                NotifyPropertyChanged((int)__VSHPROPID.VSHPROPID_SaveName);
                if (!properties.ContainsKey((int)__VSHPROPID.VSHPROPID_Caption)) {
                    NotifyPropertyChanged((int)__VSHPROPID.VSHPROPID_Caption);
                }
            }
        }

        /// <summary>
        /// The text displayed for the item. Defaults to <see cref="Name"/>; set it to null to go back to that default.
        /// </summary>
        public string Caption {
            get => properties.TryGetValue((int)__VSHPROPID.VSHPROPID_Caption, out object? value) && value is string caption ? caption : name;
            set {
                if (value is null) {
                    ClearProperty((int)__VSHPROPID.VSHPROPID_Caption);
                } else {
                    SetProperty((int)__VSHPROPID.VSHPROPID_Caption, value);
                }
            }
        }

        public bool IsExpanded {
            get => GetPropertyOrDefault((int)__VSHPROPID.VSHPROPID_Expanded, false);
            set => SetProperty((int)__VSHPROPID.VSHPROPID_Expanded, value);
        }

        public bool IsHidden {
            get => GetPropertyOrDefault((int)__VSHPROPID.VSHPROPID_IsHiddenItem, false);
            set => SetProperty((int)__VSHPROPID.VSHPROPID_IsHiddenItem, value);
        }

        public int SortPriority {
            get => GetPropertyOrDefault((int)__VSHPROPID.VSHPROPID_SortPriority, 0);
            set => SetProperty((int)__VSHPROPID.VSHPROPID_SortPriority, value);
        }
        
        /// <summary>
        /// The instance of an object associated with this node.  For project nodes,
        /// this is a <see cref="EnvDTE.Project"/>.
        /// </summary>
        public object? ExternalObject {
            get => GetPropertyOrDefault<object?>((int)__VSHPROPID.VSHPROPID_ExtObject, null);
            set => SetProperty((int)__VSHPROPID.VSHPROPID_ExtObject, value);
        }

        /// <summary>
        /// The GUID identifying this project or solution.
        /// </summary>
        public Guid TypeGuid {
            get => GetPropertyOrDefault((int)__VSHPROPID.VSHPROPID_TypeGuid, Guid.Empty);
            set => SetProperty((int)__VSHPROPID.VSHPROPID_TypeGuid, value);
        }

        public _VSProjectUnloadStatus? ProjectUnloadStatus {
            get => GetPropertyOrDefault<_VSProjectUnloadStatus?>((int)__VSHPROPID5.VSHPROPID_ProjectUnloadStatus, null);
            set {
                if (value is null)
                    ClearProperty((int)__VSHPROPID5.VSHPROPID_ProjectUnloadStatus);
                else
                    SetProperty((int)__VSHPROPID5.VSHPROPID_ProjectUnloadStatus, value);
            }
        }

        public bool IsFaulted {
            get => GetPropertyOrDefault((int)__VSHPROPID5.VSHPROPID_IsFaulted, false);
            set {
                if (!value)
                    ClearProperty((int)__VSHPROPID5.VSHPROPID_IsFaulted);
                else
                    SetProperty((int)__VSHPROPID5.VSHPROPID_IsFaulted, true);
            }
        }

        /// <summary>
        /// Whether the item can be renamed through VSHPROPID_EditLabel. True by default.
        /// </summary>
        public virtual bool CanRename => true;

        #endregion

        #region Nested hierarchy

        /// <summary>
        /// A hierarchy nested at this item (for example, a project nested in a solution), or null.
        /// Changing it raises IVsHierarchyEvents.OnInvalidateItems for this item.
        /// </summary>
        public IVsHierarchy? NestedHierarchy {
            get => nestedHierarchy;
            set {
                if (nestedHierarchy == value) {
                    return;
                }
                nestedHierarchy = value;
                Hierarchy?.InvalidateItems(this);
            }
        }

        /// <summary>
        /// The item ID inside <see cref="NestedHierarchy"/> that this item stands for. Defaults to <see cref="VSItemID.Root"/>.
        /// </summary>
        public uint NestedItemID {
            get => nestedItemID;
            set {
                if (nestedItemID == value) {
                    return;
                }
                nestedItemID = value;
                if (nestedHierarchy is not null) {
                    Hierarchy?.InvalidateItems(this);
                }
            }
        }

        #endregion

        #region Property bag

        /// <summary>
        /// Gets a property of this item, either computed (the tree links, the name) or stored in the property bag.
        /// </summary>
        /// <param name="propID">A VSHPROPID value, from any of the __VSHPROPID enumerations, or a custom ID.</param>
        /// <param name="value">The value of the property, when found.</param>
        /// <returns>True if the property exists for this item.</returns>
        public virtual bool TryGetProperty(int propID, out object? value) {
            switch (propID) {
                case (int)__VSHPROPID.VSHPROPID_Parent:
                    value = ToVariant(Parent);
                    return true;
                case (int)__VSHPROPID.VSHPROPID_FirstChild:
                    value = ToVariant(FirstChild);
                    return true;
                case (int)__VSHPROPID.VSHPROPID_NextSibling:
                    value = ToVariant(NextSibling);
                    return true;
                case (int)__VSHPROPID.VSHPROPID_FirstVisibleChild:
                    value = ToVariant(SkipHidden(FirstChild));
                    return true;
                case (int)__VSHPROPID.VSHPROPID_NextVisibleSibling:
                    value = ToVariant(SkipHidden(NextSibling));
                    return true;
                case (int)__VSHPROPID.VSHPROPID_Root:
                    value = unchecked((int)VSItemID.Root);
                    return true;
                case (int)__VSHPROPID.VSHPROPID_Name:
                case (int)__VSHPROPID.VSHPROPID_SaveName:
                    value = name;
                    return true;
                case (int)__VSHPROPID.VSHPROPID_Caption:
                    value = Caption;
                    return true;
                case (int)__VSHPROPID.VSHPROPID_EditLabel:
                    value = name;
                    return CanRename;
                case (int)__VSHPROPID.VSHPROPID_Expandable:
                    if (properties.TryGetValue(propID, out value)) {
                        return true;
                    }
                    value = HasChildren || nestedHierarchy is not null;
                    return true;
            }
            return properties.TryGetValue(propID, out value);
        }

        /// <summary>
        /// Sets a property of this item. Tree links are read-only; VSHPROPID_Name and VSHPROPID_EditLabel rename the item;
        /// anything else is stored in the property bag. A change raises IVsHierarchyEvents.OnPropertyChanged.
        /// </summary>
        /// <param name="propID">A VSHPROPID value, from any of the __VSHPROPID enumerations, or a custom ID.</param>
        /// <param name="value">The new value.</param>
        /// <returns>False if the property is read-only or the value has the wrong type.</returns>
        public virtual bool TrySetProperty(int propID, object? value) {
            switch (propID) {
                case (int)__VSHPROPID.VSHPROPID_Parent:
                case (int)__VSHPROPID.VSHPROPID_FirstChild:
                case (int)__VSHPROPID.VSHPROPID_NextSibling:
                case (int)__VSHPROPID.VSHPROPID_FirstVisibleChild:
                case (int)__VSHPROPID.VSHPROPID_NextVisibleSibling:
                case (int)__VSHPROPID.VSHPROPID_Root:
                    return false;
                case (int)__VSHPROPID.VSHPROPID_EditLabel:
                    if (!CanRename) {
                        return false;
                    }
                    goto case (int)__VSHPROPID.VSHPROPID_Name;
                case (int)__VSHPROPID.VSHPROPID_Name:
                case (int)__VSHPROPID.VSHPROPID_SaveName:
                    if (value is not string newName) {
                        return false;
                    }
                    Name = newName;
                    return true;
            }
            if (properties.TryGetValue(propID, out object? oldValue) && Equals(oldValue, value)) {
                return true;
            }
            bool wasExpanded = IsExpanded;
            properties[propID] = value;
            NotifyPropertyChanged(propID);
            if (IsExpanded != wasExpanded) {
                OnExpandedChanged();
            }
            return true;
        }

        /// <summary>
        /// Gets a property, or null if it does not exist.
        /// </summary>
        /// <param name="propID">A VSHPROPID value or a custom ID.</param>
        /// <returns>The value, or null.</returns>
        public object? GetProperty(int propID) {
            return TryGetProperty(propID, out object? value) ? value : null;
        }

        /// <summary>
        /// Sets a property.
        /// </summary>
        /// <param name="propID">A VSHPROPID value or a custom ID.</param>
        /// <param name="value">The new value.</param>
        /// <exception cref="InvalidOperationException">The property cannot be set to <paramref name="value"/>.</exception>
        public void SetProperty(int propID, object? value) {
            if (!TrySetProperty(propID, value)) {
                throw new InvalidOperationException($"Property {propID} of hierarchy item '{name}' cannot be set to this value");
            }
        }

        /// <summary>
        /// Removes a property from the property bag. Computed properties are not affected.
        /// </summary>
        /// <param name="propID">A VSHPROPID value or a custom ID.</param>
        /// <returns>True if the property was in the bag.</returns>
        public bool ClearProperty(int propID) {
            bool wasExpanded = IsExpanded;
            if (!properties.Remove(propID)) {
                return false;
            }
            NotifyPropertyChanged(propID);
            if (IsExpanded != wasExpanded) {
                OnExpandedChanged();
            }
            return true;
        }

        protected T GetPropertyOrDefault<T>(int propID, T defaultValue) {
            return properties.TryGetValue(propID, out object? value) && value is T typed ? typed : defaultValue;
        }

        /// <summary>
        /// Raises IVsHierarchyEvents.OnPropertyChanged for this item, if it is attached. Call this from a subclass
        /// when a computed property changes.
        /// </summary>
        /// <param name="propID">The property that changed.</param>
        protected void NotifyPropertyChanged(int propID) {
            Hierarchy?.RaisePropertyChanged(this, propID);
        }

        #endregion

        #region Overridable behaviour

        /// <summary>
        /// The canonical name of the item, unique within its hierarchy and compared case-insensitively.
        /// Defaults to the names on the path from the root, separated by backslashes; the root uses its own name.
        /// </summary>
        /// <returns>The canonical name.</returns>
        public virtual string GetCanonicalName() {
            if (Parent is null) {
                return name;
            }
            if (Parent.Parent is null) {
                return name;
            }
            return Parent.GetCanonicalName() + "\\" + name;
        }

        /// <summary>
        /// Whether the item may be deleted. By default every item but the root can be removed.
        /// </summary>
        /// <param name="deleteOperation">A __VSDELETEITEMOPERATION value.</param>
        /// <returns>True if the operation is allowed.</returns>
        public virtual bool CanDelete(uint deleteOperation) {
            return Parent is not null;
        }

        /// <summary>
        /// Called by the delete handler before the item is removed from the hierarchy. Override it to delete the
        /// backing storage for __VSDELETEITEMOPERATION.DELITEMOP_DeleteFromStorage.
        /// </summary>
        /// <param name="deleteOperation">A __VSDELETEITEMOPERATION value.</param>
        /// <returns>False to cancel the deletion.</returns>
        protected internal virtual bool OnDeleting(uint deleteOperation) {
            return true;
        }

        /// <summary>
        /// Called after the item was expanded or collapsed; <see cref="IsExpanded"/> has the new state already.
        /// To create the children when the item is first expanded, derive from <see cref="LazyHierarchyNode"/>.
        /// </summary>
        protected virtual void OnExpandedChanged() {
        }

        /// <summary>
        /// Called after the node received its item ID.
        /// </summary>
        protected internal virtual void OnAttached() {
        }

        /// <summary>
        /// Called before the node gives up its item ID.
        /// </summary>
        protected internal virtual void OnDetaching() {
        }

        #endregion

        static VSHierarchyNode? SkipHidden(VSHierarchyNode? node) {
            while (node is not null && node.IsHidden) {
                node = node.NextSibling;
            }
            return node;
        }

        static int ToVariant(VSHierarchyNode? node) {
            return unchecked((int)(node?.ItemID ?? VSItemID.Nil));
        }

        public override string ToString() {
            return $"{name} (0x{ItemID:X8})";
        }
    }
}
