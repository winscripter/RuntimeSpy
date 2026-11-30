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

using RuntimeSpy.Contracts.VirtualMachine;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// The default load policy: any file up to a maximum size may be loaded.
    /// </summary>
    public sealed class DllLoadSafetyCheck : IVMDllLoadSafetyCheck {
        public const long DefaultMaxFileSize = 32L * 1024 * 1024;

        /// <summary>
        /// Creates the policy.
        /// </summary>
        /// <param name="maxFileSize">The biggest file, in bytes, that may be loaded.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxFileSize"/> isn't positive.</exception>
        public DllLoadSafetyCheck(long maxFileSize = DefaultMaxFileSize) {
            if (maxFileSize <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxFileSize));

            MaxFileSize = maxFileSize;
        }

        /// <summary>
        /// The biggest file, in bytes, that may be loaded.
        /// </summary>
        public long MaxFileSize { get; }

        /// <inheritdoc/>
        public bool IsSafeToLoad(string path, long fileSize) => fileSize >= 0 && fileSize <= MaxFileSize;
    }
}
