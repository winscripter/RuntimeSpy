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

using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    /// <summary>
    /// Where a pipe instance is in its life.
    /// </summary>
    internal enum PipeState {
        /// <summary>
        /// Waiting for a client: a new instance, or one ConnectNamedPipe was called on.
        /// </summary>
        Listening,

        /// <summary>
        /// A client is connected.
        /// </summary>
        Connected,

        /// <summary>
        /// The client closed its end; the server must call DisconnectNamedPipe before the
        /// instance can listen again.
        /// </summary>
        ClientClosed,

        /// <summary>
        /// The server called DisconnectNamedPipe; ConnectNamedPipe makes it listen again.
        /// </summary>
        Disconnected,

        /// <summary>
        /// The server closed its end: the instance is gone, though the client can still
        /// read what's left.
        /// </summary>
        ServerClosed,
    }

    /// <summary>
    /// One direction of a pipe: the data written and not read yet, as the chunks it was
    /// written in. On a message pipe, each chunk is a message.
    /// </summary>
    internal sealed class PipeBuffer {
        private readonly Queue<byte[]> chunks = new();

        /// <summary>
        /// How much of the first chunk was already read.
        /// </summary>
        private int headOffset;

        public PipeBuffer(int capacity) {
            Capacity = capacity;
        }

        /// <summary>
        /// How many bytes it holds before writes wait. A write that's larger still goes in
        /// once the buffer is empty.
        /// </summary>
        public int Capacity { get; }

        /// <summary>
        /// How many bytes it holds.
        /// </summary>
        public long Count { get; private set; }

        /// <summary>
        /// Whether it holds anything to read, an empty message included.
        /// </summary>
        public bool HasData => chunks.Count > 0;

        /// <summary>
        /// How many bytes of the first message are left to read.
        /// </summary>
        public int FirstMessageLeft => chunks.Count == 0 ? 0 : chunks.Peek().Length - headOffset;

        public void Write(byte[] chunk) {
            chunks.Enqueue(chunk);
            Count += chunk.Length;
        }

        /// <summary>
        /// Reads bytes, across chunks, into guest memory.
        /// </summary>
        /// <param name="destination">Where they go.</param>
        /// <param name="peek">Whether to leave them in the buffer.</param>
        /// <returns>How many bytes were read.</returns>
        public int Read(GuestRange destination, bool peek = false) {
            int total = 0;
            int offset = headOffset;
            int skipped = 0;

            foreach (Span<byte> part in destination) {
                int filled = 0;

                while (filled < part.Length && skipped < chunks.Count) {
                    byte[] chunk = chunks.ElementAt(skipped);
                    int count = Math.Min(part.Length - filled, chunk.Length - offset);
                    chunk.AsSpan(offset, count).CopyTo(part.Slice(filled));
                    filled += count;
                    offset += count;

                    if (offset == chunk.Length) {
                        skipped++;
                        offset = 0;
                    }
                }

                total += filled;

                if (filled < part.Length)
                    break;
            }

            if (!peek) {
                Consume(total);

                // Reading bytes, empty messages are nothing to read.
                while (chunks.Count > 0 && chunks.Peek().Length == headOffset) {
                    chunks.Dequeue();
                    headOffset = 0;
                }
            }

            return total;
        }

        /// <summary>
        /// Reads bytes, across chunks, into host memory.
        /// </summary>
        /// <param name="destination">Where they go.</param>
        /// <returns>How many bytes were read.</returns>
        public int Read(Span<byte> destination) {
            int total = 0;

            // Empty messages are nothing to read here, so they're dropped on the way.
            while (chunks.Count > 0) {
                byte[] chunk = chunks.Peek();

                if (headOffset == chunk.Length) {
                    chunks.Dequeue();
                    headOffset = 0;
                    continue;
                }

                if (total == destination.Length)
                    break;

                int count = Math.Min(destination.Length - total, chunk.Length - headOffset);
                chunk.AsSpan(headOffset, count).CopyTo(destination.Slice(total));
                headOffset += count;
                Count -= count;
                total += count;
            }

            return total;
        }

        /// <summary>
        /// Reads from the first message only, into host memory.
        /// </summary>
        /// <param name="destination">Where it goes.</param>
        /// <param name="more">Whether some of the message didn't fit; it stays, for the next read.</param>
        /// <returns>How many bytes were read.</returns>
        public int ReadMessage(Span<byte> destination, out bool more) {
            byte[] message = chunks.Peek();
            int count = Math.Min(destination.Length, message.Length - headOffset);
            message.AsSpan(headOffset, count).CopyTo(destination);
            headOffset += count;
            Count -= count;
            more = headOffset < message.Length;

            if (!more) {
                chunks.Dequeue();
                headOffset = 0;
            }

            return count;
        }

        /// <summary>
        /// Reads from the first message only, into guest memory.
        /// </summary>
        /// <param name="destination">Where it goes.</param>
        /// <param name="more">Whether some of the message didn't fit; it stays, for the next read.</param>
        /// <returns>How many bytes were read.</returns>
        public int ReadMessage(GuestRange destination, out bool more) {
            byte[] message = chunks.Peek();
            int total = 0;

            foreach (Span<byte> part in destination) {
                int count = Math.Min(part.Length, message.Length - headOffset - total);
                message.AsSpan(headOffset + total, count).CopyTo(part);
                total += count;

                if (count < part.Length)
                    break;
            }

            more = headOffset + total < message.Length;

            if (more) {
                headOffset += total;
                Count -= total;
            } else {
                Consume(total);

                // An empty message is read as a whole too.
                if (message.Length == 0 && chunks.Count > 0 && chunks.Peek() == message)
                    chunks.Dequeue();
            }

            return total;
        }

        /// <summary>
        /// Drops everything it holds.
        /// </summary>
        /// <returns>How many bytes it held.</returns>
        public long Clear() {
            long count = Count;
            chunks.Clear();
            headOffset = 0;
            Count = 0;
            return count;
        }

        private void Consume(int count) {
            Count -= count;

            while (count > 0) {
                byte[] chunk = chunks.Peek();
                int left = chunk.Length - headOffset;

                if (count < left) {
                    headOffset += count;
                    return;
                }

                count -= left;
                chunks.Dequeue();
                headOffset = 0;
            }
        }
    }

    /// <summary>
    /// A pipe instance: a server end, at most one client end, and the data between them.
    /// An anonymous pipe (CreatePipe) is an instance with no name, connected from the start,
    /// whose server end reads and whose client end writes.
    /// </summary>
    internal sealed class PipeInstance {
        public PipeInstance(NamedPipe? family, bool messageType, bool inbound, bool outbound, int toServerCapacity, int toClientCapacity, uint defaultTimeout) {
            Family = family;
            MessageType = messageType;
            Inbound = inbound;
            Outbound = outbound;
            ToServer = new PipeBuffer(toServerCapacity);
            ToClient = new PipeBuffer(toClientCapacity);
            DefaultTimeout = defaultTimeout;
        }

        /// <summary>
        /// The name and instances it belongs to, or null for an anonymous pipe.
        /// </summary>
        public NamedPipe? Family { get; }

        /// <summary>
        /// Whether data is written as messages (PIPE_TYPE_MESSAGE) rather than bytes.
        /// </summary>
        public bool MessageType { get; }

        /// <summary>
        /// Whether data flows from the client to the server.
        /// </summary>
        public bool Inbound { get; }

        /// <summary>
        /// Whether data flows from the server to the client.
        /// </summary>
        public bool Outbound { get; }

        public PipeBuffer ToServer { get; }

        public PipeBuffer ToClient { get; }

        /// <summary>
        /// What WaitNamedPipe waits with NMPWAIT_USE_DEFAULT_WAIT, in milliseconds.
        /// </summary>
        public uint DefaultTimeout { get; }

        public PipeState State { get; set; }

        public PipeEndObject? Server { get; set; }

        public PipeEndObject? Client { get; set; }

        /// <summary>
        /// Whether a client can connect now.
        /// </summary>
        public bool IsAvailable => State == PipeState.Listening && Client is null;

        /// <summary>
        /// Whether the server has called ConnectNamedPipe since the instance was created or
        /// last disconnected, so it expects a client.
        /// </summary>
        public bool ConnectCalled { get; set; }

        /// <summary>
        /// Whether one of its ends is held outside the VM (see <see cref="VMPipes"/>).
        /// </summary>
        public bool HasHostEnd => Server is { IsHost: true } || Client is { IsHost: true };
    }

    /// <summary>
    /// A handle's end of a pipe instance.
    /// </summary>
    internal sealed class PipeEndObject : KernelObject {
        private readonly Action<PipeEndObject> closed;

        /// <summary>
        /// Creates an end.
        /// </summary>
        /// <param name="instance">The pipe instance.</param>
        /// <param name="isServer">Whether it's the server's end.</param>
        /// <param name="overlapped">Whether it was opened for overlapped I/O (FILE_FLAG_OVERLAPPED).</param>
        /// <param name="messageRead">Whether reads return a message at a time (PIPE_READMODE_MESSAGE).</param>
        /// <param name="noWait">Whether reads and connects return at once instead of waiting (PIPE_NOWAIT).</param>
        /// <param name="closed">Called when its last handle closes.</param>
        public PipeEndObject(PipeInstance instance, bool isServer, bool overlapped, bool messageRead, bool noWait, Action<PipeEndObject> closed) {
            Instance = instance;
            IsServer = isServer;
            Overlapped = overlapped;
            MessageRead = messageRead;
            NoWait = noWait;
            this.closed = closed;
        }

        public PipeInstance Instance { get; }

        public bool IsServer { get; }

        public bool Overlapped { get; }

        public bool MessageRead { get; set; }

        public bool NoWait { get; set; }

        /// <summary>
        /// Whether it's held outside the VM, by a <see cref="VMPipeStream"/>, rather than by
        /// a process's handle.
        /// </summary>
        public bool IsHost { get; init; }

        /// <summary>
        /// Whether the server disconnected this client end: it can't be used any more.
        /// </summary>
        public bool Detached { get; set; }

        /// <summary>
        /// What this end reads.
        /// </summary>
        public PipeBuffer Incoming => IsServer ? Instance.ToServer : Instance.ToClient;

        /// <summary>
        /// What this end writes.
        /// </summary>
        public PipeBuffer Outgoing => IsServer ? Instance.ToClient : Instance.ToServer;

        protected override void OnClose() => closed(this);
    }

    /// <summary>
    /// A pipe name and its instances.
    /// </summary>
    internal sealed class NamedPipe {
        public NamedPipe(string name, int maxInstances) {
            Name = name;
            MaxInstances = maxInstances;
        }

        /// <summary>
        /// The name after <c>\\.\pipe\</c>, as created; names are case-insensitive.
        /// </summary>
        public string Name { get; }

        public int MaxInstances { get; }

        public List<PipeInstance> Instances { get; } = new();
    }

    /// <summary>
    /// What an I/O operation does.
    /// </summary>
    internal enum IoKind {
        Read,
        Write,

        /// <summary>
        /// ConnectNamedPipe: waits for a client.
        /// </summary>
        Connect,
    }

    /// <summary>
    /// Whoever starts I/O operations and has the memory they read into or write from: a
    /// process's API implementation, or the host.
    /// </summary>
    internal interface IIoOwner {
        /// <summary>
        /// Performs a pipe operation if it can complete now.
        /// </summary>
        /// <param name="operation">The operation, on a pipe end.</param>
        /// <param name="status">The NTSTATUS it completed with.</param>
        /// <param name="bytes">The bytes it transferred.</param>
        /// <returns>Whether it completed; false if it must wait.</returns>
        bool TryPerformPipeIo(IoOperation operation, out uint status, out uint bytes);

        /// <summary>
        /// Completes an operation: it's no longer pending, and whoever waits for it hears so.
        /// </summary>
        /// <param name="operation">The operation.</param>
        /// <param name="status">Its NTSTATUS.</param>
        /// <param name="bytes">The bytes it transferred.</param>
        void CompleteOperation(IoOperation operation, uint status, uint bytes);
    }

    /// <summary>
    /// A read, write or connect on a file or pipe, from when it starts until it completes.
    /// </summary>
    internal class IoOperation {
        public IoOperation(IIoOwner owner, KernelObject target, IoKind kind, uint threadId, ulong buffer, uint length) {
            Owner = owner;
            Target = target;
            Kind = kind;
            ThreadId = threadId;
            Buffer = buffer;
            Length = length;
        }

        /// <summary>
        /// Who started it. For a process, its buffer and OVERLAPPED are in that process's
        /// memory, and its completion routine runs on one of its threads, so it's that
        /// process's API implementation that completes it.
        /// </summary>
        public IIoOwner Owner { get; }

        /// <summary>
        /// The file or pipe end it's on.
        /// </summary>
        public KernelObject Target { get; }

        public IoKind Kind { get; }

        /// <summary>
        /// The thread that started it: CancelIo cancels the calling thread's, and completion
        /// routines run on it. 0 for the host's operations.
        /// </summary>
        public uint ThreadId { get; }

        public ulong Buffer { get; }

        public uint Length { get; }

        /// <summary>
        /// Its OVERLAPPED, or 0.
        /// </summary>
        public ulong Overlapped { get; set; }

        /// <summary>
        /// Whether it's overlapped (asynchronous): CancelIoEx cancels only those.
        /// </summary>
        public bool Async { get; set; }

        /// <summary>
        /// The event to signal when it completes, with a reference held until then; or null.
        /// </summary>
        public EventObject? Event { get; set; }

        /// <summary>
        /// The completion routine (ReadFileEx, WriteFileEx) queued as an APC to the starting
        /// thread when it completes, or 0.
        /// </summary>
        public ulong CompletionRoutine { get; set; }

        public bool Completed { get; set; }

        /// <summary>
        /// The NTSTATUS it completed with.
        /// </summary>
        public uint Status { get; set; }

        /// <summary>
        /// How many bytes it transferred.
        /// </summary>
        public uint Bytes { get; set; }
    }
}
