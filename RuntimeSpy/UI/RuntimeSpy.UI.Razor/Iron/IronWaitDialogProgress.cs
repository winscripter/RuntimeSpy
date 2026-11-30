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

namespace RuntimeSpy.UI.Razor.Iron {
    /// <summary>
    /// What an <see cref="IronWaitDialog"/> shows, like Visual Studio's <c>ThreadedWaitDialogProgressData</c>.
    /// </summary>
    /// <remarks>
    /// Being a record, an update can change just one part of the current state:
    /// <code>
    /// dialog.Report(dialog.Progress with { CurrentStep = 3 });
    /// </code>
    /// </remarks>
    /// <param name="Message">The main text, such as "Loading solution...".</param>
    /// <param name="ProgressText">Smaller text below the progress bar, such as the current file, or <see langword="null"/>.</param>
    /// <param name="StatusBarText">Text for the IDE status bar while the dialog is open, or <see langword="null"/> to leave it alone.</param>
    /// <param name="IsCancelable">Whether the dialog has a Cancel button.</param>
    /// <param name="CurrentStep">How many steps are done. Only used when <paramref name="TotalSteps"/> is positive.</param>
    /// <param name="TotalSteps">The number of steps, or 0 for a marquee bar when the amount of work is unknown.</param>
    public sealed record IronWaitDialogProgress(
        string Message,
        string? ProgressText = null,
        string? StatusBarText = null,
        bool IsCancelable = false,
        int CurrentStep = 0,
        int TotalSteps = 0);
}
