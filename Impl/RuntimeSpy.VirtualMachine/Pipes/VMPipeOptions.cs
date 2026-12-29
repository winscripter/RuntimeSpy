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

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// How <see cref="VMPipes.CreateServer"/> creates a pipe.
    /// </summary>
    public sealed class VMPipeOptions {
        /// <summary>
        /// What the server does with the pipe: reads from it, writes to it, or both.
        /// </summary>
        public FileAccess Access { get; set; } = FileAccess.ReadWrite;

        /// <summary>
        /// Whether what's written stays apart as messages (PIPE_TYPE_MESSAGE) rather than
        /// becoming one stream of bytes. A client chooses itself whether it reads messages.
        /// </summary>
        public bool Messages { get; set; }

        /// <summary>
        /// How many servers can have the name at once, 1 to 254, or 255 for any number. Each
        /// serves one client, so it's also how many clients the pipe can have.
        /// </summary>
        public int MaxInstances { get; set; } = 1;

        /// <summary>
        /// How many bytes wait in each direction before writes wait: 4 KiB to 64 KiB.
        /// </summary>
        public int BufferSize { get; set; } = 64 * 1024;
    }
}
