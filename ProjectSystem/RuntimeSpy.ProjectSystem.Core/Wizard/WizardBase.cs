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

using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace RuntimeSpy.ProjectSystem.Core.Wizard {
    public enum WizardButton {
        Yes,
        No,
        Cancel,
        Back,
        Next,
        Finish,
    }

    public enum WizardButtons {
        OK,
        OKCancel,
        YesNo,
        YesNoCancel,
        NextCancel,
        BackNext,
        BackNextCancel,
        BackNextFinishCancel
    }

    public enum WizardCopyrightButtonAlignment {
        NoButton,
        Bottom,
        Main
    }

    public enum WizardCopyrightButtonType {
        LearnMoreButton,
        LearnMoreHyperlink,
        CustomButton,
        CustomHyperlink
    }

    [Flags]
    public enum WizardLayoutType {
        SideImage = 1,
        Bottom = 2
    }

    public class WizardText {
        public WizardText(int fontSizeInPixels, string text) {
            FontSizeInPixels = fontSizeInPixels;
            Text = text;
        }

        public int FontSizeInPixels { get; set; } = 8;
        public string Text { get; set; }
    }

    public class WizardTextInput : WizardText {
        public WizardTextInput(string defaultText) : base(16, defaultText) {
        }
    }

    public class WizardCombo : WizardText {
        public WizardCombo(string defaultOption, string[] options) : base(16, defaultOption) {
            Options = options;
        }

        public string[] Options { get; }
    }

    public class WizardCheckbox : WizardText {
        public WizardCheckbox(string text, bool checkValue) : base(16, text) {
            Value = checkValue;
        }

        public bool Value { get; set; }
    }

    public class WizardH1 : WizardText {
        public WizardH1(string text) : base(24, text) {
        }
    }

    public class WizardH2 : WizardText {
        public WizardH2(string text) : base(20, text) {
        }
    }

    public class WizardH3 : WizardText {
        public WizardH3(string text) : base(16, text) {
        }
    }

    public class WizardH4 : WizardText {
        public WizardH4(string text) : base(12, text) {
        }
    }

    public class WizardH5 : WizardText {
        public WizardH5(string text) : base(8, text) {
        }
    }

    public class WizardH6 : WizardText {
        public WizardH6(string text) : base(6, text) {
        }
    }

    public class WizardParagraph : WizardText {
        public WizardParagraph(string text) : base(8, text) {
        }
    }

    public class WizardCopyright {
        public WizardCopyright(WizardCopyrightButtonAlignment buttonAlignment, WizardCopyrightButtonType buttonType, string shortText, string fullText) {
            ButtonAlignment = buttonAlignment;
            ButtonType = buttonType;
            ShortText = shortText;
            FullText = fullText;
        }

        public WizardCopyrightButtonAlignment ButtonAlignment { get; }
        public WizardCopyrightButtonType ButtonType { get; }
        public string ShortText { get; }
        public string FullText { get; }
    }

    public class WizardPage {
        public WizardButton[] GrayButtons { get; set; } = Array.Empty<WizardButton>();
        public List<WizardText> MainText { get; set; } = new();
        public WizardLayoutType Layout { get; set; } = 0;
        public WizardButtons Buttons { get; set; }
        public string? SideImage { get; set; }
        public string? WindowTitle { get; set; }
        public WizardCopyright? Copyright { get; set; }
    }

    public class WizardTextEqualityComparer : IEqualityComparer<WizardText> {
        public bool Equals(WizardText? x, WizardText? y) {
            if (x is null)
                return false;
            if (y is null)
                return false;
            return x.FontSizeInPixels == y.FontSizeInPixels && x.Text == y.Text;
        }

        public int GetHashCode([DisallowNull] WizardText obj) {
            return HashCode.Combine(obj.FontSizeInPixels, obj.Text);
        }
    }

    public class DefaultWizardPageEqualityComparer : IEqualityComparer<WizardPage> {
        public bool Equals(WizardPage? x, WizardPage? y) => x is not null && y is not null && x.MainText.Count == y.MainText.Count && x.MainText.SequenceEqual(y.MainText, new WizardTextEqualityComparer());

        public int GetHashCode([DisallowNull] WizardPage obj) => HashCode.Combine(
            obj.Buttons,
            obj.Copyright,
            obj.Layout,
            obj.SideImage,
            obj.WindowTitle,
            HashCode.Combine(obj.MainText));
    }

    public interface ICoreWizardService {
        IWizardHandler StartWizard(WizardDefinition wd);
    }

    public interface IWizardHandler {
        void UpdateWindowButtons(bool minimize, bool maximize, bool close);     // Close won't hide, it will just make the button greyed out
        void UpdateWindowTitle(string title);
        void CloseWizardWindow();
        void ChangePage(int pageIndex);
    }

    public class WizardDefinition {
        int defaultPageIndex;

        public IEqualityComparer<WizardPage> PageEqualityComparer { get; set; } = new DefaultWizardPageEqualityComparer();

        [Import]
        public ICoreWizardService WizardService { get; set; } = null!;

        public IWizardHandler? WizardHandler { get; set; }
        public List<WizardPage> Pages { get; set; } = new();

        public int DefaultPageIndex {
            get => defaultPageIndex;
            set {
                if (value >= Pages.Count) {
                    throw new ArgumentOutOfRangeException(nameof(value), "This index is beyond the number of pages");
                }
                defaultPageIndex = value;
            }
        }
        
        public virtual void OnPageChanged(int pageIndex, WizardPage pageWithIndex) {
        }

        public virtual void OnPageButtonClick(int pageIndex, WizardPage pageWithIndex, WizardButton clickedButton) {
        }

        public virtual void BeforeCloseDialog(int pageIndex, WizardPage pageWithIndex, out bool handled) {
            handled = false;
        }

        public virtual void AfterCloseDialog(int pageIndex, WizardPage pageWithIndex) {
        }
    }
}
