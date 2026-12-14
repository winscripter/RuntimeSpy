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
using System.Runtime.CompilerServices;

namespace RuntimeSpy.ProjectSystem.Core {
    /// <summary>
    /// <para>
    ///   Stands in for IUnknown pointers in interop signatures that return an <see cref="IntPtr"/>, such as
    ///   IVsHierarchy.GetNestedHierarchy. COM interop (Marshal.GetIUnknownForObject) is not available in the
    ///   browser, so each object instead gets an opaque handle that <see cref="GetObject(nint)"/> turns back
    ///   into the object.
    /// </para>
    /// <para>
    ///   A handle is stable for the lifetime of its object, never keeps the object alive, and must never be
    ///   dereferenced as a pointer.
    /// </para>
    /// </summary>
    public static class ObjectHandleTable {
        static readonly object gate = new();
        static readonly ConditionalWeakTable<object, Entry> handles = new();
        static readonly Dictionary<nint, WeakReference<object>> objects = new();
        static long lastHandle;

        /// <summary>
        /// Gets the handle of an object, creating one the first time.
        /// </summary>
        /// <param name="obj">The object.</param>
        /// <returns>A non-zero handle.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="obj"/> is null.</exception>
        public static nint GetHandle(object obj) {
            if (obj is null) {
                throw new ArgumentNullException(nameof(obj));
            }
            lock (gate) {
                if (handles.TryGetValue(obj, out Entry? entry)) {
                    return entry.Handle;
                }
                nint handle = (nint)(++lastHandle);
                handles.Add(obj, new Entry(handle));
                objects.Add(handle, new WeakReference<object>(obj));
                return handle;
            }
        }

        /// <summary>
        /// Gets the object behind a handle.
        /// </summary>
        /// <param name="handle">A handle from <see cref="GetHandle(object)"/>.</param>
        /// <returns>The object, or null if the handle is unknown or its object has been collected.</returns>
        public static object? GetObject(nint handle) {
            lock (gate) {
                return objects.TryGetValue(handle, out WeakReference<object>? reference) && reference.TryGetTarget(out object? obj) ? obj : null;
            }
        }

        /// <summary>
        /// Gets the object behind a handle as <typeparamref name="T"/>.
        /// </summary>
        /// <typeparam name="T">The expected type or interface.</typeparam>
        /// <param name="handle">A handle from <see cref="GetHandle(object)"/>.</param>
        /// <returns>The object, or null if it is unknown, collected or not a <typeparamref name="T"/>.</returns>
        public static T? GetObject<T>(nint handle) where T : class {
            return GetObject(handle) as T;
        }

        sealed class Entry {
            public Entry(nint handle) => Handle = handle;

            public nint Handle { get; }

            ~Entry() {
                lock (gate) {
                    objects.Remove(Handle);
                }
            }
        }
    }
}
