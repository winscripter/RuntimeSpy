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

using ICSharpCode.Decompiler;
using RuntimeSpy.ImageCatalog;
using RuntimeSpy.ProjectSystem.Core;
using RuntimeSpy.UI.Razor.Iron;
using System.Diagnostics;
using Zio;

namespace RuntimeSpy.DecompilerProjects.Managed.Decompilation {
    class DecompilerSettingsNode : CustomHierarchyNode {
        readonly DecompilerSettings ds;
        readonly IProjectSystemUtilityService util;
        readonly UPath projFileName;
        readonly Action settingsApplied;

        public DecompilerSettingsNode(DecompilerSettings ds, UPath projPath, IProjectSystemUtilityService util, Action settingsApplied) : base("Decompiler Settings...", KnownImages.AssemblerSourceFile.GetWebDataUri()) {
            this.ds = ds;
            this.util = util;
            projFileName = projPath;
            this.settingsApplied = settingsApplied;
        }

        public override IEnumerable<HierarchyNodeCommand> GetCommands() {
            yield return new HierarchyNodeCommand("Open Settings...", OpenAsync);
            yield return new HierarchyNodeCommand("View options file", ViewOptionsFileAsync);
        }

        Task ViewOptionsFileAsync() {
            try {
                util.OpenDocument(projFileName.ChangeExtension(".dcopts").FullName, Guid.Empty, null, Guid.Empty);
            } catch (Exception ex) {
                _ = IronMessageBox.ShowAsync(
                    ex.ToString(),
                    "RuntimeSpy",
                    IronMessageBoxButtons.OK,
                    IronMessageBoxIcon.Error);
            }

            return Task.CompletedTask;
        }

        public override async Task OpenAsync() {
            IronWindow window = null!;
            window = await IronRuntime.Current!.CreateWindowAsync<SettingsComponent>(new IronWindowOptions() {
                Title = "Settings...",
                Width = 400,
                Height = 500,
                IsToolWindow = true,
                CanMinimize = false,
                CanMaximize = false
            },
            new Dictionary<string, object?>() {
                { "Settings", ds },
                { "Applied", settingsApplied },
                { "CloseWindow", () => {
                    if (window is null)
                        Debug.WriteLine("Cannot close window: it's null");
                    else
                        _ = window.CloseAsync();
                   }
                }
            });
        }
    }
}
