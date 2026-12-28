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

using RuntimeSpy.ImageCatalog;
using RuntimeSpy.ProjectSystem.Core;

namespace RuntimeSpy.DecompilerProjects.Managed {
    class ImplicitUsing : CustomHierarchyNode {
        public ImplicitUsing(string name) : base(name, KnownImages.Namespace.GetWebDataUri()) {
        }

        public override IEnumerable<HierarchyNodeCommand> GetCommands() {
            yield return new HierarchyNodeCommand("Delete", () => {
                Hierarchy!.RemoveItem(this);
                return Task.CompletedTask;
            });
        }
    }

    class ImplicitUsings : CustomHierarchyNode {
        readonly IDecompilerUIBindings bindings;

        public ImplicitUsings(IDecompilerUIBindings bindings) : base(name: "Implicit Usings", icon: KnownImages.Namespace.GetWebDataUri()) {
            this.bindings = bindings;
        }

        public IEnumerable<string> AllUsings => Children.OfType<ImplicitUsing>().Select(x => x.Name);

        public override IEnumerable<HierarchyNodeCommand> GetCommands() {
            yield return new HierarchyNodeCommand("Add...", () => {
                bindings.ShowAddUsingsDlg((dlgData) => {
                    // The project may have been closed while the dialog was open.
                    if (dlgData is not null && Hierarchy is not null && !AllUsings.Contains(dlgData)) {
                        // The hierarchy links the nodes, and tells Solution Explorer to draw them.
                        Hierarchy.AddItem(this, new ImplicitUsing(dlgData));
                    }
                });
                return Task.CompletedTask;
            });
        }
    }
}
