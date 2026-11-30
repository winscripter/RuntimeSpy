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

using Microsoft.VisualStudio.OLE.Interop;
using RuntimeSpy.COM;
using RuntimeSpy.OLE.Enumeration;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;

namespace RuntimeSpy.OLE {
    /// <summary>
    /// Flags for ROT registration
    /// </summary>
    enum ROTRegisterFlags {
        /// <summary>
        /// Always keep it alive in the ROT.
        /// </summary>
        RegistrationKeepsAlive=1,

        /// <summary>
        /// Always allow any access regardless of security settings.
        /// </summary>
        AllowAnyClient=2
    }

    /// <summary>
    /// Entry in the Running Object Table
    /// </summary>
    sealed class ROTEntry {
        public ROTEntry(object @object, IMoniker identifier, ROTRegisterFlags flags, uint cookie) {
            Object = @object;
            Identifier = identifier;
            Flags = flags;
            Cookie = cookie;
        }

        public object Object { get; }
        public IMoniker Identifier { get; }
        public ROTRegisterFlags Flags { get; }
        public uint Cookie { get; }
        public FILETIME[] FileTime { get; set; } = Array.Empty<FILETIME>();
    }

    /// <summary>
    /// Creates a registration cookie.
    /// </summary>
    struct ROTRegistrationCookieCreator {
        uint cookieCounter;

        public void Initialize() {
            cookieCounter = 1;
        }

        public void Next() {
            if (cookieCounter == uint.MaxValue) {
                throw new InvalidOperationException("Reached too many OLE ROT cookies");
            }
            cookieCounter++;
        }

        public readonly uint Get() {
            return cookieCounter;
        }
    }

    /// <summary>
    /// <para>
    /// Implements the Running Object Table. A Running Object Table (ROT) represents a system-wide collection of COM interfaces that
    /// are in use by applications.
    /// </para>
    /// <para>
    /// Imagine Microsoft Excel has an open workbook exposed through COM. Another application wants to access that workbook. Instead of
    /// creating a new Excel instance, it can query the ROT, find the registered workbook, retrieve the COM object, and interact with it.
    /// </para>
    /// </summary>
    [Export(typeof(IRunningObjectTable))]
    public class RunningObjectTable : IRunningObjectTable {
        readonly ROTRegistrationCookieCreator registrationCookieCreator;
        readonly List<ROTEntry> entries = new();

        public void Register(uint grfFlags, object punkObject, IMoniker pmkObjectName, out uint pdwRegister) {
            if (entries.Any(x => x.Identifier == pmkObjectName || x.Object == punkObject)) {
                pdwRegister = 0;
                return;
            }

            registrationCookieCreator.Next();
            uint cookie = registrationCookieCreator.Get();
            pdwRegister = cookie;
            entries.Add(new ROTEntry(punkObject, pmkObjectName, (ROTRegisterFlags)grfFlags, cookie));
        }

        public void Revoke(uint dwRegister) {
            ROTEntry? withCookie = entries.FirstOrDefault(x => x.Cookie == dwRegister);
            if (withCookie is not null) {
                entries.Remove(withCookie);
            }
        }

        public int IsRunning(IMoniker pmkObjectName) {
            pmkObjectName.Hash(out uint theHash);
            return entries.Any(x => {
                x.Identifier.Hash(out uint targetHash);
                return targetHash == theHash;
            }).AsHRESULT();
        }

        public void GetObject(IMoniker pmkObjectName, out object ppunkObject) {
            ppunkObject = null!;
            pmkObjectName.Hash(out uint hash);
            foreach (ROTEntry entry in entries) {
                entry.Identifier.Hash(out uint idHash);
                if (hash == idHash) {
                    ppunkObject = entry.Object;
                }
            }
        }

        public void NoteChangeTime(uint dwRegister, FILETIME[] pFileTime) {
            ROTEntry? withCookie = entries.FirstOrDefault(x => x.Cookie == dwRegister);
            if (withCookie is not null) {
                withCookie.FileTime = pFileTime;
            }
        }

        public void GetTimeOfLastChange(IMoniker pmkObjectName, FILETIME[] pFileTime) {
            pmkObjectName.Hash(out uint hash);
            foreach (ROTEntry entry in entries) {
                entry.Identifier.Hash(out uint idHash);
                if (hash == idHash) {
                    FILETIME[] fileTimeOfThisObject = entry.FileTime;
                    int length = Math.Min(pFileTime.Length, fileTimeOfThisObject.Length);

                    // PERF: Span<T> based copy is much faster than an array-based copy
                    fileTimeOfThisObject.AsSpan(0, length).CopyTo(pFileTime);
                }
            }
        }

        public void EnumRunning(out IEnumMoniker ppenumMoniker) {
            ppenumMoniker = new EnumMoniker(new EnumBase<IMoniker>(
                entries.Select(x => x.Identifier),
                () => entries.Select(x => x.Identifier)));
        }
    }
}
