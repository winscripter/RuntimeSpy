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

namespace RuntimeSpy.Extensions.HelpViewer.Core {
    /// <summary>
    /// A page ready to be shown: a self-contained HTML document with no scripts and with images inlined.
    /// </summary>
    public sealed class HelpPage {
        public HelpPage(string path, string title, string html) {
            Path = path;
            Title = title;
            Html = html;
        }

        public string Path { get; }

        public string Title { get; }

        public string Html { get; }
    }
}
