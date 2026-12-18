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

using ClassicUI;
using ClassicUI.Core;
using Microsoft.AspNetCore.Components;

namespace devenv.Layout {
    public partial class MainLayout {
        static MainLayout? instance;

        public static MainLayout Instance {
            get => instance!;
            set {
                if (instance is not null)
                    throw new InvalidOperationException("Instance already exists");
                instance = value;
            }
        }

        //
        // ClassicUI
        //

        readonly List<RenderFragment> cuiRenderables = [];

        ClassicTheme cuiTheme = ClassicTheme.Windows8;
        string? cuiAccent = null;
        bool cuiDark = false;
        bool cuiAccentTitleBars = true;
        bool cuiAccentBorders = true;
        bool cuiAccentShell = true;

        public bool ShowLockScreen { get; set; }

        public void Update() => StateHasChanged();

        protected override void OnAfterRender(bool firstRender) {
            if (firstRender) {
                Instance = this;
            }
        }

        public sealed class ScopedClassicUIComponents : IScopedClassicUIComponents {
            public void Add(RenderFragment fragment) {
                Instance.cuiRenderables.Add(fragment);
                Instance.Update();
            }
        }
    }
}
