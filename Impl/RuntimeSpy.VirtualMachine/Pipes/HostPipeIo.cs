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

using RuntimeSpy.VirtualMachine.API.Windows;

namespace RuntimeSpy.VirtualMachine {
    /// <summary>
    /// A read, write or connect the host started on its end of a pipe, on the host's memory.
    /// </summary>
    internal sealed class HostPipeOperation : IoOperation {
        /// <summary>
        /// Creates an operation that hasn't started.
        /// </summary>
        /// <param name="io">Who performs it.</param>
        /// <param name="end">The host's end.</param>
        /// <param name="kind">What it does.</param>
        /// <param name="buffer">Where a read's data goes.</param>
        /// <param name="data">What a write writes.</param>
        public HostPipeOperation(HostPipeIo io, PipeEndObject end, IoKind kind, Memory<byte> buffer, ReadOnlyMemory<byte> data)
            : base(io, end, kind, threadId: 0, buffer: 0, (uint)(kind == IoKind.Write ? data.Length : buffer.Length)) {
            Destination = buffer;
            Data = data;
        }

        public Memory<byte> Destination { get; }

        public ReadOnlyMemory<byte> Data { get; }

        /// <summary>
        /// Completes when the operation does; <see cref="IoOperation.Status"/> says how. Its
        /// continuations must not run inside the VM.
        /// </summary>
        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>
    /// Performs the host's operations on pipes, by the same rules as WindowsMethods does
    /// programs' (see NamedPipeApis.cs), but on the host's memory.
    /// </summary>
    internal sealed class HostPipeIo : IIoOwner {
        private readonly VMKernel kernel;

        /// <summary>
        /// Creates it for a VM.
        /// </summary>
        /// <param name="kernel">The VM.</param>
        public HostPipeIo(VMKernel kernel) {
            this.kernel = kernel;
        }

        /// <summary>
        /// Starts an operation: it completes at once if it can, or once the other end lets it.
        /// Called with the VM's lock held.
        /// </summary>
        /// <param name="operation">The operation.</param>
        public void Start(HostPipeOperation operation) {
            KernelNamespace names = kernel.Namespace;

            // Behind operations of its kind already waiting, so data stays in order.
            bool queued = names.PendingIo.Exists(o => o.Target == operation.Target && o.Kind == operation.Kind);

            if (!queued && TryPerformPipeIo(operation, out uint status, out uint bytes)) {
                CompleteOperation(operation, status, bytes);

                // The other end's operations may go on now.
                names.ProgressPipe(((PipeEndObject)operation.Target).Instance);
                return;
            }

            names.PendingIo.Add(operation);
        }

        /// <summary>
        /// Cancels an operation unless it has completed. Called with the VM's lock held.
        /// </summary>
        /// <param name="operation">The operation.</param>
        public void Cancel(HostPipeOperation operation) {
            if (!operation.Completed)
                CompleteOperation(operation, WindowsMethods.STATUS_CANCELLED, 0);
        }

        /// <inheritdoc/>
        public bool TryPerformPipeIo(IoOperation operation, out uint status, out uint bytes) {
            HostPipeOperation host = (HostPipeOperation)operation;
            PipeEndObject end = (PipeEndObject)operation.Target;
            PipeInstance pipe = end.Instance;
            KernelNamespace names = kernel.Namespace;
            status = WindowsMethods.STATUS_SUCCESS;
            bytes = 0;

            if (end.Detached) {
                status = WindowsMethods.STATUS_PIPE_DISCONNECTED;
                return true;
            }

            switch (operation.Kind) {
                case IoKind.Connect:
                    status = pipe.State switch {
                        PipeState.Connected => WindowsMethods.STATUS_SUCCESS,

                        // It came and went; what it wrote can still be read.
                        PipeState.ClientClosed => WindowsMethods.STATUS_SUCCESS,
                        PipeState.Disconnected => WindowsMethods.STATUS_PIPE_DISCONNECTED,
                        _ => WindowsMethods.STATUS_PENDING,
                    };

                    return status != WindowsMethods.STATUS_PENDING;

                case IoKind.Read: {
                    PipeBuffer incoming = end.Incoming;

                    if (incoming.HasData) {
                        long before = incoming.Count;
                        bool more = false;
                        int read = end.MessageRead ? incoming.ReadMessage(host.Destination.Span, out more) : incoming.Read(host.Destination.Span);
                        names.PipeBytes -= before - incoming.Count;

                        // Reading bytes, empty messages are nothing: a read that found only
                        // those goes on waiting, since 0 bytes means the end.
                        if (read > 0 || end.MessageRead || operation.Length == 0) {
                            bytes = (uint)read;
                            status = more ? WindowsMethods.STATUS_BUFFER_OVERFLOW : WindowsMethods.STATUS_SUCCESS;
                            return true;
                        }
                    }

                    status = WindowsMethods.GetReadState(end);
                    return status != WindowsMethods.STATUS_PENDING;
                }

                default: {
                    status = WindowsMethods.GetWriteState(end);

                    if (status != WindowsMethods.STATUS_PENDING)
                        return true;

                    PipeBuffer outgoing = end.Outgoing;
                    uint length = operation.Length;
                    status = WindowsMethods.STATUS_SUCCESS;

                    // Only a message pipe has something to carry then.
                    if (length == 0) {
                        if (pipe.MessageType)
                            outgoing.Write(Array.Empty<byte>());

                        return true;
                    }

                    bool fits = outgoing.Count == 0 || outgoing.Count + length <= outgoing.Capacity;
                    bool budget = names.PipeBytes == 0 || names.PipeBytes + length <= WindowsMethods.MaxPipeBytes;

                    if (!fits || !budget)
                        return false;

                    outgoing.Write(host.Data.ToArray());
                    names.PipeBytes += length;
                    bytes = length;
                    return true;
                }
            }
        }

        /// <inheritdoc/>
        public void CompleteOperation(IoOperation operation, uint status, uint bytes) {
            operation.Completed = true;
            operation.Status = status;
            operation.Bytes = bytes;
            kernel.Namespace.PendingIo.Remove(operation);
            ((HostPipeOperation)operation).Done.TrySetResult();
        }
    }
}
