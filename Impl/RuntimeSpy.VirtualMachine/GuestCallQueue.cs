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

using RuntimeSpy.VirtualMachine.X86;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// A call into guest code that the VM makes, such as a DllMain.
    /// </summary>
    internal sealed class GuestCall {
        /// <summary>
        /// Describes a call.
        /// </summary>
        /// <param name="function">The guest function.</param>
        /// <param name="arguments">Its arguments, at most four.</param>
        /// <param name="mustSucceed">Whether a zero return value (FALSE) fails the whole batch.</param>
        /// <param name="returned">Called with the function's return value (RAX), or null.</param>
        /// <param name="stopsOnNonzero">Whether a nonzero return value (in EAX) ends the batch, skipping the calls after it, as the C runtime's _initterm_e does.</param>
        public GuestCall(ulong function, ulong[] arguments, bool mustSucceed, Action<ulong>? returned = null, bool stopsOnNonzero = false) {
            Function = function;
            Arguments = arguments;
            MustSucceed = mustSucceed;
            Returned = returned;
            StopsOnNonzero = stopsOnNonzero;
        }

        public ulong Function { get; }
        public ulong[] Arguments { get; }
        public bool MustSucceed { get; }

        /// <summary>
        /// Whether a nonzero return value (in EAX) ends the batch, skipping the calls after it.
        /// </summary>
        public bool StopsOnNonzero { get; }

        /// <summary>
        /// Called with the function's return value, before the program's state is restored.
        /// </summary>
        public Action<ulong>? Returned { get; }
    }

    /// <summary>
    /// Makes calls into guest code on the VM's behalf, one after another, then resumes
    /// the program exactly where it was, as the loader does when it runs DllMains.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Like the exception dispatcher, this never runs guest code inside managed code:
    /// each call returns to the guest-call-return thunk, and the next step happens when
    /// the CPU reaches it. Calls use the stack below the program's stack pointer, and
    /// follow stdcall on 32-bit and the Microsoft x64 convention on 64-bit.
    /// </para>
    /// <para>
    /// A guest call can start a batch of its own (a DllMain calling LoadLibrary): batches
    /// nest, and each resumes its caller when done.
    /// </para>
    /// </remarks>
    internal sealed class GuestCallQueue {
        public const int MaxNestingDepth = 32;

        private sealed class Batch {
            public Batch(Queue<GuestCall> calls, Action<bool> completed) {
                Calls = calls;
                Completed = completed;
            }

            public Queue<GuestCall> Calls { get; }

            /// <summary>
            /// Runs once the program's state has been restored, with whether every call succeeded.
            /// </summary>
            public Action<bool> Completed { get; }

            public GuestCall? Running { get; set; }

            public Registers SavedRegisters { get; set; }
            public RFlags SavedFlags { get; set; }
            public ulong SavedRip { get; set; }

            /// <summary>
            /// Where the stack starts for each call; below the program's stack pointer.
            /// </summary>
            public ulong CallFrame { get; set; }
        }

        private readonly Cpu cpu;
        private readonly GuestMemory memory;
        private readonly int pointerSize;
        private readonly ulong returnThunk;
        private readonly Action<uint> fail;
        private readonly Func<uint> currentThread;

        // Each thread's batches in progress, innermost on top.
        private readonly Dictionary<uint, Stack<Batch>> batchesByThread = new();

        /// <summary>
        /// Creates the queue.
        /// </summary>
        /// <param name="cpu">The CPU running the program.</param>
        /// <param name="memory">The program's memory.</param>
        /// <param name="bitness">The program's bitness: 32 or 64.</param>
        /// <param name="returnThunk">The thunk guest calls return to.</param>
        /// <param name="fail">Ends the process with a status, when a call can't even be made.</param>
        /// <param name="currentThread">The running thread's ID: each thread makes its own calls.</param>
        public GuestCallQueue(Cpu cpu, GuestMemory memory, int bitness, ulong returnThunk, Action<uint> fail, Func<uint> currentThread) {
            this.cpu = cpu;
            this.memory = memory;
            pointerSize = bitness / 8;
            this.returnThunk = returnThunk;
            this.fail = fail;
            this.currentThread = currentThread;
        }

        /// <summary>
        /// Forgets an exited thread's batches in progress: they never complete.
        /// </summary>
        /// <param name="threadId">The thread's ID.</param>
        public void ReleaseThread(uint threadId) {
            batchesByThread.Remove(threadId);
        }

        /// <summary>
        /// The running thread's batches in progress.
        /// </summary>
        private Stack<Batch> Batches {
            get {
                uint thread = currentThread();

                if (!batchesByThread.TryGetValue(thread, out Stack<Batch>? batches)) {
                    batches = new Stack<Batch>();
                    batchesByThread.Add(thread, batches);
                }

                return batches;
            }
        }

        /// <summary>
        /// Starts a batch of calls from the program's current state, which is restored
        /// once they're done; then <paramref name="completed"/> runs. With no calls,
        /// <paramref name="completed"/> runs right away.
        /// </summary>
        /// <param name="calls">The calls, in order.</param>
        /// <param name="completed">Runs after the state is restored, with whether every call that must succeed did.</param>
        public void Start(IReadOnlyList<GuestCall> calls, Action<bool> completed) {
            if (calls.Count == 0) {
                completed(true);
                return;
            }

            if (Batches.Count >= MaxNestingDepth) {
                completed(false);
                return;
            }

            ulong sp = pointerSize == 4 ? cpu.Regs.Esp : cpu.Regs.Rsp;

            Batch batch = new(new Queue<GuestCall>(calls), completed) {
                SavedRegisters = cpu.Regs,
                SavedFlags = cpu.Flags,
                SavedRip = cpu.Rip,

                // Leave a little room below the program's stack pointer, 16-byte aligned.
                CallFrame = (sp - 64) & ~0xFUL,
            };

            Batches.Push(batch);
            CallNext(batch);
        }

        /// <summary>
        /// Continues once a guest call has returned to the guest-call-return thunk.
        /// </summary>
        public void OnReturned() {
            if (Batches.Count == 0) {
                // The program reached the thunk without a call having been made.
                fail(0xC0000005);
                return;
            }

            Batch batch = Batches.Peek();
            batch.Running?.Returned?.Invoke(cpu.Regs.Rax);
            bool succeeded = (uint)cpu.Regs.Rax != 0;

            if (batch.Running is { MustSucceed: true } && !succeeded) {
                Finish(batch, false);
                return;
            }

            if (batch.Running is { StopsOnNonzero: true } && succeeded) {
                Finish(batch, false);
                return;
            }

            CallNext(batch);
        }

        private void CallNext(Batch batch) {
            if (batch.Calls.Count == 0) {
                Finish(batch, true);
                return;
            }

            GuestCall call = batch.Calls.Dequeue();
            batch.Running = call;

            ulong sp = batch.CallFrame;
            bool written = true;

            if (pointerSize == 4) {
                sp -= (ulong)(4 * call.Arguments.Length);

                for (int i = 0; i < call.Arguments.Length; i++)
                    written &= memory.TryWriteUInt32(sp + (ulong)(4 * i), (uint)call.Arguments[i]);

                sp -= 4;
                written &= memory.TryWriteUInt32(sp, (uint)returnThunk);
            } else {
                // Registers in argument order: RCX, RDX, R8, R9; then 32 bytes of shadow space.
                ReadOnlySpan<int> registers = stackalloc int[] { 1, 2, 8, 9 };

                for (int i = 0; i < call.Arguments.Length; i++)
                    cpu.Regs[registers[i]] = call.Arguments[i];

                sp -= 32 + 8;
                written &= memory.TryWritePointer(sp, returnThunk, 8);
            }

            if (!written) {
                // The stack is unusable: like a fault in the loader, the process can't go on.
                Batches.Clear();
                fail(0xC0000005);
                return;
            }

            cpu.Regs.Rsp = sp;
            cpu.Flags.DF = false;
            cpu.Rip = call.Function;
        }

        private void Finish(Batch batch, bool succeeded) {
            Batches.Pop();

            cpu.Regs = batch.SavedRegisters;
            cpu.Flags = batch.SavedFlags;
            cpu.Rip = batch.SavedRip;

            batch.Completed(succeeded);
        }
    }
}
