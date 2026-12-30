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
using System;
using System.Collections.Generic;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   An item of Solution Explorer whose children are created when it is first expanded, for trees that are
    ///   too big to build at once. Override <see cref="CreateChildren"/>; the children can be lazy as well.
    /// </para>
    /// <para>
    ///   The children stay when the item is collapsed. If they could not be created, the error is shown in
    ///   their place, and expanding the item again tries again.
    /// </para>
    /// </summary>
    public abstract class LazyHierarchyNode : CustomHierarchyNode {
        bool hasFailed;

        /// <summary>
        /// Creates a detached node.
        /// </summary>
        /// <param name="name">The name of the item.</param>
        /// <param name="icon">The icon, as a URI an img element can show, or null for that of a plain file.</param>
        protected LazyHierarchyNode(string name, string? icon = null) : base(name, icon) {
        }

        /// <summary>
        /// Whether the children have been created. Until then the item can be expanded, even though it has none.
        /// </summary>
        public bool IsLoaded { get; private set; }

        /// <summary>
        /// Creates the children, detached. Called once, when the item is first expanded.
        /// </summary>
        /// <returns>The children. An exception is shown to the user in place of them.</returns>
        protected abstract IEnumerable<VSHierarchyNode> CreateChildren();

        /// <summary>
        /// Creates the children now, if they have not been created yet and the item is in a hierarchy.
        /// </summary>
        public void Load() {
            if (IsLoaded || Hierarchy is null) {
                return;
            }

            VSHierarchyNode[] children;
            try {
                children = CreateChildren().ToArray();
            } catch (Exception ex) {
                hasFailed = true;
                children = new VSHierarchyNode[] { new CustomHierarchyNode("Could not load: " + ex.Message, ErrorIcon) };
            }

            IsLoaded = true;
            if (children.Length > 0) {
                Hierarchy.AddItems(this, children);
            } else {
                Hierarchy.InvalidateItems(this);    // it can no longer be expanded
            }
        }

        protected override void OnExpandedChanged() {
            if (IsExpanded) {
                Load();
            } else if (hasFailed && Hierarchy is not null) {
                hasFailed = false;
                IsLoaded = false;
                Hierarchy.RemoveChildren(this);
            }
        }

        /// <summary>
        /// Creates the children of an item that was expanded before it was added. Call the base method when overriding this.
        /// </summary>
        protected internal override void OnAttached() {
            if (IsExpanded) {
                Load();
            }
        }

        public override bool TryGetProperty(int propID, out object? value) {
            if (propID == (int)__VSHPROPID.VSHPROPID_Expandable && !IsLoaded) {
                value = true;
                return true;
            }
            return base.TryGetProperty(propID, out value);
        }

        static string ErrorIcon => KnownImages.StatusInvalid.GetWebDataUri();
    }
}
