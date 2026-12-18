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

using RSLicenseUI;
using RuntimeSpy.ProjectSystem.Core.Wizard;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// Implements the default <see cref="WizardCopyright"/> for the RuntimeSpy license.
    /// </summary>
    public class RSCopyright : WizardCopyright {
        public static readonly RSCopyright Default = new();

        public RSCopyright()
            : this(WizardCopyrightButtonAlignment.Main, WizardCopyrightButtonType.LearnMoreButton) {
        }

        public RSCopyright(WizardCopyrightButtonAlignment buttonAlignment, WizardCopyrightButtonType buttonType)
            : base(buttonAlignment, buttonType, shortText: RSLicenseText.ShortText, fullText: RSLicenseText.FullText) {
        }
    }
}
