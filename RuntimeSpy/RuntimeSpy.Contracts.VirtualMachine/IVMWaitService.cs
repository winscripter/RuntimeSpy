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

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// How a blocked thread's wait ended.
    /// </summary>
    public enum VMWaitOutcome {
        /// <summary>
        /// What it waited for happened.
        /// </summary>
        Satisfied,

        /// <summary>
        /// Its timeout elapsed first.
        /// </summary>
        TimedOut,

        /// <summary>
        /// No thread of the process could ever run again, and this thread blocked last, so
        /// its wait is given up.
        /// </summary>
        Deadlocked,
    }

    /// <summary>
    /// Lets API implementations block the calling thread, as waits and sleeps do.
    /// </summary>
    /// <remarks>
    /// The thread blocks once the API call returns, so its state is the caller's right
    /// after the call. While it's blocked, other threads run. Blocked threads' waits are
    /// checked in the order they blocked, so the thread that has waited longest gets what
    /// it waits for first. When every thread is blocked, the VM's clock moves straight on
    /// to the earliest timeout; when none has a timeout either, the thread that blocked
    /// last gets <see cref="VMWaitOutcome.Deadlocked"/>.
    /// </remarks>
    public interface IVMWaitService {
        /// <summary>
        /// Blocks the calling thread once the API call returns.
        /// </summary>
        /// <param name="trySatisfy">
        /// Whether the wait can end now. Called whenever the scheduler looks for a thread to
        /// run, or something is released (<see cref="Notify"/>), while another thread may be
        /// running; when it returns true, it must also have done what ending the wait does
        /// (such as taking a semaphore's count), all at once.
        /// </param>
        /// <param name="timeoutMilliseconds">How long to wait at most, or null for no limit.</param>
        /// <param name="completed">
        /// Called when the thread runs again, with its state loaded: returns the API call's
        /// return value, and may set the last error or raise an exception.
        /// </param>
        /// <param name="timedOut">
        /// Called when the timeout elapses, if not null: returns true to end the wait as
        /// <see cref="VMWaitOutcome.TimedOut"/>, or false to go on waiting with no timeout,
        /// until <paramref name="trySatisfy"/> returns true. A condition variable sleep that
        /// times out still has to get its lock back, for one.
        /// </param>
        /// <param name="hostCanEnd">
        /// Whether something outside the VM can end the wait, such as the user typing in the
        /// console: then it's never a deadlock.
        /// </param>
        void Block(Func<bool> trySatisfy, ulong? timeoutMilliseconds, Func<VMWaitOutcome, ulong> completed, Func<bool>? timedOut = null, bool hostCanEnd = false);

        /// <summary>
        /// Checks blocked threads' waits now, because something they may wait for was
        /// released or signaled: the waits that can end do, and their threads are ready to
        /// run after the threads already ready. The calling thread goes on.
        /// </summary>
        void Notify();
    }
}
