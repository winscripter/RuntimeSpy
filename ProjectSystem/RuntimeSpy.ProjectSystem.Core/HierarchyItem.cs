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

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

namespace RuntimeSpy.ProjectSystem.Core {
    public interface IHierarchyItemFactoryService {
        HierarchyItem CreateNewHierarchyItem(string? initialName);
        THierarchyItem CreateNewHierarchyItem<THierarchyItem>(Action<THierarchyItem> configure)
            where THierarchyItem : HierarchyItem;
    }

    public class HierarchyItemEqualityComparer : IEqualityComparer<HierarchyItem> {
        public bool Equals(HierarchyItem? x, HierarchyItem? y) {
            return x?.Equals(y) == true;
        }

        public int GetHashCode([DisallowNull] HierarchyItem obj) {
            return obj.GetHashCode();
        }
    }

    /// <summary>
    /// Base hierarchy item.
    /// </summary>
    public class HierarchyItem : INotifyPropertyChanged, INotifyPropertyChanging, IEquatable<HierarchyItem> {
        static long nextTag = 0;

        protected bool isExpanded;
        protected bool isDeleted;
        protected bool isAlwaysExpanded;
        protected bool isInvisible;
        protected bool isInvisibleChangeable;
        protected bool isRenameable = true;
        protected string name;
        protected string? icon;
        protected bool iconChangeable = true;
        protected object tag;

        public HierarchyItem(string? initialName = null) {
            name = initialName ?? string.Empty;
            tag = CreateInitialTag();
        }

        protected static long NextTag() {
            // Prefer Interlocked, since the Contracts project could be used in
            // multithreadable environments in the future
            return Interlocked.Increment(ref nextTag) - 1;
        }

        protected virtual void OnRename() {
        }

        protected virtual void OnChangeIcon() {
        }

        protected virtual void OnChangeTag() {
        }

        protected virtual bool TryDelete() {
            return true;
        }

        protected virtual bool IsCorrectTag(object tag) {
            return true;
        }

        protected virtual object CreateInitialTag() {
            return NextTag();
        }

        protected virtual void OnChangeInvisibility() {
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        public event PropertyChangingEventHandler? PropertyChanging;

        public event EventHandler? OnExpand;
        public event EventHandler? OnCollapse;

        public virtual bool IsAlwaysExpanded {
            get {
                EnsureNotDeleted();
                return isAlwaysExpanded;
            }
        }

        public virtual void Expand() {
            EnsureNotDeleted();
            OnExpand?.Invoke(this, EventArgs.Empty);
        }

        public virtual void Collapse() {
            EnsureNotDeleted();
            OnCollapse?.Invoke(this, EventArgs.Empty);
        }

        public virtual IList<HierarchyItem> Children { get; protected set; } = new List<HierarchyItem>();

        /// <summary>
        /// Whether the item can be expanded. It may be, while <see cref="Children"/> is still empty, if they are created on demand.
        /// </summary>
        public virtual bool IsExpandable => Children.Count > 0;

        /// <summary>
        /// The style classes of the item (CSS classes, in the web UI).
        /// </summary>
        public virtual IEnumerable<string> Classes => Array.Empty<string>();

        public virtual bool IsInvisible {
            get {
                EnsureNotDeleted();
                return isInvisible;
            }
            set {
                EnsureNotDeleted();
                EnsureInvisibleChangeable();
                if (isInvisible != value) {
                    PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(nameof(IsInvisible)));
                    isInvisible = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsInvisible)));
                    OnChangeInvisibility();
                }
            }
        }

        // we use long for tags by default, but this can be overridable
        public virtual object Tag {
            get {
                EnsureNotDeleted();
                return tag;
            }
            set {
                EnsureNotDeleted();
                EnsureCorrectTag(value);
                if (tag != value) {
                    PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(nameof(Tag)));
                    tag = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Tag)));
                    OnChangeTag();
                }
            }
        }

        public virtual string? Icon {
            get {
                EnsureNotDeleted();
                return icon;
            }
            set {
                EnsureNotDeleted();
                EnsureIconChangeable();
                if (icon != value) {
                    PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(nameof(Icon)));
                    icon = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Icon)));
                    OnChangeIcon();
                }
            }
        }

        public virtual string Name {
            get {
                EnsureNotDeleted();
                return name;
            }
            set {
                EnsureNotDeleted();
                EnsureRenameable();
                if (name != value) {
                    PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(nameof(Name)));
                    name = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
                    OnRename();
                }
            }
        }

        public virtual bool Delete() {
            EnsureNotDeleted();     // can't delete if it's already deleted
            if (!TryDelete()) {
                return false;
            }
            isDeleted = true;
            return true;
        }

        public virtual bool IsDeleted => isDeleted;

        public virtual bool IsRenameable {
            get {
                EnsureNotDeleted();
                return isRenameable;
            }
        }

        public bool IsVisible => !IsInvisible;

        public virtual bool IsExpanded {
            get {
                EnsureNotDeleted();
                return isExpanded;
            }
        }

        public virtual void Complement() {
            EnsureNotDeleted();
            if (isExpanded) {
                Collapse();
            } else {
                Expand();
            }
        }

        /// <summary>
        /// Recreates this exact same hierarchy item using only the specified children. This is used
        /// in the search operation to provide a hierarchy containing a tree of nodes with their
        /// parent that match the query.
        /// </summary>
        /// <param name="newChildren">
        /// New children
        /// </param>
        /// <returns>
        /// A clone of this hierarchy item with specified children.
        /// </returns>
        public virtual HierarchyItem RecreateWithChildren(IList<HierarchyItem> newChildren) {
            return new(name) {
                Icon = icon,
                isRenameable = isRenameable,
                isDeleted = isDeleted,
                iconChangeable = iconChangeable,
                isExpanded = isExpanded,
                isAlwaysExpanded = isAlwaysExpanded,
                tag = tag,
                Children = newChildren
            };
        }

        protected void EnsureNotDeleted() {
            if (isDeleted) {
                throw new InvalidOperationException("This hierarchy item has been deleted");
            }
        }

        protected void EnsureRenameable() {
            if (!isRenameable) {
                throw new InvalidOperationException("The name of this hierarchy item cannot be changed");
            }
        }

        protected void EnsureIconChangeable() {
            if (!iconChangeable) {
                throw new InvalidOperationException("The icon of this hierarchy item cannot be changed");
            }
        }

        protected void EnsureCorrectTag(object obj) {
            bool tagIsSuitableForThisImplementation = IsCorrectTag(obj);
            if (!tagIsSuitableForThisImplementation) {
                throw new InvalidOperationException("The provided tag is not suitable for this implementation");
            }
        }

        protected void EnsureInvisibleChangeable() {
            if (!isInvisibleChangeable) {
                throw new InvalidOperationException("The visibility for this hierarchy item cannot be updated");
            }
        }

        public virtual bool Equals(HierarchyItem? other) {
            if (other is null)
                return false;
            return other.Tag == Tag;
        }

        public override bool Equals(object? obj) {
            if (obj is not HierarchyItem item)
                return false;
            return Equals(item);    // Refers to IEquatable<T>.Equals
        }

        public override int GetHashCode() {
            return tag.GetHashCode();
        }
    }
}
