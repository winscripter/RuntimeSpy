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

using RuntimeSpy.Contracts.Application.Menus;
using devenv.Resources;
using devenv.Layout;

namespace devenv.Boot {
    /// <summary>
    /// Inits the UI aesthetics menu.
    /// </summary>
    static class UIAestheticsMenu {
        public static void Init() {
            IMenu toolsMenu = KnownMenus.Tools;
            IMenuGroup g = toolsMenu.GetOrAddGroup(12);
            IMenuItem item = g.CreateNewMenuWithChildren(0, Strings.Tools_UIAesthetics);

            // Children
            IMenuGroup uiAestheticsGroup = item.Children.GetOrAddGroup(0);
            IMenuItem systemStyle = uiAestheticsGroup.CreateNewMenuWithChildren(0, Strings.Tools_UIAesthetics_WindowStyles);
            //IMenuItem accentColor = uiAestheticsGroup.CreateNewMenuWithChildren(1, Strings.Tools_UIAesthetics_AccentColor);
            //IMenuItem displayColorsOnBorders = uiAestheticsGroup.CreateNewCheckableMenu(2, Strings.Tools_UIAesthetics_BorderColors, false);
            //IMenuItem displayColorsOnTitlebars = uiAestheticsGroup.CreateNewCheckableMenu(3, Strings.Tools_UIAesthetics_TitleBarColors, false);
            //IMenuItem dark = uiAestheticsGroup.CreateNewCheckableMenu(4, Strings.Tools_UIAesthetics_DefaultWindowsAreDark, false);

            // Window styles
            IMenuGroup winStyleGroup = systemStyle.Children.GetOrAddGroup(0);
            IMenuItem win98 = winStyleGroup.CreateNewCheckableMenu(0, "98", false);
            IMenuItem winXP = winStyleGroup.CreateNewCheckableMenu(1, "XP", false);
            IMenuItem win7Aero = winStyleGroup.CreateNewCheckableMenu(2, "7 (Aero)", false);
            IMenuItem win7Basic = winStyleGroup.CreateNewCheckableMenu(3, "7 (Basic)", false);
            IMenuItem win7Classic = winStyleGroup.CreateNewCheckableMenu(4, "7 (Classic)", false);
            IMenuItem win8 = winStyleGroup.CreateNewCheckableMenu(5, "8", true);
            IMenuItem win10 = winStyleGroup.CreateNewCheckableMenu(6, "10", false);
            IMenuItem win11 = winStyleGroup.CreateNewCheckableMenu(7, "11", false);
            IMenuItem[] allWindowStyleOptions = [win98, winXP, win7Aero, win7Basic, win7Classic, win8, win10, win11];

            win98.Clicked += (s) => {
                CheckOnly(win98);
                MainLayout.Instance.CuiTheme = ClassicUI.ClassicTheme.Windows98;
                return Task.CompletedTask;
            };

            winXP.Clicked += (s) => {
                CheckOnly(winXP);
                MainLayout.Instance.CuiTheme = ClassicUI.ClassicTheme.WindowsXP;
                return Task.CompletedTask;
            };

            win7Classic.Clicked += (s) => {
                CheckOnly(win7Classic);
                MainLayout.Instance.CuiTheme = ClassicUI.ClassicTheme.Windows7Classic;
                return Task.CompletedTask;
            };

            win7Basic.Clicked += (s) => {
                CheckOnly(win7Basic);
                MainLayout.Instance.CuiTheme = ClassicUI.ClassicTheme.Windows7Basic;
                return Task.CompletedTask;
            };

            win7Aero.Clicked += (s) => {
                CheckOnly(win7Aero);
                MainLayout.Instance.CuiTheme = ClassicUI.ClassicTheme.Windows7Aero;
                return Task.CompletedTask;
            };

            win8.Clicked += (s) => {
                CheckOnly(win8);
                MainLayout.Instance.CuiTheme = ClassicUI.ClassicTheme.Windows8;
                return Task.CompletedTask;
            };

            win10.Clicked += (s) => {
                CheckOnly(win10);
                MainLayout.Instance.CuiTheme = ClassicUI.ClassicTheme.Windows10;
                return Task.CompletedTask;
            };

            win11.Clicked += (s) => {
                CheckOnly(win11);
                MainLayout.Instance.CuiTheme = ClassicUI.ClassicTheme.Windows11;
                return Task.CompletedTask;
            };

            void CheckOnly(IMenuItem target) {
                foreach (IMenuItem item in allWindowStyleOptions) {
                    item.IsChecked = false;
                }
                target.IsChecked = true;
            }
        }
    }
}
