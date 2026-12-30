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
    /// The host's end of a pipe whose other end is a program in the VM (see <see cref="VMPipes"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only asynchronous reads and writes work. In the browser the VM and the host share one
    /// thread, so blocking it until the program answers would wait forever.
    /// </para>
    /// <para>
    /// A read returns 0 once the program closed its end and everything it wrote was read. A
    /// write waits while the pipe's buffer is full, and fails with an <see cref="IOException"/>
    /// when the program has closed its end.
    /// </para>
    /// </remarks>
    public sealed class VMPipeStream : Stream {
        private readonly VMKernel kernel;
        private readonly HostPipeIo io;
        private readonly VMPipes pipes;
        private readonly PipeEndObject end;
        private readonly FileAccess access;
        private bool disposed;

        /// <summary>
        /// Creates the stream on an end of a pipe, which belongs to it from then on.
        /// </summary>
        /// <param name="kernel">The VM.</param>
        /// <param name="io">Performs its operations.</param>
        /// <param name="pipes">The VM's pipes.</param>
        /// <param name="end">The host's end.</param>
        /// <param name="name">The pipe's name.</param>
        /// <param name="access">What the end is for.</param>
        internal VMPipeStream(VMKernel kernel, HostPipeIo io, VMPipes pipes, PipeEndObject end, string name, FileAccess access) {
            this.kernel = kernel;
            this.io = io;
            this.pipes = pipes;
            this.end = end;
            this.access = access;
            Name = name;
        }

        /// <summary>
        /// The pipe's name, without <c>\\.\pipe\</c>.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Whether this is the server's end.
        /// </summary>
        public bool IsServer => end.IsServer;

        /// <summary>
        /// Whether a program holds the other end.
        /// </summary>
        public bool IsConnected {
            get {
                lock (kernel.SyncRoot)
                    return !disposed && !end.Detached && end.Instance.State == PipeState.Connected;
            }
        }

        /// <summary>
        /// Whether a read returns at most one message, rather than bytes of several. It starts
        /// as whether the pipe carries messages.
        /// </summary>
        /// <exception cref="InvalidOperationException">Setting it to true, but the pipe carries bytes.</exception>
        public bool ReadMessages {
            get => end.MessageRead;
            set {
                if (value && !end.Instance.MessageType)
                    throw new InvalidOperationException("The pipe carries bytes, not messages.");

                end.MessageRead = value;
            }
        }

        /// <summary>
        /// Whether the last read reached the end of its message. If not, the next one goes on
        /// with the rest.
        /// </summary>
        public bool IsMessageComplete { get; private set; } = true;

        public override bool CanRead => !disposed && (access & FileAccess.Read) != 0;

        public override bool CanWrite => !disposed && (access & FileAccess.Write) != 0;

        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override long Position {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>
        /// Waits until a program connects to the server's end. After
        /// <see cref="Disconnect"/>, this is what lets the next one connect.
        /// </summary>
        /// <param name="cancellationToken">Gives up waiting.</param>
        /// <exception cref="InvalidOperationException">This is a client's end.</exception>
        /// <exception cref="OperationCanceledException">The token was cancelled first.</exception>
        /// <exception cref="ObjectDisposedException">The stream is or was closed.</exception>
        public async Task WaitForConnectionAsync(CancellationToken cancellationToken = default) {
            if (!end.IsServer)
                throw new InvalidOperationException("Only a pipe's server waits for connections.");

            HostPipeOperation operation = new(io, end, IoKind.Connect, default, default);

            await PerformAsync(operation, () => {
                PipeInstance pipe = end.Instance;

                if (pipe.State == PipeState.Disconnected)
                    pipe.State = PipeState.Listening;

                pipe.ConnectCalled = true;
                io.Start(operation);
                pipes.ConnectWaitingClients();

                // Programs in WaitNamedPipe can go on.
                kernel.Namespace.Notify();
            }, cancellationToken);

            if (operation.Status != WindowsMethods.STATUS_SUCCESS)
                throw Broken();
        }

        /// <summary>
        /// Disconnects the program from the server's end, dropping what either hasn't read
        /// yet. <see cref="WaitForConnectionAsync"/> then waits for the next one.
        /// </summary>
        /// <exception cref="InvalidOperationException">This is a client's end.</exception>
        /// <exception cref="ObjectDisposedException">The stream was closed.</exception>
        public void Disconnect() {
            if (!end.IsServer)
                throw new InvalidOperationException("Only a pipe's server can disconnect its client.");

            lock (kernel.SyncRoot) {
                ObjectDisposedException.ThrowIf(disposed, this);
                kernel.Namespace.DisconnectPipe(end.Instance);
            }

            kernel.NotifyHostActivity();
        }

        /// <inheritdoc/>
        /// <exception cref="NotSupportedException">The end isn't for reading.</exception>
        /// <exception cref="OperationCanceledException">The token was cancelled first; nothing was read.</exception>
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) {
            if ((access & FileAccess.Read) == 0)
                throw new NotSupportedException("The pipe wasn't opened for reading.");

            HostPipeOperation operation = new(io, end, IoKind.Read, buffer, default);
            await PerformAsync(operation, () => io.Start(operation), cancellationToken);

            switch (operation.Status) {
                case WindowsMethods.STATUS_SUCCESS:
                case WindowsMethods.STATUS_BUFFER_OVERFLOW:
                    IsMessageComplete = operation.Status == WindowsMethods.STATUS_SUCCESS;
                    return (int)operation.Bytes;
                case WindowsMethods.STATUS_PIPE_LISTENING:
                    throw new InvalidOperationException("No program has connected to the pipe yet.");
                default:
                    // The program closed or disconnected its end.
                    IsMessageComplete = true;
                    return 0;
            }
        }

        /// <inheritdoc/>
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) {
            ValidateBufferArguments(buffer, offset, count);
            return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        /// <summary>
        /// Writes to the pipe; on one that carries messages, all of it is one message.
        /// </summary>
        /// <param name="buffer">What to write.</param>
        /// <param name="cancellationToken">Gives up waiting for room in the pipe.</param>
        /// <exception cref="NotSupportedException">The end isn't for writing.</exception>
        /// <exception cref="IOException">The program has closed its end.</exception>
        /// <exception cref="InvalidOperationException">No program has connected yet.</exception>
        /// <exception cref="OperationCanceledException">The token was cancelled first; nothing was written.</exception>
        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) {
            if ((access & FileAccess.Write) == 0)
                throw new NotSupportedException("The pipe wasn't opened for writing.");

            HostPipeOperation operation = new(io, end, IoKind.Write, default, buffer);
            await PerformAsync(operation, () => io.Start(operation), cancellationToken);

            if (operation.Status == WindowsMethods.STATUS_PIPE_LISTENING)
                throw new InvalidOperationException("No program has connected to the pipe yet.");

            if (operation.Status != WindowsMethods.STATUS_SUCCESS)
                throw Broken();
        }

        /// <inheritdoc/>
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) {
            ValidateBufferArguments(buffer, offset, count);
            return WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        /// <summary>
        /// Does nothing: what's written is in the pipe at once.
        /// </summary>
        public override void Flush() {
        }

        /// <inheritdoc cref="Flush"/>
        /// <param name="cancellationToken">Ignored.</param>
        /// <returns>A completed task.</returns>
        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        /// <exception cref="NotSupportedException">Always: use <see cref="ReadAsync(Memory{byte}, CancellationToken)"/>.</exception>
        public override int Read(byte[] buffer, int offset, int count) => throw OnlyAsync();

        /// <exception cref="NotSupportedException">Always: use <see cref="WriteAsync(ReadOnlyMemory{byte}, CancellationToken)"/>.</exception>
        public override void Write(byte[] buffer, int offset, int count) => throw OnlyAsync();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        /// <summary>
        /// Closes the host's end. The program can still read what was written, then finds the
        /// pipe broken. Reads and writes in progress fail.
        /// </summary>
        protected override void Dispose(bool disposing) {
            if (disposing) {
                lock (kernel.SyncRoot) {
                    if (!disposed) {
                        disposed = true;
                        end.Release();
                    }
                }

                kernel.NotifyHostActivity();
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// Starts an operation and waits until it completes.
        /// </summary>
        /// <exception cref="ObjectDisposedException">The stream is or was closed.</exception>
        /// <exception cref="OperationCanceledException">The token was cancelled first.</exception>
        private async Task PerformAsync(HostPipeOperation operation, Action start, CancellationToken cancellationToken) {
            cancellationToken.ThrowIfCancellationRequested();

            lock (kernel.SyncRoot) {
                ObjectDisposedException.ThrowIf(disposed, this);
                start();
            }

            kernel.NotifyHostActivity();

            using (cancellationToken.Register(() => {
                lock (kernel.SyncRoot)
                    io.Cancel(operation);
            }))
                await operation.Done.Task;

            if (operation.Status == WindowsMethods.STATUS_CANCELLED) {
                cancellationToken.ThrowIfCancellationRequested();
                throw new ObjectDisposedException(nameof(VMPipeStream));
            }
        }

        private IOException Broken() => new($"The program in the VM closed its end of the pipe '{Name}'.");

        private static NotSupportedException OnlyAsync() {
            return new NotSupportedException("The VM can't run while the host blocks: use the asynchronous methods.");
        }
    }
}
