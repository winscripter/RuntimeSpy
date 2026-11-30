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

using RuntimeSpy.Contracts.Application.Extensibility;
using RuntimeSpy.Contracts.Application.ToolBars;
using RuntimeSpy.UI.Razor;
using RuntimeSpy.UI.Razor.Iron;
using System;

namespace RuntimeSpy.Extensions.RubberDuck {
    public class RubberDuckExtension : Extension {
        protected override void InitializeCore(ExtensionServices extensionServices) {
            ToolBarItem rubberDuckItem = new("🐤", "Rubber Duck", false);
            rubberDuckItem.OnClick += RubberDuckItem_OnClick;

            extensionServices.ToolBarService.GetOrAddGroup(2).Add(rubberDuckItem);
        }

        private async void RubberDuckItem_OnClick(object? sender, EventArgs e) {
            IronDialogResult idr = await IronMessageBox.ShowAsync(
                """
                Welcome to the Rubber Duck! 🦆

                This Rubber Duck hopefully understands you. Read your code, explain it to the duck, and as you read back, you'll notice the logical issue.
                """,
                "Rubber Duck",
                IronMessageBoxButtons.OK,
                IronMessageBoxIcon.Question);
            if (idr == IronDialogResult.OK) {
                IronRuntime runtime = RsRazorApplication.Instance!.Iron;
                await runtime.CreateWindowAsync<RubberDuckComponent>(
                    new IronWindowOptions() {
                        X = 5,
                        Y = 5,
                        Width = 400,
                        Height = 360,
                        Title = "Rubber Duck"
                    });
            }
        }
    }
}
