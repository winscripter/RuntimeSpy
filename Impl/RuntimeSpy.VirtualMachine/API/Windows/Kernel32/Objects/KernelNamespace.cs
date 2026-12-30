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

namespace RuntimeSpy.VirtualMachine.API.Windows {
    /// <summary>
    /// What the VM's processes share: the namespace of named objects (events, mutexes,
    /// file mappings and the like) and of named pipes, the data in pipes, which threads own
    /// which mutexes, and the I/O operations in progress. A process's handles can refer to
    /// objects other processes created.
    /// </summary>
    internal sealed class KernelNamespace {
        /// <summary>
        /// The named objects.
        /// </summary>
        public NamedObjects Objects { get; } = new();

        /// <summary>
        /// The named pipes, by name, case-insensitively.
        /// </summary>
        public Dictionary<string, NamedPipe> Pipes { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// How many bytes all pipes hold.
        /// </summary>
        public long PipeBytes { get; set; }

        /// <summary>
        /// The I/O operations that haven't completed, of every process, in the order they started.
        /// </summary>
        public List<IoOperation> PendingIo { get; } = new();

        /// <summary>
        /// Which threads, of every process, own which mutexes.
        /// </summary>
        public MutexOwnership Mutexes { get; } = new();

        /// <summary>
        /// Starts processes for CreateProcess and finds them for OpenProcess, or null if the
        /// VM has no processes but the one.
        /// </summary>
        public IProcessLauncher? Launcher { get; set; }

        /// <summary>
        /// Lets threads whose waits can end now go on: the scheduler's Notify.
        /// </summary>
        public Action Notify { get; set; } = () => { };

        /// <summary>
        /// Called when a server started to wait for a client, for host clients that wait for it.
        /// </summary>
        public Action? PipeListening { get; set; }

        /// <summary>
        /// Completes a pipe's pending operations that can complete now, in order: a read that
        /// makes room lets a write go on, which lets a read go on, and so on. Behind an
        /// operation that must still wait, the later ones of its kind on its end wait too.
        /// </summary>
        /// <param name="pipe">The pipe.</param>
        public void ProgressPipe(PipeInstance pipe) {
            bool progressed = true;

            while (progressed) {
                progressed = false;
                HashSet<(KernelObject, IoKind)> waiting = new();

                foreach (IoOperation operation in PendingIo.ToArray()) {
                    if (operation.Completed || operation.Target is not PipeEndObject end || end.Instance != pipe || waiting.Contains((end, operation.Kind)))
                        continue;

                    // In the memory of the process that started it.
                    if (operation.Owner.TryPerformPipeIo(operation, out uint status, out uint bytes)) {
                        operation.Owner.CompleteOperation(operation, status, bytes);
                        progressed = true;
                    } else {
                        waiting.Add((end, operation.Kind));
                    }
                }
            }
        }

        /// <summary>
        /// Disconnects a pipe instance from its client: what either end hadn't read is
        /// dropped, and the client can't use its end any more.
        /// </summary>
        /// <param name="pipe">The pipe.</param>
        public void DisconnectPipe(PipeInstance pipe) {
            PipeBytes -= pipe.ToServer.Clear() + pipe.ToClient.Clear();

            if (pipe.Client is PipeEndObject client) {
                client.Detached = true;
                pipe.Client = null;
            }

            pipe.State = PipeState.Disconnected;
            pipe.ConnectCalled = false;
            CancelPendingIo(o => o.Target is PipeEndObject other && other.Instance == pipe, WindowsMethods.STATUS_PIPE_DISCONNECTED);
        }

        /// <summary>
        /// A pipe end's last handle closed: its pending operations are cancelled, what it
        /// would have read is dropped, and the other end sees the pipe broken. A server end
        /// takes its instance out of the pipe's name.
        /// </summary>
        /// <param name="end">The end.</param>
        public void ClosePipeEnd(PipeEndObject end) {
            PipeInstance pipe = end.Instance;
            CancelPendingIo(o => o.Target == end, WindowsMethods.STATUS_CANCELLED);
            PipeBytes -= end.Incoming.Clear();

            if (end.IsServer) {
                pipe.Server = null;
                pipe.State = PipeState.ServerClosed;

                if (pipe.Family is NamedPipe family) {
                    family.Instances.Remove(pipe);

                    if (family.Instances.Count == 0 && Pipes.TryGetValue(family.Name, out NamedPipe? current) && current == family)
                        Pipes.Remove(family.Name);
                }

                // Nobody will read what the client wrote.
                if (pipe.Client is null)
                    PipeBytes -= pipe.ToClient.Clear();
            } else if (!end.Detached && pipe.Client == end) {
                pipe.Client = null;

                if (pipe.State == PipeState.Connected)
                    pipe.State = PipeState.ClientClosed;
                else if (pipe.State == PipeState.ServerClosed)
                    PipeBytes -= pipe.ToServer.Clear();
            }

            ProgressPipe(pipe);
            Notify();
        }

        /// <summary>
        /// Cancels the pending operations that match, completing them with an NTSTATUS.
        /// </summary>
        /// <param name="match">Which operations.</param>
        /// <param name="status">The NTSTATUS.</param>
        public void CancelPendingIo(Predicate<IoOperation> match, uint status) {
            foreach (IoOperation operation in PendingIo.FindAll(match))
                operation.Owner.CompleteOperation(operation, status, 0);
        }
    }
}
