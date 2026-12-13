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

using System.Runtime.InteropServices;

namespace RuntimeSpy.COM {
    /// <summary>
    /// Represents a COM exception which occurs from managed COM APIs.
    /// </summary>
    public class ManagedCOMException : COMException {
        /// <summary>
        /// Initializes a new instance of the <see cref="ManagedCOMException"/> class.
        /// </summary>
        public ManagedCOMException() {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ManagedCOMException"/> class with a specified error message.
        /// </summary>
        /// <param name="message">The message that describes the error.</param>
        public ManagedCOMException(string? message) : base(message) {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ManagedCOMException"/> class with a specified error message and a reference to the inner exception that is the cause of this exception.
        /// </summary>
        /// <param name="message">The message that describes the error.</param>
        /// <param name="innerException">The exception that is the cause of the current exception, or a null reference if no inner exception is specified.</param>
        public ManagedCOMException(string? message, ManagedCOMException? innerException) : base(message, innerException) {
        }
    }
}
