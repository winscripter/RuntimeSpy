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
    /// The VM's named pipes, seen from outside: lets the host's own code talk to programs in
    /// the VM. The host can be a pipe's client, connecting to a server a program created with
    /// CreateNamedPipe, or its server, which programs open with CreateFile.
    /// </summary>
    /// <remarks>
    /// <para>
    /// These are the VM's pipes, not the ones of the system the VM runs on: programs in the VM
    /// can't reach anything outside but what the host's code reads and writes here. What a
    /// program writes can be anything, so check it like any other untrusted input.
    /// </para>
    /// <para>
    /// Programs only make progress while the VM runs, and only wait for the host properly
    /// while it runs in real time: use a <see cref="VMRunner"/>.
    /// </para>
    /// <code>
    /// // A program in the VM: CreateNamedPipeW(L"\\\\.\\pipe\\pullet", ...), then ConnectNamedPipe.
    /// await using VMPipeStream pipe = await vm.Pipes.ConnectAsync("pullet");
    /// await pipe.WriteAsync(request);
    /// int count = await pipe.ReadAsync(buffer);
    /// </code>
    /// </remarks>
    public sealed class VMPipes {
        private const string Prefix = @"\\.\pipe\";

        private readonly VMKernel kernel;
        private readonly HostPipeIo io;

        /// <summary>
        /// The clients waiting for a server, in the order they started to.
        /// </summary>
        private readonly List<PendingClient> clients = new();

        /// <summary>
        /// Creates the host's view of a VM's pipes.
        /// </summary>
        /// <param name="kernel">The VM.</param>
        internal VMPipes(VMKernel kernel) {
            this.kernel = kernel;
            io = new HostPipeIo(kernel);
            kernel.Namespace.PipeListening = ConnectWaitingClients;
        }

        /// <summary>
        /// The names of the pipes that exist now, without <c>\\.\pipe\</c>.
        /// </summary>
        public IReadOnlyList<string> Names {
            get {
                lock (kernel.SyncRoot)
                    return kernel.Namespace.Pipes.Values.Select(p => p.Name).ToArray();
            }
        }

        /// <summary>
        /// Creates a pipe for programs in the VM to connect to, or another instance of one the
        /// host or a program created.
        /// </summary>
        /// <param name="name">The pipe's name, with or without <c>\\.\pipe\</c>.</param>
        /// <param name="options">How to create it; a two-way byte pipe for one client if null.</param>
        /// <returns>The server's end. Programs can connect right away; <see cref="VMPipeStream.WaitForConnectionAsync"/> waits for one.</returns>
        /// <exception cref="ArgumentException">The name isn't valid.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The options' <see cref="VMPipeOptions.MaxInstances"/> isn't from 1 to 255, or its access is none.</exception>
        /// <exception cref="IOException">The pipe exists with another <see cref="VMPipeOptions.MaxInstances"/>, or has that many instances already.</exception>
        public VMPipeStream CreateServer(string name, VMPipeOptions? options = null) {
            name = GetName(name);
            options ??= new VMPipeOptions();

            if (options.MaxInstances is < 1 or > 255 || (options.Access & FileAccess.ReadWrite) == 0)
                throw new ArgumentOutOfRangeException(nameof(options));

            PipeEndObject server;

            lock (kernel.SyncRoot) {
                KernelNamespace names = kernel.Namespace;

                if (!names.Pipes.TryGetValue(name, out NamedPipe? family))
                    family = new NamedPipe(name, options.MaxInstances);
                else if (family.MaxInstances != options.MaxInstances)
                    throw new IOException($"The pipe '{name}' exists already, for {family.MaxInstances} instances at most.");
                else if (family.MaxInstances != 255 && family.Instances.Count >= family.MaxInstances)
                    throw new IOException($"All instances of the pipe '{name}' exist already.");

                int bufferSize = WindowsMethods.GetPipeBufferSize((uint)Math.Max(0, options.BufferSize));
                PipeInstance pipe = new(family, options.Messages, (options.Access & FileAccess.Read) != 0, (options.Access & FileAccess.Write) != 0,
                    bufferSize, bufferSize, WindowsMethods.DefaultPipeTimeout);

                server = new PipeEndObject(pipe, isServer: true, overlapped: true, messageRead: options.Messages, noWait: false, names.ClosePipeEnd) { IsHost = true };
                pipe.Server = server;
                family.Instances.Add(pipe);
                names.Pipes[name] = family;

                // Programs in WaitNamedPipe can go on.
                names.Notify();
            }

            kernel.NotifyHostActivity();
            return new VMPipeStream(kernel, io, this, server, name, options.Access);
        }

        /// <summary>
        /// Connects to a pipe a program in the VM created, once the program waits for a client
        /// (ConnectNamedPipe). The program may not even have started yet.
        /// </summary>
        /// <param name="name">The pipe's name, with or without <c>\\.\pipe\</c>.</param>
        /// <param name="access">What the client does with the pipe; the program must have created it for that.</param>
        /// <param name="cancellationToken">Gives up waiting.</param>
        /// <returns>The client's end.</returns>
        /// <exception cref="ArgumentException">The name isn't valid.</exception>
        /// <exception cref="UnauthorizedAccessException">The pipe isn't for that access.</exception>
        /// <exception cref="OperationCanceledException">The token was cancelled first.</exception>
        public async Task<VMPipeStream> ConnectAsync(string name, FileAccess access = FileAccess.ReadWrite, CancellationToken cancellationToken = default) {
            name = GetName(name);
            cancellationToken.ThrowIfCancellationRequested();
            PendingClient client = new(name, access);

            lock (kernel.SyncRoot) {
                clients.Add(client);
                ConnectWaitingClients();
            }

            kernel.NotifyHostActivity();

            using (cancellationToken.Register(() => {
                lock (kernel.SyncRoot) {
                    if (clients.Remove(client))
                        client.Connected.TrySetCanceled(cancellationToken);
                }
            }))
                return await client.Connected.Task;
        }

        /// <summary>
        /// Connects to a pipe if one of its servers can take a client right now, whether or not
        /// it waits for one.
        /// </summary>
        /// <param name="name">The pipe's name, with or without <c>\\.\pipe\</c>.</param>
        /// <param name="access">What the client does with the pipe.</param>
        /// <returns>The client's end, or null if there's no such pipe or all its instances are busy.</returns>
        /// <exception cref="ArgumentException">The name isn't valid.</exception>
        /// <exception cref="UnauthorizedAccessException">The pipe isn't for that access.</exception>
        public VMPipeStream? TryConnect(string name, FileAccess access = FileAccess.ReadWrite) {
            name = GetName(name);
            VMPipeStream? stream;

            lock (kernel.SyncRoot)
                stream = Connect(name, access, i => i.IsAvailable);

            if (stream is not null)
                kernel.NotifyHostActivity();

            return stream;
        }

        /// <summary>
        /// Connects the clients that wait to the servers that wait for one. Called with the
        /// VM's lock held.
        /// </summary>
        internal void ConnectWaitingClients() {
            foreach (PendingClient client in clients.ToArray()) {
                try {
                    // Not to a server that didn't call ConnectNamedPipe yet: if a client comes
                    // before that, the call fails with ERROR_PIPE_CONNECTED, which careless
                    // programs take for a real error.
                    if (Connect(client.Name, client.Access, i => i.IsAvailable && i.ConnectCalled) is not VMPipeStream stream)
                        continue;

                    clients.Remove(client);
                    client.Connected.TrySetResult(stream);
                } catch (UnauthorizedAccessException e) {
                    clients.Remove(client);
                    client.Connected.TrySetException(e);
                }
            }
        }

        private VMPipeStream? Connect(string name, FileAccess access, Predicate<PipeInstance> match) {
            KernelNamespace names = kernel.Namespace;

            if (!names.Pipes.TryGetValue(name, out NamedPipe? family) || family.Instances.Find(match) is not PipeInstance pipe)
                return null;

            if (((access & FileAccess.Read) != 0 && !pipe.Outbound) || ((access & FileAccess.Write) != 0 && !pipe.Inbound))
                throw new UnauthorizedAccessException($"The pipe '{name}' can't be opened for {access}.");

            PipeEndObject client = new(pipe, isServer: false, overlapped: true, messageRead: pipe.MessageType, noWait: false, names.ClosePipeEnd) { IsHost = true };
            pipe.Client = client;
            pipe.State = PipeState.Connected;

            // The server's ConnectNamedPipe completes.
            names.ProgressPipe(pipe);
            names.Notify();
            return new VMPipeStream(kernel, io, this, client, name, access);
        }

        /// <exception cref="ArgumentException">The name isn't valid.</exception>
        private static string GetName(string name) {
            string path = name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) ? name : Prefix + name;

            if (!WindowsMethods.TryParsePipeName(path, out string? parsed))
                throw new ArgumentException($"'{name}' isn't a valid pipe name.", nameof(name));

            return parsed;
        }

        /// <summary>
        /// A client waiting for a server.
        /// </summary>
        private sealed class PendingClient {
            public PendingClient(string name, FileAccess access) {
                Name = name;
                Access = access;
            }

            public string Name { get; }

            public FileAccess Access { get; }

            /// <summary>
            /// Its continuations must not run inside the VM.
            /// </summary>
            public TaskCompletionSource<VMPipeStream> Connected { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }
}
