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

namespace RuntimeSpy.Contracts.VirtualMachine {
    /// <summary>
    /// The process's thread pool: timers whose callbacks run on a worker thread of the VM.
    /// </summary>
    /// <remarks>
    /// Timers follow the VM's clock, so they fire at the same points of every run. Error
    /// codes are Win32 ones: ERROR_SUCCESS (0) and ERROR_NOT_ENOUGH_MEMORY (8).
    /// </remarks>
    public interface IVMThreadPool {
        /// <summary>
        /// Creates a timer, not set yet.
        /// </summary>
        /// <param name="callback">Its callback: VOID CALLBACK TimerCallback(PTP_CALLBACK_INSTANCE, PVOID, PTP_TIMER).</param>
        /// <param name="context">The callback's second argument.</param>
        /// <param name="timer">The timer (a PTP_TIMER), or 0.</param>
        /// <returns>ERROR_SUCCESS, or ERROR_NOT_ENOUGH_MEMORY if there are too many timers.</returns>
        uint TryCreateTimer(ulong callback, ulong context, out ulong timer);

        /// <summary>
        /// Sets a timer, or cancels it. Setting it again replaces what it was set to.
        /// </summary>
        /// <param name="timer">The timer.</param>
        /// <param name="dueInNanoseconds">How long until it fires, or null to cancel it.</param>
        /// <param name="periodMilliseconds">How often it fires again afterwards, or 0 for once.</param>
        /// <returns>False if it isn't a timer.</returns>
        bool SetTimer(ulong timer, ulong? dueInNanoseconds, uint periodMilliseconds);

        /// <summary>
        /// Whether a timer is set: it will fire.
        /// </summary>
        /// <param name="timer">The timer.</param>
        /// <returns>Whether it's set; false if it isn't a timer.</returns>
        bool IsTimerSet(ulong timer);

        /// <summary>
        /// Blocks the calling thread, once the API call returns, until a timer's callback
        /// isn't running, if it is.
        /// </summary>
        /// <param name="timer">The timer.</param>
        /// <param name="cancelPending">Whether to cancel the timer first, so that it doesn't fire again.</param>
        /// <returns>False if it isn't a timer.</returns>
        bool WaitForTimerCallbacks(ulong timer, bool cancelPending);

        /// <summary>
        /// Cancels a timer and frees it, once its callback isn't running any more.
        /// </summary>
        /// <param name="timer">The timer.</param>
        /// <returns>False if it isn't a timer.</returns>
        bool CloseTimer(ulong timer);
    }
}
