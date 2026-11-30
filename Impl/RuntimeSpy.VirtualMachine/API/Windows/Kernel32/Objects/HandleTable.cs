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

using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    /// <summary>
    /// What a handle allows. Like on Windows, access belongs to the handle, not to the
    /// object: duplicates of a handle share the object (and, for files, the file
    /// pointer), but each can have different access.
    /// </summary>
    [Flags]
    internal enum HandleAccess {
        None = 0,
        Read = 1,
        Write = 2,

        /// <summary>
        /// SYNCHRONIZE: the handle can be waited on.
        /// </summary>
        Synchronize = 4,

        /// <summary>
        /// EVENT_MODIFY_STATE or SEMAPHORE_MODIFY_STATE: the handle can signal the object.
        /// </summary>
        ModifyState = 8,

        All = Read | Write | Synchronize | ModifyState
    }

    /// <summary>
    /// The process's handle table: maps handle values to kernel objects.
    /// </summary>
    /// <remarks>
    /// Like Windows, handle values are multiples of 4 starting at 4, and values of
    /// closed handles are reused. The number of open handles is capped so that a
    /// program can't exhaust host memory by opening handles in a loop.
    /// </remarks>
    internal sealed class HandleTable {
        public const int MaxHandles = 65536;

        private readonly Dictionary<ulong, (KernelObject Object, HandleAccess Access)> entries = new();
        private readonly Stack<ulong> freeValues = new();
        private ulong nextValue = 4;

        /// <summary>
        /// Adds a handle for <paramref name="obj"/>, taking over one reference to it.
        /// Fails when the table is full; the reference then stays with the caller.
        /// </summary>
        public bool TryAdd(KernelObject obj, HandleAccess access, out ulong handle) {
            if (entries.Count >= MaxHandles) {
                handle = 0;
                return false;
            }

            if (freeValues.Count > 0) {
                handle = freeValues.Pop();
            } else {
                handle = nextValue;
                nextValue += 4;
            }

            entries.Add(handle, (obj, access));
            return true;
        }

        /// <summary>
        /// Gets the object of type <typeparamref name="T"/> that <paramref name="handle"/>
        /// refers to. Fails for unknown handles and for objects of another type.
        /// </summary>
        public bool TryGet<T>(ulong handle, [NotNullWhen(true)] out T? obj) where T : KernelObject {
            return TryGet(handle, out obj, out _);
        }

        /// <inheritdoc cref="TryGet{T}(ulong, out T)"/>
        /// <param name="access">What the handle allows.</param>
        public bool TryGet<T>(ulong handle, [NotNullWhen(true)] out T? obj, out HandleAccess access) where T : KernelObject {
            if (entries.TryGetValue(handle, out (KernelObject Object, HandleAccess Access) entry) && entry.Object is T typed) {
                obj = typed;
                access = entry.Access;
                return true;
            }

            obj = null;
            access = HandleAccess.None;
            return false;
        }

        /// <summary>
        /// Closes <paramref name="handle"/>, releasing its reference to the object.
        /// Fails for unknown handles.
        /// </summary>
        public bool TryClose(ulong handle) {
            if (!entries.Remove(handle, out (KernelObject Object, HandleAccess Access) entry))
                return false;

            freeValues.Push(handle);
            entry.Object.Release();
            return true;
        }

        /// <summary>
        /// How many handles are open.
        /// </summary>
        public int Count => entries.Count;

        /// <summary>
        /// Whether no more handles can be added.
        /// </summary>
        public bool IsFull => entries.Count >= MaxHandles;

        /// <summary>
        /// Closes every handle, as when the process ends.
        /// </summary>
        public void CloseAll() {
            foreach (ulong handle in entries.Keys.ToArray())
                TryClose(handle);
        }

        /// <summary>
        /// Every open file object (a file opened through several handles appears once per handle).
        /// </summary>
        public IEnumerable<FileObject> OpenFiles => entries.Values.Select(e => e.Object).OfType<FileObject>();
    }
}
