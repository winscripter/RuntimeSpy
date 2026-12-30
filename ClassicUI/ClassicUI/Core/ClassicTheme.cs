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

namespace ClassicUI {
    public enum ClassicTheme {
        Windows11,
        Windows10,
        Windows8,
        Windows7Aero,
        Windows7Basic,
        Windows7Classic,
        WindowsXP,
        Windows98,
    }

    public enum ClassicWindowState {
        Normal,
        Minimized,
        Maximized,
    }

    public readonly record struct ClassicWindowBounds(double Left, double Top, double? Width, double? Height);

    public static class ClassicThemeExtensions {
        public static string ToCssClass(this ClassicTheme theme) => theme switch {
            ClassicTheme.Windows11 => "cui-win11",
            ClassicTheme.Windows10 => "cui-win10",
            ClassicTheme.Windows8 => "cui-win8",
            ClassicTheme.Windows7Aero => "cui-win7-aero",
            ClassicTheme.Windows7Basic => "cui-win7-basic",
            ClassicTheme.Windows7Classic => "cui-win7-classic",
            ClassicTheme.WindowsXP => "cui-winxp",
            ClassicTheme.Windows98 => "cui-win98",
            _ => "cui-win11",
        };

        public static string ToFamilyCssClass(this ClassicTheme theme) => theme switch {
            ClassicTheme.Windows11 or ClassicTheme.Windows10 => "cui-fam-modern",
            ClassicTheme.Windows8 => "cui-fam-metro",
            ClassicTheme.Windows7Aero or ClassicTheme.Windows7Basic => "cui-fam-seven",
            ClassicTheme.WindowsXP => "cui-fam-luna",
            _ => "cui-fam-classic",
        };

        public static string GetDisplayName(this ClassicTheme theme) => theme switch {
            ClassicTheme.Windows11 => "Windows 11",
            ClassicTheme.Windows10 => "Windows 10",
            ClassicTheme.Windows8 => "Windows 8 / 8.1",
            ClassicTheme.Windows7Aero => "Windows 7 (Aero)",
            ClassicTheme.Windows7Basic => "Windows 7 (Basic)",
            ClassicTheme.Windows7Classic => "Windows 7 (Classic)",
            ClassicTheme.WindowsXP => "Windows XP",
            ClassicTheme.Windows98 => "Windows 98",
            _ => theme.ToString(),
        };

        public static bool SupportsDarkMode(this ClassicTheme theme) =>
            theme is ClassicTheme.Windows11 or ClassicTheme.Windows10;

        public static string ToThemeRootClasses(this ClassicTheme theme, bool darkMode = false) =>
            $"cui-theme {theme.ToCssClass()} {theme.ToFamilyCssClass()}" +
            (darkMode && theme.SupportsDarkMode() ? " cui-dark" : "");
    }
}
