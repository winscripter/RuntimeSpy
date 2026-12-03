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

namespace RuntimeSpy.Contracts.Application.Openers {
    /// <summary>
    /// Marker interface.
    /// </summary>
    public interface IFileOpenResult {
    }

    /// <summary>
    /// Result of the file open operation when the file opens with the text editor.
    /// </summary>
    public interface IFileOpenResultTextEditor : IFileOpenResult {
        /// <summary>
        /// ID of the document containing the editor containing the open file.
        /// </summary>
        string DocumentId { get; }
    }

    /// <summary>
    /// Result of the file open operation when the file opens with the code editor.
    /// </summary>
    public interface IFileOpenResultCodeEditor : IFileOpenResultTextEditor {
    }

    /// <summary>
    /// Result of the file open operation when the file opens with the hex editor.
    /// </summary>
    public interface IFileOpenResultHexEditor : IFileOpenResultTextEditor {
    }

    /// <summary>
    /// Result of the file open operation when the file opens as a program running in the VM.
    /// </summary>
    public interface IFileOpenResultExecutable : IFileOpenResult {
        /// <summary>
        /// PID of the target process in VM.
        /// </summary>
        int PID { get; }
    }

    /// <summary>
    /// Result of the file open operation when the file can't open. (No data)
    /// </summary>
    public interface IFileOpenResultCannotOpen : IFileOpenResult {
    }

    /// <summary>
    /// Result of the file open operation when the file opens using an integrated feature.
    /// </summary>
    public interface IFileOpenResultIntegratedFeature : IFileOpenResult {
    }

    /// <summary>
    /// Result of the file open operation when the file opens using an extension.
    /// </summary>
    public interface IFileOpenResultExtension : IFileOpenResult {
    }

    /// <summary>
    /// Result of the file open operation when the file opens using a feature.
    /// </summary>
    public interface IFileOpenResultFeature : IFileOpenResult {
    }
}
