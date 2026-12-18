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

namespace RSLicenseUI {
    /// <summary>
    /// Represents a licensing exception.
    /// </summary>
    public class RSLicenseException : Exception {
        /// <summary>
        /// Initializes a new instance of the <see cref="RSLicenseException"/> class.
        /// </summary>
        public RSLicenseException()
            : base("Fatal licensing exception.") {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="RSLicenseException"/> class with a specified error message.
        /// </summary>
        /// <param name="message">The message that describes the error.</param>
        public RSLicenseException(string? message) : base(message) {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="RSLicenseException"/> class with a specified error message and a reference to the inner exception that is the cause of this exception.
        /// </summary>
        /// <param name="message">The message that describes the error.</param>
        /// <param name="innerException">The exception that is the cause of the current exception, or a null reference if no inner exception is specified.</param>
        public RSLicenseException(string? message, RSLicenseException? innerException) : base(message, innerException) {
        }
    }
}
