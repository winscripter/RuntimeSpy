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
using System.Threading;

namespace RuntimeSpy.OLE.Runtime {
    public class OLERuntime {
        static readonly object syncRoot = new();

        readonly List<string> clipboardFormats = new() { "<Blank>" };
        readonly IOLERuntimeLastErrorService lastErrorService;
        int lockNum;

        public OLERuntime(IOLERuntimeLastErrorService lastErrorService) {
            this.lastErrorService = lastErrorService;
        }

        public void Lock(bool incrementLockCount) {
            if (incrementLockCount) {
                Interlocked.Increment(ref lockNum);
            } else {
                UnlockServer();
            }
        }

        public void UnlockServer() {
            while (true) {
                int current = Volatile.Read(ref lockNum);
                if (current == 0)
                    throw new InvalidOperationException("Unbalanced LockServer(FALSE).");
                if (Interlocked.CompareExchange(ref lockNum, current - 1, current) == current)
                    return;
            }
        }

        public int User32RegisterClipboardFormat(string formatName) {
            lock (syncRoot) {
                if (clipboardFormats.Contains(formatName)) {
                    lastErrorService.SetLastError(unchecked((int)0x80004005));
                    return 0;
                }
                clipboardFormats.Add(formatName);
                return clipboardFormats.Count - 1;  // .Count - 1 is greater than 0
            }
        }

        public string? User32GetClipboardFormatName(int format) {
            return format >= clipboardFormats.Count || format < 0
                ? null
                : clipboardFormats[format];
        }
    }
}
