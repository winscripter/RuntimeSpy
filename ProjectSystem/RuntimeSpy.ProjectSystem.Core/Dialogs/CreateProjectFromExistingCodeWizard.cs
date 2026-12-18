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
using RuntimeSpy.ProjectSystem.Core.Resources;
using RuntimeSpy.ProjectSystem.Core.Wizard;
using System;

namespace RuntimeSpy.ProjectSystem.Core.Dialogs {
    public class CreateProjectFromExistingCodeWizard : WizardDefinition {
        readonly WizardPage mainPage = new() {
            MainText = new() {
                new WizardH1(Strings.CreateProjectFromExistingCode_WelcomeToWizard),
                new WizardParagraph(Strings.CreateProjectFromExistingCode_ThisWizardGuide),
                new WizardParagraph(Strings.CreateProjectFromExistingCode_WhatLang),
                new WizardCombo("C#", new[] { "C#", "VB", "C++" })
            },
            Buttons = WizardButtons.BackNextFinishCancel,
            GrayButtons = new[] { WizardButton.Back, WizardButton.Finish },
            Copyright = RSCopyright.Default,
            Layout = WizardLayoutType.SideImage | WizardLayoutType.Bottom,
            WindowTitle = Strings.CreateProjectFromExistingCode_WindowTitle,
            SideImage = KnownImages.NewItem.GetWebDataUri()
        };

        readonly WizardPage page2 = new() {
            MainText = new() {
                new WizardH1(Strings.CreateProjectFromExistingCode_WhereAreFiles),
                new WizardCheckbox(Strings.CreateProjectFromExistingCode_IncludeSubFolders, true),
                new WizardParagraph(Strings.CreateProjectFromExistingCode_ProjectName),
                new WizardTextInput(string.Empty),
                new WizardParagraph(Strings.CreateProjectFromExistingCode_OutputType),
                WizardUtils.CreateOutputTypesComboBox()
            },
            Buttons = WizardButtons.BackNextFinishCancel,
            GrayButtons = new[] { WizardButton.Next },
            Copyright = RSCopyright.Default,
            Layout = WizardLayoutType.SideImage | WizardLayoutType.Bottom,
            WindowTitle = Strings.CreateProjectFromExistingCode_WindowTitle,
            SideImage = KnownImages.NewItem.GetWebDataUri()
        };

        public CreateProjectFromExistingCodeWizard() {
            Pages = new() { mainPage, page2 };
        }

        public override void OnPageButtonClick(int pageIndex, WizardPage pageWithIndex, WizardButton clickedButton) {
            switch (pageIndex) {
                case 0:
                    if (clickedButton == WizardButton.Cancel)
                        WizardHandler!.CloseWizardWindow();
                    else if (clickedButton == WizardButton.Next)
                        WizardHandler!.ChangePage(pageIndex + 1);
                    break;
                case 1:
                    if (clickedButton == WizardButton.Back)
                        WizardHandler!.ChangePage(pageIndex - 1);
                    else if (clickedButton == WizardButton.Cancel)
                        WizardHandler!.CloseWizardWindow();
                    else if (clickedButton == WizardButton.Finish)
                        throw new NotImplementedException();
                    break;
            }
        }
    }
}
