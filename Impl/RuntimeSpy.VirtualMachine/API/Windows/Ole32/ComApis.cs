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
//  Implementation of ole32.dll's COM basics
//

using System.Buffers.Binary;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // COM's basics: apartments, task memory and GUIDs. There are no COM classes to create
    // and nothing to marshal; a thread only gets its apartment, so the runtime can tell
    // what it's in.
    //
    // A thread's apartment is single-threaded (COINIT_APARTMENTTHREADED) or the process's
    // multithreaded one. CoInitializeEx counts its calls, and CoUninitialize undoes one;
    // the thread leaves its apartment with the last.
    //
    // The context token (CoGetContextToken) is, as on Windows, a pointer to the apartment's
    // context object: a real IUnknown in guest memory, whose methods are the VM's
    // RuntimeSpyContext_* functions (exported by the VM's ole32.dll under those names, which
    // Windows' doesn't have). It offers no other interfaces.
    //
    // Initialize spies are registered but never called: they'd be told about
    // CoInitializeEx and CoUninitialize, and calling into them isn't supported yet.
    //
    // GUIDs come from the VM's own random numbers (see NextVMRandom), never the host's: the
    // same program gets the same GUIDs every run.
    public partial class WindowsMethods {
        private const uint S_FALSE = 1;
        private const uint E_OUTOFMEMORY = 0x8007000E;
        private const uint E_POINTER = 0x80004003;
        private const uint RPC_E_CHANGED_MODE = 0x80010106;
        private const uint CO_E_NOTINITIALIZED = 0x800401F0;

        private const uint COINIT_APARTMENTTHREADED = 0x2;

        /// <summary>
        /// The most initialize spies registered at once.
        /// </summary>
        private const int MaxInitializeSpies = 1024;

        /// <summary>
        /// Each thread's apartment, by thread ID: whether it's single-threaded, and how many
        /// CoInitializeEx calls it has that CoUninitialize hasn't undone.
        /// </summary>
        private readonly Dictionary<uint, (bool SingleThreaded, int Count)> apartments = new();

        /// <summary>
        /// The cookies of the registered initialize spies.
        /// </summary>
        private readonly HashSet<ulong> initializeSpies = new();

        private ulong nextSpyCookie = 1;

        /// <summary>
        /// The VM's random number generator's state (SplitMix64); 0 until first used.
        /// </summary>
        private ulong randomState;

        /// <summary>
        /// Makes a random (version 4) GUID.
        /// </summary>
        /// <param name="pguid">Receives the GUID.</param>
        /// <returns>S_OK, or E_INVALIDARG for NULL.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="pguid"/> isn't writable; on Windows the program would crash too.</exception>
        public uint CoCreateGuid(ulong pguid) {
            if (pguid == 0)
                return E_INVALIDARG;

            Span<byte> guid = stackalloc byte[16];
            BinaryPrimitives.WriteUInt64LittleEndian(guid, NextVMRandom());
            BinaryPrimitives.WriteUInt64LittleEndian(guid.Slice(8), NextVMRandom());

            // Version 4 (Data3's top four bits), and the RFC 4122 variant.
            guid[7] = (byte)((guid[7] & 0x0F) | 0x40);
            guid[8] = (byte)((guid[8] & 0x3F) | 0x80);

            WriteGuestBytes(pguid, guid);
            return S_OK;
        }

        /// <summary>
        /// Allocates memory that COM calls can hand to each other.
        /// </summary>
        /// <param name="cb">How many bytes; 0 still gets a block.</param>
        /// <returns>The block, or NULL without memory.</returns>
        public ulong CoTaskMemAlloc(ulong cb) {
            return heaps.TryAllocate(processHeap, Math.Max(cb, 1), zero: false, out ulong block) ? block : 0;
        }

        /// <summary>
        /// Frees what CoTaskMemAlloc allocated. NULL does nothing.
        /// </summary>
        /// <param name="pv">The block.</param>
        public void CoTaskMemFree(ulong pv) {
            if (pv != 0)
                heaps.TryFree(processHeap, pv);
        }

        /// <summary>
        /// Puts the calling thread in an apartment.
        /// </summary>
        /// <param name="pvReserved">Must be NULL.</param>
        /// <param name="dwCoInit">COINIT_APARTMENTTHREADED for a single-threaded apartment, otherwise the multithreaded one; the other flags change nothing.</param>
        /// <returns>
        /// S_OK the first time; S_FALSE when the thread is in that kind of apartment already;
        /// RPC_E_CHANGED_MODE if it's in the other kind; E_INVALIDARG if <paramref name="pvReserved"/> isn't NULL.
        /// </returns>
        public uint CoInitializeEx(ulong pvReserved, uint dwCoInit) {
            if (pvReserved != 0)
                return E_INVALIDARG;

            uint thread = processService.CurrentThreadId;
            bool singleThreaded = (dwCoInit & COINIT_APARTMENTTHREADED) != 0;

            if (apartments.TryGetValue(thread, out (bool SingleThreaded, int Count) apartment)) {
                if (apartment.SingleThreaded != singleThreaded)
                    return RPC_E_CHANGED_MODE;

                apartments[thread] = (singleThreaded, apartment.Count + 1);
                return S_FALSE;
            }

            apartments[thread] = (singleThreaded, 1);
            return S_OK;
        }

        /// <summary>
        /// Undoes one CoInitializeEx of the calling thread; with the last, the thread leaves its apartment.
        /// </summary>
        public void CoUninitialize() {
            uint thread = processService.CurrentThreadId;

            if (!apartments.TryGetValue(thread, out (bool SingleThreaded, int Count) apartment))
                return;

            if (apartment.Count <= 1)
                apartments.Remove(thread);
            else
                apartments[thread] = (apartment.SingleThreaded, apartment.Count - 1);
        }

        /// <summary>
        /// Gets the calling thread's COM context: as on Windows, a pointer to the context
        /// object, an IUnknown, which also serves to tell contexts apart. Threads in the
        /// multithreaded apartment share one; each single-threaded apartment has its own.
        /// </summary>
        /// <param name="pToken">Receives the context object.</param>
        /// <returns>S_OK; CO_E_NOTINITIALIZED if the thread isn't in an apartment; E_POINTER for NULL; E_OUTOFMEMORY without memory for the object.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="pToken"/> isn't writable; on Windows the program would crash too.</exception>
        public uint CoGetContextToken(ulong pToken) {
            if (pToken == 0)
                return E_POINTER;

            uint thread = processService.CurrentThreadId;

            if (!apartments.TryGetValue(thread, out (bool SingleThreaded, int Count) apartment))
                return CO_E_NOTINITIALIZED;

            ulong context = GetContextObject(apartment.SingleThreaded, thread);

            if (context == 0)
                return E_OUTOFMEMORY;

            WriteGuestPointer(pToken, context);
            return S_OK;
        }

        /// <summary>
        /// The context object's QueryInterface: it offers no interfaces beyond IUnknown,
        /// which is all the VM's COM contexts do.
        /// </summary>
        /// <param name="This">The context object.</param>
        /// <param name="riid">The interface asked for.</param>
        /// <param name="ppvObject">Receives NULL.</param>
        /// <returns>E_NOINTERFACE, or E_POINTER for a NULL <paramref name="ppvObject"/>.</returns>
        public uint RuntimeSpyContext_QueryInterface(ulong This, ulong riid, ulong ppvObject) {
            const uint E_NOINTERFACE = 0x80004002;

            if (ppvObject == 0)
                return E_POINTER;

            memory.TryWritePointer(ppvObject, 0, pointerSize);
            return E_NOINTERFACE;
        }

        /// <summary>
        /// The context object's AddRef. It lives as long as its apartment, so there's nothing to count.
        /// </summary>
        /// <returns>1.</returns>
        public uint RuntimeSpyContext_AddRef(ulong This) {
            return 1;
        }

        /// <summary>
        /// The context object's Release. It lives as long as its apartment, so there's nothing to count.
        /// </summary>
        /// <returns>1.</returns>
        public uint RuntimeSpyContext_Release(ulong This) {
            return 1;
        }

        /// <summary>
        /// The context object of an apartment, made the first time: a block of the process
        /// heap whose first field points to a vtable of the RuntimeSpyContext_* functions.
        /// </summary>
        /// <returns>The object, or 0 without memory (or the methods' addresses) for it.</returns>
        private ulong GetContextObject(bool singleThreaded, uint thread) {
            if (!singleThreaded && multithreadedContext != 0)
                return multithreadedContext;

            if (singleThreaded && singleThreadedContexts.TryGetValue(thread, out ulong existing))
                return existing;

            if (contextVtable == 0) {
                string[] methods = { "RuntimeSpyContext_QueryInterface", "RuntimeSpyContext_AddRef", "RuntimeSpyContext_Release" };
                ulong size = (ulong)pointerSize;

                if (!heaps.TryAllocate(processHeap, size * (ulong)methods.Length, zero: true, out ulong vtable))
                    return 0;

                for (int i = 0; i < methods.Length; i++) {
                    ulong method = modules.GetEmulatedFunction("ole32.dll", methods[i]);

                    if (method == 0) {
                        heaps.TryFree(processHeap, vtable);
                        return 0;
                    }

                    WriteGuestPointer(vtable + ((ulong)i * size), method);
                }

                contextVtable = vtable;
            }

            // The object: its vtable pointer, then room as if it had fields.
            if (!heaps.TryAllocate(processHeap, 64, zero: true, out ulong context))
                return 0;

            WriteGuestPointer(context, contextVtable);

            if (singleThreaded)
                singleThreadedContexts[thread] = context;
            else
                multithreadedContext = context;

            return context;
        }

        /// <summary>
        /// The context objects' vtable, the multithreaded apartment's object, and each
        /// single-threaded apartment's by thread ID; 0 or absent until first needed.
        /// </summary>
        private ulong contextVtable;
        private ulong multithreadedContext;
        private readonly Dictionary<uint, ulong> singleThreadedContexts = new();

        /// <summary>
        /// Registers an initialize spy. It's never called (see the class remarks).
        /// </summary>
        /// <param name="pSpy">The IInitializeSpy.</param>
        /// <param name="puliCookie">Receives a cookie for CoRevokeInitializeSpy, a ULARGE_INTEGER.</param>
        /// <returns>S_OK, E_INVALIDARG for NULL, or E_OUTOFMEMORY when 1024 are registered.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="puliCookie"/> isn't writable; on Windows the program would crash too.</exception>
        public uint CoRegisterInitializeSpy(ulong pSpy, ulong puliCookie) {
            if (pSpy == 0 || puliCookie == 0)
                return E_INVALIDARG;

            if (initializeSpies.Count >= MaxInitializeSpies)
                return E_OUTOFMEMORY;

            ulong cookie = nextSpyCookie++;
            Span<byte> bytes = stackalloc byte[8];
            BinaryPrimitives.WriteUInt64LittleEndian(bytes, cookie);
            WriteGuestBytes(puliCookie, bytes);
            initializeSpies.Add(cookie);
            return S_OK;
        }

        /// <summary>
        /// Revokes an initialize spy.
        /// </summary>
        /// <param name="uliCookie">The cookie CoRegisterInitializeSpy gave.</param>
        /// <returns>S_OK, or E_INVALIDARG for a cookie that isn't registered.</returns>
        public uint CoRevokeInitializeSpy(ulong uliCookie) {
            return initializeSpies.Remove(uliCookie) ? S_OK : E_INVALIDARG;
        }

        /// <summary>
        /// Puts the calling thread in a Windows Runtime apartment: the same apartments as COM's.
        /// </summary>
        /// <param name="initType">RO_INIT_SINGLETHREADED (0) or RO_INIT_MULTITHREADED (1).</param>
        /// <returns>As CoInitializeEx: S_OK, S_FALSE, RPC_E_CHANGED_MODE; E_INVALIDARG for another type.</returns>
        public uint RoInitialize(uint initType) {
            const uint RO_INIT_SINGLETHREADED = 0;
            const uint RO_INIT_MULTITHREADED = 1;

            if (initType is not (RO_INIT_SINGLETHREADED or RO_INIT_MULTITHREADED))
                return E_INVALIDARG;

            return CoInitializeEx(0, initType == RO_INIT_SINGLETHREADED ? COINIT_APARTMENTTHREADED : 0);
        }

        /// <summary>
        /// Undoes one RoInitialize of the calling thread, as CoUninitialize does.
        /// </summary>
        public void RoUninitialize() {
            CoUninitialize();
        }

        /// <summary>
        /// A thread has ended: it leaves its apartment.
        /// </summary>
        private void ReleaseComThread(uint threadId) {
            apartments.Remove(threadId);
            errorInfos.Remove(threadId);

            if (singleThreadedContexts.Remove(threadId, out ulong context))
                heaps.TryFree(processHeap, context);
        }

        /// <summary>
        /// The VM's next 64-bit random number: SplitMix64, seeded from the process's ID, so
        /// every run of a program gets the same numbers, and nothing comes from the host.
        /// </summary>
        private ulong NextVMRandom() {
            if (randomState == 0)
                randomState = 0x9E3779B97F4A7C15UL ^ ((ulong)processService.ProcessId << 32);

            ulong z = randomState += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
