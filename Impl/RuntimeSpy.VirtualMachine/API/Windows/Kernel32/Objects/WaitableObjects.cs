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
    /// A kernel object a thread can wait on: it's either signaled or not.
    /// </summary>
    internal abstract class WaitableObject : KernelObject {
        /// <summary>
        /// Whether a wait on it would be satisfied right now.
        /// </summary>
        public abstract bool IsSignaled { get; }

        /// <summary>
        /// Called when a wait is satisfied by this object, which must be signaled: an
        /// auto-reset event resets, a semaphore's count drops by one.
        /// </summary>
        public virtual void OnWaitSatisfied() {
        }

        /// <summary>
        /// Whether a wait by a thread would be satisfied right now. Only a mutex depends
        /// on the thread: its owner can take it again.
        /// </summary>
        /// <param name="threadId">The waiting thread's ID.</param>
        /// <returns>Whether it's signaled for that thread.</returns>
        public virtual bool IsSignaledFor(uint threadId) => IsSignaled;

        /// <summary>
        /// Called when a thread's wait is satisfied by this object, which must be signaled
        /// for it.
        /// </summary>
        /// <param name="threadId">The waiting thread's ID.</param>
        /// <returns>Whether it was an abandoned mutex: the wait returns WAIT_ABANDONED.</returns>
        public virtual bool OnWaitSatisfiedBy(uint threadId) {
            OnWaitSatisfied();
            return false;
        }

        /// <summary>
        /// Maps an access mask asked for this kind of object (OpenEvent, DuplicateHandle)
        /// to what a handle allows.
        /// </summary>
        /// <param name="desiredAccess">The access mask.</param>
        /// <returns>The handle's access.</returns>
        public static HandleAccess MapAccess(uint desiredAccess) {
            const uint Synchronize = 0x00100000;
            const uint ModifyState = 0x0002;       // EVENT_MODIFY_STATE, SEMAPHORE_MODIFY_STATE
            const uint MaximumAllowed = 0x02000000;
            const uint GenericAll = 0x10000000;
            const uint GenericExecute = 0x20000000;
            const uint GenericWrite = 0x40000000;

            HandleAccess access = HandleAccess.None;

            if ((desiredAccess & (Synchronize | GenericExecute | GenericAll | MaximumAllowed)) != 0)
                access |= HandleAccess.Synchronize;

            if ((desiredAccess & (ModifyState | GenericWrite | GenericAll | MaximumAllowed)) != 0)
                access |= HandleAccess.ModifyState;

            return access;
        }
    }

    /// <summary>
    /// An event: signaled until reset (manual-reset), or until one wait is satisfied
    /// (auto-reset).
    /// </summary>
    internal sealed class EventObject : WaitableObject {
        public EventObject(bool manualReset, bool signaled) {
            ManualReset = manualReset;
            Signaled = signaled;
        }

        public bool ManualReset { get; }

        public bool Signaled { get; set; }

        public override bool IsSignaled => Signaled;

        public override void OnWaitSatisfied() {
            if (!ManualReset)
                Signaled = false;
        }
    }

    /// <summary>
    /// A semaphore: signaled while its count is above zero; each satisfied wait takes one.
    /// </summary>
    internal sealed class SemaphoreObject : WaitableObject {
        public SemaphoreObject(int count, int maximum) {
            Count = count;
            Maximum = maximum;
        }

        public int Count { get; set; }

        public int Maximum { get; }

        public override bool IsSignaled => Count > 0;

        public override void OnWaitSatisfied() => Count--;
    }

    /// <summary>
    /// A mutex: signaled while no thread owns it. Waiting on it takes it; its owner can
    /// take it again (recursively), and must release it as many times. If the owner exits
    /// with it, it's abandoned: the next wait to take it returns WAIT_ABANDONED.
    /// </summary>
    internal sealed class MutexObject : WaitableObject {
        private readonly MutexOwnership ownership;

        /// <summary>
        /// Creates a mutex.
        /// </summary>
        /// <param name="ownership">Which threads own which mutexes, for abandoning them.</param>
        /// <param name="initialOwner">The thread that owns it at first, or 0.</param>
        public MutexObject(MutexOwnership ownership, uint initialOwner) {
            this.ownership = ownership;

            if (initialOwner != 0)
                Take(initialOwner);
        }

        /// <summary>
        /// The owning thread's ID, or 0.
        /// </summary>
        public uint Owner { get; private set; }

        /// <summary>
        /// How many times the owner has taken it.
        /// </summary>
        public int Recursion { get; private set; }

        /// <summary>
        /// Whether its owner exited with it, and no wait has taken it since.
        /// </summary>
        public bool Abandoned { get; private set; }

        public override bool IsSignaled => Owner == 0;

        // A count that can't go up any more makes the owner wait for itself, which is
        // a deadlock, rather than wrapping around.
        public override bool IsSignaledFor(uint threadId) => Owner == 0 || (Owner == threadId && Recursion < int.MaxValue);

        public override bool OnWaitSatisfiedBy(uint threadId) {
            bool abandoned = Abandoned;
            Abandoned = false;
            Take(threadId);
            return abandoned;
        }

        /// <summary>
        /// Releases it once; the owner's last release makes it signaled.
        /// </summary>
        /// <param name="threadId">The releasing thread's ID.</param>
        /// <returns>False if that thread doesn't own it.</returns>
        public bool TryRelease(uint threadId) {
            if (Owner == 0 || Owner != threadId)
                return false;

            if (--Recursion == 0) {
                ownership.Remove(Owner, this);
                Owner = 0;
            }

            return true;
        }

        /// <summary>
        /// Its owner exited: it's free, and abandoned.
        /// </summary>
        public void Abandon() {
            Owner = 0;
            Recursion = 0;
            Abandoned = true;
        }

        protected override void OnClose() {
            if (Owner != 0)
                ownership.Remove(Owner, this);
        }

        private void Take(uint threadId) {
            if (Owner == 0) {
                Owner = threadId;
                ownership.Add(threadId, this);
            }

            Recursion++;
        }
    }

    /// <summary>
    /// Which threads own which mutexes, so that a thread's mutexes are abandoned when it
    /// exits. A mutex is in it only while it's owned and open, so it holds no more
    /// mutexes than there are handles.
    /// </summary>
    internal sealed class MutexOwnership {
        private readonly Dictionary<uint, HashSet<MutexObject>> owned = new();

        public void Add(uint threadId, MutexObject mutex) {
            if (!owned.TryGetValue(threadId, out HashSet<MutexObject>? mutexes)) {
                mutexes = new HashSet<MutexObject>();
                owned.Add(threadId, mutexes);
            }

            mutexes.Add(mutex);
        }

        public void Remove(uint threadId, MutexObject mutex) {
            if (owned.TryGetValue(threadId, out HashSet<MutexObject>? mutexes) && mutexes.Remove(mutex) && mutexes.Count == 0)
                owned.Remove(threadId);
        }

        /// <summary>
        /// Abandons every mutex an exited thread owned.
        /// </summary>
        /// <param name="threadId">The thread's ID.</param>
        /// <returns>Whether it owned any.</returns>
        public bool AbandonAll(uint threadId) {
            if (!owned.Remove(threadId, out HashSet<MutexObject>? mutexes))
                return false;

            foreach (MutexObject mutex in mutexes)
                mutex.Abandon();

            return true;
        }
    }

    /// <summary>
    /// A thread of the process, with the settings the thread APIs keep for it. It's
    /// signaled once the thread exits.
    /// </summary>
    /// <remarks>
    /// The thread itself holds a reference while it runs, so the object outlives the
    /// thread only as long as handles to it are open, for its exit code.
    /// </remarks>
    internal sealed class ThreadObject : WaitableObject {
        public ThreadObject(uint id) {
            Id = id;
        }

        public uint Id { get; }

        public override bool IsSignaled => Exited;

        /// <summary>
        /// Whether the thread has exited.
        /// </summary>
        public bool Exited { get; set; }

        /// <summary>
        /// The thread's exit code, once it has exited.
        /// </summary>
        public uint ExitCode { get; set; }

        /// <summary>
        /// The cycles the thread spent running, once it has exited.
        /// </summary>
        public ulong Cycles { get; set; }

        /// <summary>
        /// The thread's error mode: SEM_* flags, from SetThreadErrorMode.
        /// </summary>
        public uint ErrorMode { get; set; }

        /// <summary>
        /// The thread's priority. With one processor, it changes nothing about scheduling yet.
        /// </summary>
        public int Priority { get; set; }

        /// <summary>
        /// Whether the thread is in background processing mode.
        /// </summary>
        public bool BackgroundMode { get; set; }
    }

    /// <summary>
    /// The namespace of named kernel objects (events, semaphores, file mappings). Names are
    /// case-sensitive, as on Windows. A name without a namespace prefix is in
    /// <c>Local\</c>; <c>Global\</c> is a separate namespace.
    /// </summary>
    /// <remarks>
    /// The namespace holds no reference: an object leaves it when its last handle closes.
    /// So it can't hold more objects than the handle table has handles.
    /// </remarks>
    internal sealed class NamedObjects {
        /// <summary>
        /// Longest name accepted, in characters: MAX_PATH, as on Windows.
        /// </summary>
        public const int MaxNameLength = 260;

        // Win32 error codes (winerror.h).
        public const uint ERROR_SUCCESS = 0;
        public const uint ERROR_PATH_NOT_FOUND = 3;
        public const uint ERROR_FILENAME_EXCED_RANGE = 206;

        private const string LocalPrefix = @"Local\";
        private const string GlobalPrefix = @"Global\";

        private readonly Dictionary<string, KernelObject> objects = new(StringComparer.Ordinal);

        /// <summary>
        /// Turns an object name as a program passes it into its full name.
        /// </summary>
        /// <param name="name">The name, such as <c>Ready</c> or <c>Global\Ready</c>.</param>
        /// <param name="fullName">The full name, such as <c>Local\Ready</c>.</param>
        /// <returns>
        /// ERROR_SUCCESS; ERROR_FILENAME_EXCED_RANGE for a name longer than MAX_PATH;
        /// ERROR_PATH_NOT_FOUND for a backslash outside the namespace prefix, since that
        /// names an object directory that doesn't exist.
        /// </returns>
        public static uint TryNormalize(string name, out string fullName) {
            fullName = string.Empty;

            if (name.Length > MaxNameLength)
                return ERROR_FILENAME_EXCED_RANGE;

            string prefix = LocalPrefix;
            string rest = name;

            if (name.StartsWith(LocalPrefix, StringComparison.Ordinal)) {
                rest = name.Substring(LocalPrefix.Length);
            } else if (name.StartsWith(GlobalPrefix, StringComparison.Ordinal)) {
                prefix = GlobalPrefix;
                rest = name.Substring(GlobalPrefix.Length);
            }

            if (rest.Contains('\\'))
                return ERROR_PATH_NOT_FOUND;

            fullName = prefix + rest;
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Finds a named object.
        /// </summary>
        /// <param name="fullName">Its full name, from <see cref="TryNormalize"/>.</param>
        /// <param name="obj">The object, or null.</param>
        /// <returns>Whether an object has that name.</returns>
        public bool TryGet(string fullName, [NotNullWhen(true)] out KernelObject? obj) {
            return objects.TryGetValue(fullName, out obj);
        }

        /// <summary>
        /// Gives an object a name. The name must be free.
        /// </summary>
        /// <param name="fullName">The full name, from <see cref="TryNormalize"/>.</param>
        /// <param name="obj">The object, which must not have a name yet.</param>
        public void Add(string fullName, KernelObject obj) {
            objects.Add(fullName, obj);
            obj.Directory = this;
            obj.Name = fullName;
        }

        /// <summary>
        /// Removes an object's name, if the name still refers to it.
        /// </summary>
        /// <param name="fullName">The full name.</param>
        /// <param name="obj">The object.</param>
        public void Remove(string fullName, KernelObject obj) {
            if (objects.TryGetValue(fullName, out KernelObject? current) && current == obj)
                objects.Remove(fullName);
        }
    }
}
