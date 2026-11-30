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

using RuntimeSpy.Contracts.VirtualMachine;
using RuntimeSpy.VirtualMachine.Memory;
using System.Diagnostics.CodeAnalysis;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Pipes between the process's threads: named pipes (\\.\pipe\name), whose server ends
    // CreateNamedPipe creates and whose client ends CreateFile opens, and anonymous pipes
    // (CreatePipe). The pipe namespace is the VM's own; nothing reaches the host's pipes.
    //
    // A new instance listens: a client can connect at once, before ConnectNamedPipe (which
    // then fails with ERROR_PIPE_CONNECTED). Data flows as bytes, or as messages on
    // PIPE_TYPE_MESSAGE pipes, read a message at a time in PIPE_READMODE_MESSAGE (a message
    // longer than the buffer leaves the rest for the next read, with ERROR_MORE_DATA).
    // After the client closes its end, the server reads what's left, then ERROR_BROKEN_PIPE,
    // and its writes fail with ERROR_NO_DATA; it calls DisconnectNamedPipe and
    // ConnectNamedPipe to serve the next client. The other way round alike.
    //
    // Each direction buffers what its size asks for (4 KiB to 64 KiB); a write that doesn't
    // fit waits until the reader makes room, and one larger than the buffer goes in once
    // it's empty. All pipes together buffer at most 64 MiB, so a program can't fill host
    // memory with them. Remote clients and security don't exist in the VM.
    public partial class WindowsMethods {
        private const string PipePrefix = @"\\.\pipe\";
        private const int MaxPipeNameLength = 256;

        // CreateNamedPipe's dwOpenMode.
        private const uint PIPE_ACCESS_INBOUND = 0x1;
        private const uint PIPE_ACCESS_OUTBOUND = 0x2;
        private const uint FILE_FLAG_FIRST_PIPE_INSTANCE = 0x00080000;
        private const uint FILE_FLAG_OVERLAPPED = 0x40000000;

        // dwPipeMode and SetNamedPipeHandleState's mode.
        private const uint PIPE_NOWAIT = 0x1;
        private const uint PIPE_READMODE_MESSAGE = 0x2;
        private const uint PIPE_TYPE_MESSAGE = 0x4;
        private const uint PIPE_REJECT_REMOTE_CLIENTS = 0x8;
        private const uint PIPE_UNLIMITED_INSTANCES = 255;

        private const uint NMPWAIT_USE_DEFAULT_WAIT = 0;
        private const uint NMPWAIT_WAIT_FOREVER = 0xFFFFFFFF;

        private const uint ERROR_SEM_TIMEOUT = 121;
        private const uint ERROR_PIPE_BUSY = 231;
        private const uint ERROR_PIPE_CONNECTED = 535;

        private const int MinPipeBuffer = 4096;
        private const int MaxPipeBuffer = 64 * 1024;

        /// <summary>
        /// What WaitNamedPipe waits by default for a pipe created with a default timeout of 0.
        /// </summary>
        private const uint DefaultPipeTimeout = 50;

        /// <summary>
        /// Most bytes all pipes together hold.
        /// </summary>
        private const long MaxPipeBytes = 64 * 1024 * 1024;

        /// <summary>
        /// Creates an instance of a named pipe: its server end.
        /// </summary>
        /// <param name="lpName">The name: <c>\\.\pipe\</c> followed by up to 256 characters.</param>
        /// <param name="dwOpenMode">
        /// PIPE_ACCESS_INBOUND, PIPE_ACCESS_OUTBOUND or PIPE_ACCESS_DUPLEX, with
        /// FILE_FLAG_OVERLAPPED and FILE_FLAG_FIRST_PIPE_INSTANCE if wanted.
        /// </param>
        /// <param name="dwPipeMode">PIPE_TYPE_BYTE or PIPE_TYPE_MESSAGE, PIPE_READMODE_BYTE or PIPE_READMODE_MESSAGE, PIPE_WAIT or PIPE_NOWAIT.</param>
        /// <param name="nMaxInstances">How many instances the name can have, 1 to 254, or PIPE_UNLIMITED_INSTANCES.</param>
        /// <param name="nOutBufferSize">The buffer for data to the client.</param>
        /// <param name="nInBufferSize">The buffer for data to the server.</param>
        /// <param name="nDefaultTimeOut">What WaitNamedPipe waits by default, in milliseconds; 0 for 50.</param>
        /// <param name="lpSecurityAttributes">Ignored: the VM has no security.</param>
        /// <returns>
        /// The server end's handle, or INVALID_HANDLE_VALUE with the last error set:
        /// ERROR_INVALID_NAME, ERROR_INVALID_PARAMETER, ERROR_ACCESS_DENIED (the name exists
        /// and FILE_FLAG_FIRST_PIPE_INSTANCE was given, or with another instance limit),
        /// ERROR_PIPE_BUSY (no more instances allowed), ERROR_TOO_MANY_OPEN_FILES.
        /// </returns>
        public ulong CreateNamedPipeW(ulong lpName, uint dwOpenMode, uint dwPipeMode, uint nMaxInstances, uint nOutBufferSize, uint nInBufferSize,
            uint nDefaultTimeOut, ulong lpSecurityAttributes) {
            GuestStringStatus status = memory.TryReadWideString(lpName, MaxPathChars, out string? name);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return INVALID_HANDLE_VALUE;
            }

            return CreateNamedPipeCore(name!, dwOpenMode, dwPipeMode, nMaxInstances, nOutBufferSize, nInBufferSize, nDefaultTimeOut);
        }

        /// <inheritdoc cref="CreateNamedPipeW"/>
        public ulong CreateNamedPipeA(ulong lpName, uint dwOpenMode, uint dwPipeMode, uint nMaxInstances, uint nOutBufferSize, uint nInBufferSize,
            uint nDefaultTimeOut, ulong lpSecurityAttributes) {
            GuestStringStatus status = memory.TryReadAnsiString(lpName, MaxPathChars, out string? name);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return INVALID_HANDLE_VALUE;
            }

            return CreateNamedPipeCore(name!, dwOpenMode, dwPipeMode, nMaxInstances, nOutBufferSize, nInBufferSize, nDefaultTimeOut);
        }

        /// <summary>
        /// Waits for a client to connect to a named pipe instance.
        /// </summary>
        /// <param name="hNamedPipe">The server end.</param>
        /// <param name="lpOverlapped">An OVERLAPPED for a server end opened with FILE_FLAG_OVERLAPPED, or NULL.</param>
        /// <returns>
        /// TRUE once a client connected. FALSE with ERROR_IO_PENDING if it will complete
        /// later (overlapped), ERROR_PIPE_CONNECTED if a client is already connected (which
        /// is a success), ERROR_NO_DATA if the client already closed its end,
        /// ERROR_PIPE_LISTENING for a PIPE_NOWAIT pipe with no client, ERROR_INVALID_HANDLE.
        /// </returns>
        public bool ConnectNamedPipe(ulong hNamedPipe, ulong lpOverlapped) {
            if (!handles.TryGet(hNamedPipe, out PipeEndObject? end) || !end.IsServer || end.Instance.Family is null) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            PipeInstance pipe = end.Instance;

            switch (pipe.State) {
                case PipeState.Connected:
                    SetLastError(ERROR_PIPE_CONNECTED);
                    return false;
                case PipeState.ClientClosed:
                    SetLastError(ERROR_NO_DATA);
                    return false;
                case PipeState.Disconnected:
                    pipe.State = PipeState.Listening;

                    // Threads in WaitNamedPipe can go on.
                    waits.Notify();
                    break;
            }

            IoOperation operation = new(this, end, IoKind.Connect, processService.CurrentThreadId, 0, 0);
            return StartPipeIo(operation, hNamedPipe, lpOverlapped, 0, 0);
        }

        /// <summary>
        /// Disconnects a named pipe instance from its client: what either end hadn't read is
        /// dropped, the client's operations fail with ERROR_PIPE_NOT_CONNECTED, and so does
        /// its handle from then on. ConnectNamedPipe makes the instance listen again.
        /// </summary>
        /// <param name="hNamedPipe">The server end.</param>
        /// <returns>Whether it's a named pipe's server end; otherwise ERROR_INVALID_HANDLE.</returns>
        public bool DisconnectNamedPipe(ulong hNamedPipe) {
            if (!handles.TryGet(hNamedPipe, out PipeEndObject? end) || !end.IsServer || end.Instance.Family is null) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            PipeInstance pipe = end.Instance;
            Namespace.PipeBytes -= pipe.ToServer.Clear() + pipe.ToClient.Clear();

            if (pipe.Client is PipeEndObject client) {
                client.Detached = true;
                pipe.Client = null;
            }

            pipe.State = PipeState.Disconnected;
            CancelPendingIo(o => o.Target is PipeEndObject other && other.Instance == pipe, STATUS_PIPE_DISCONNECTED);
            return true;
        }

        /// <summary>
        /// Waits until an instance of a named pipe can take a client: one listens. It isn't
        /// kept for the caller; CreateFile can still find it busy.
        /// </summary>
        /// <param name="lpNamedPipeName">The name, <c>\\.\pipe\</c> and the pipe's name.</param>
        /// <param name="nTimeOut">How long to wait in milliseconds, NMPWAIT_USE_DEFAULT_WAIT for the pipe's default, or NMPWAIT_WAIT_FOREVER.</param>
        /// <returns>
        /// TRUE once one can take a client; FALSE with ERROR_SEM_TIMEOUT after the timeout,
        /// ERROR_FILE_NOT_FOUND if no pipe has the name (also when the last instance closes
        /// meanwhile), ERROR_INVALID_NAME.
        /// </returns>
        public bool WaitNamedPipeW(ulong lpNamedPipeName, uint nTimeOut) {
            GuestStringStatus status = memory.TryReadWideString(lpNamedPipeName, MaxPathChars, out string? path);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return false;
            }

            if (!TryParsePipeName(path!, out string? name)) {
                SetLastError(ERROR_INVALID_NAME);
                return false;
            }

            if (!Namespace.Pipes.TryGetValue(name, out NamedPipe? family)) {
                SetLastError(ERROR_FILE_NOT_FOUND);
                return false;
            }

            if (family.Instances.Exists(i => i.IsAvailable))
                return true;

            ulong? timeout = nTimeOut switch {
                NMPWAIT_WAIT_FOREVER => null,
                NMPWAIT_USE_DEFAULT_WAIT => family.Instances.Count > 0 ? family.Instances[0].DefaultTimeout : DefaultPipeTimeout,
                _ => nTimeOut,
            };

            waits.Block(() => !Namespace.Pipes.ContainsKey(name) || family.Instances.Exists(i => i.IsAvailable), timeout, outcome => {
                switch (outcome) {
                    case VMWaitOutcome.Satisfied when Namespace.Pipes.ContainsKey(name):
                        return 1;
                    case VMWaitOutcome.Satisfied:
                        SetLastError(ERROR_FILE_NOT_FOUND);
                        return 0;
                    case VMWaitOutcome.TimedOut:
                        SetLastError(ERROR_SEM_TIMEOUT);
                        return 0;
                    default:
                        RaiseDeadlock(lpNamedPipeName);
                        SetLastError(ERROR_POSSIBLE_DEADLOCK);
                        return 0;
                }
            });

            return false;
        }

        /// <summary>
        /// Sets a pipe end's read mode and wait mode.
        /// </summary>
        /// <param name="hNamedPipe">A pipe end.</param>
        /// <param name="lpMode">PIPE_READMODE_BYTE or PIPE_READMODE_MESSAGE with PIPE_WAIT or PIPE_NOWAIT, or NULL to leave them.</param>
        /// <param name="lpMaxCollectionCount">Ignored: it's for remote clients.</param>
        /// <param name="lpCollectDataTimeout">Ignored: it's for remote clients.</param>
        /// <returns>Whether it succeeded: ERROR_INVALID_HANDLE; ERROR_INVALID_PARAMETER for other bits, or message reads on a byte pipe.</returns>
        /// <exception cref="VMAccessViolationException">The mode isn't readable; on Windows the program would crash too.</exception>
        public bool SetNamedPipeHandleState(ulong hNamedPipe, ulong lpMode, ulong lpMaxCollectionCount, ulong lpCollectDataTimeout) {
            if (!handles.TryGet(hNamedPipe, out PipeEndObject? end)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            if (lpMode == 0)
                return true;

            uint mode = ReadGuestUInt32(lpMode);
            bool messageRead = (mode & PIPE_READMODE_MESSAGE) != 0;

            if ((mode & ~(PIPE_NOWAIT | PIPE_READMODE_MESSAGE)) != 0 || (messageRead && !end.Instance.MessageType)) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            end.MessageRead = messageRead;
            end.NoWait = (mode & PIPE_NOWAIT) != 0;
            return true;
        }

        /// <summary>
        /// Copies what a pipe end could read, without reading it.
        /// </summary>
        /// <param name="hNamedPipe">A pipe end.</param>
        /// <param name="lpBuffer">Receives the data, or NULL.</param>
        /// <param name="nBufferSize">The buffer's size. On a message pipe, at most the first message is copied.</param>
        /// <param name="lpBytesRead">Receives the bytes copied, or NULL.</param>
        /// <param name="lpTotalBytesAvail">Receives all the bytes there are to read, or NULL.</param>
        /// <param name="lpBytesLeftThisMessage">Receives what's left of the first message after the bytes copied (0 on a byte pipe), or NULL.</param>
        /// <returns>
        /// Whether it succeeded. With nothing to read, it fails like a read would (such as
        /// ERROR_BROKEN_PIPE) unless the other end is just quiet. ERROR_INVALID_HANDLE,
        /// ERROR_NOACCESS for a buffer that isn't writable.
        /// </returns>
        public bool PeekNamedPipe(ulong hNamedPipe, ulong lpBuffer, uint nBufferSize, ulong lpBytesRead, ulong lpTotalBytesAvail, ulong lpBytesLeftThisMessage) {
            if (!handles.TryGet(hNamedPipe, out PipeEndObject? end)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            PipeBuffer incoming = end.Incoming;

            if (end.Detached || !incoming.HasData) {
                uint status = end.Detached ? STATUS_PIPE_DISCONNECTED : GetReadState(end);

                if (status != STATUS_PENDING) {
                    SetLastError(ToWin32Error(status));
                    return false;
                }
            }

            uint copied = 0;
            uint size = end.Instance.MessageType ? Math.Min(nBufferSize, (uint)incoming.FirstMessageLeft) : nBufferSize;

            if (lpBuffer != 0 && size > 0) {
                if (!memory.TryGetRange(lpBuffer, size, MemoryAccessKind.Write, out GuestRange range)) {
                    SetLastError(ERROR_NOACCESS);
                    return false;
                }

                copied = (uint)incoming.Read(range, peek: true);
            }

            if (lpBytesRead != 0)
                WriteGuestUInt32(lpBytesRead, copied);

            if (lpTotalBytesAvail != 0)
                WriteGuestUInt32(lpTotalBytesAvail, (uint)Math.Min(incoming.Count, uint.MaxValue));

            if (lpBytesLeftThisMessage != 0)
                WriteGuestUInt32(lpBytesLeftThisMessage, end.Instance.MessageType ? (uint)incoming.FirstMessageLeft - copied : 0);

            return true;
        }

        /// <summary>
        /// Creates an anonymous pipe: a byte pipe from its write end to its read end.
        /// </summary>
        /// <param name="hReadPipe">Receives the read end's handle.</param>
        /// <param name="hWritePipe">Receives the write end's handle.</param>
        /// <param name="lpPipeAttributes">Ignored: there are no child processes to inherit handles.</param>
        /// <param name="nSize">The buffer's size, or 0 for the default.</param>
        /// <returns>Whether it succeeded: ERROR_TOO_MANY_OPEN_FILES, ERROR_NOACCESS if the handles can't be written.</returns>
        public bool CreatePipe(ulong hReadPipe, ulong hWritePipe, ulong lpPipeAttributes, uint nSize) {
            int capacity = GetPipeBufferSize(nSize);
            PipeInstance pipe = new(null, messageType: false, inbound: true, outbound: false, capacity, capacity, DefaultPipeTimeout) {
                State = PipeState.Connected,
            };

            PipeEndObject reader = new(pipe, isServer: true, overlapped: false, messageRead: false, noWait: false, OnPipeEndClosed);
            PipeEndObject writer = new(pipe, isServer: false, overlapped: false, messageRead: false, noWait: false, OnPipeEndClosed);
            pipe.Server = reader;
            pipe.Client = writer;

            if (!handles.TryAdd(reader, HandleAccess.Read, out ulong readHandle)) {
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return false;
            }

            if (!handles.TryAdd(writer, HandleAccess.Write, out ulong writeHandle)) {
                handles.TryClose(readHandle);
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return false;
            }

            if (!memory.TryWritePointer(hReadPipe, readHandle, pointerSize) || !memory.TryWritePointer(hWritePipe, writeHandle, pointerSize)) {
                handles.TryClose(writeHandle);
                handles.TryClose(readHandle);
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            return true;
        }

        private ulong CreateNamedPipeCore(string path, uint openMode, uint pipeMode, uint maxInstances, uint outBufferSize, uint inBufferSize, uint defaultTimeout) {
            if (!TryParsePipeName(path, out string? name)) {
                SetLastError(ERROR_INVALID_NAME);
                return INVALID_HANDLE_VALUE;
            }

            uint direction = openMode & (PIPE_ACCESS_INBOUND | PIPE_ACCESS_OUTBOUND);
            bool messageType = (pipeMode & PIPE_TYPE_MESSAGE) != 0;
            bool messageRead = (pipeMode & PIPE_READMODE_MESSAGE) != 0;

            if (direction == 0 || (pipeMode & ~(PIPE_NOWAIT | PIPE_READMODE_MESSAGE | PIPE_TYPE_MESSAGE | PIPE_REJECT_REMOTE_CLIENTS)) != 0 ||
                (messageRead && !messageType) || maxInstances == 0 || maxInstances > PIPE_UNLIMITED_INSTANCES) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return INVALID_HANDLE_VALUE;
            }

            if (Namespace.Pipes.TryGetValue(name, out NamedPipe? family)) {
                if ((openMode & FILE_FLAG_FIRST_PIPE_INSTANCE) != 0 || family.MaxInstances != (int)maxInstances) {
                    SetLastError(ERROR_ACCESS_DENIED);
                    return INVALID_HANDLE_VALUE;
                }

                if (maxInstances != PIPE_UNLIMITED_INSTANCES && family.Instances.Count >= family.MaxInstances) {
                    SetLastError(ERROR_PIPE_BUSY);
                    return INVALID_HANDLE_VALUE;
                }
            } else {
                family = new NamedPipe(name, (int)maxInstances);
            }

            bool inbound = (direction & PIPE_ACCESS_INBOUND) != 0;
            bool outbound = (direction & PIPE_ACCESS_OUTBOUND) != 0;
            PipeInstance pipe = new(family, messageType, inbound, outbound, GetPipeBufferSize(inBufferSize), GetPipeBufferSize(outBufferSize),
                defaultTimeout == 0 ? DefaultPipeTimeout : defaultTimeout);

            PipeEndObject server = new(pipe, isServer: true, (openMode & FILE_FLAG_OVERLAPPED) != 0, messageRead, (pipeMode & PIPE_NOWAIT) != 0, OnPipeEndClosed);
            HandleAccess access = (inbound ? HandleAccess.Read : HandleAccess.None) | (outbound ? HandleAccess.Write : HandleAccess.None);

            if (!handles.TryAdd(server, access, out ulong handle)) {
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return INVALID_HANDLE_VALUE;
            }

            pipe.Server = server;
            family.Instances.Add(pipe);
            Namespace.Pipes[name] = family;

            // Threads in WaitNamedPipe can go on.
            waits.Notify();
            SetLastError(ERROR_SUCCESS);
            return handle;
        }

        /// <summary>
        /// Connects a client to a listening instance of a named pipe, for CreateFile.
        /// </summary>
        /// <param name="path">The name CreateFile was given, <c>\\.\pipe\</c> and the pipe's name.</param>
        /// <param name="access">The access asked for; the pipe must flow that way.</param>
        /// <param name="overlapped">Whether the client end is for overlapped I/O.</param>
        /// <returns>
        /// The client end's handle, or INVALID_HANDLE_VALUE with the last error set:
        /// ERROR_INVALID_NAME, ERROR_FILE_NOT_FOUND, ERROR_PIPE_BUSY (no instance listens),
        /// ERROR_ACCESS_DENIED, ERROR_TOO_MANY_OPEN_FILES.
        /// </returns>
        private ulong OpenPipeClient(string path, HandleAccess access, bool overlapped) {
            if (!TryParsePipeName(path, out string? name)) {
                SetLastError(ERROR_INVALID_NAME);
                return INVALID_HANDLE_VALUE;
            }

            if (!Namespace.Pipes.TryGetValue(name, out NamedPipe? family)) {
                SetLastError(ERROR_FILE_NOT_FOUND);
                return INVALID_HANDLE_VALUE;
            }

            PipeInstance? pipe = family.Instances.Find(i => i.IsAvailable);

            if (pipe is null) {
                SetLastError(ERROR_PIPE_BUSY);
                return INVALID_HANDLE_VALUE;
            }

            if (((access & HandleAccess.Read) != 0 && !pipe.Outbound) || ((access & HandleAccess.Write) != 0 && !pipe.Inbound)) {
                SetLastError(ERROR_ACCESS_DENIED);
                return INVALID_HANDLE_VALUE;
            }

            PipeEndObject client = new(pipe, isServer: false, overlapped, messageRead: false, noWait: false, OnPipeEndClosed);

            if (!handles.TryAdd(client, access, out ulong handle)) {
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return INVALID_HANDLE_VALUE;
            }

            pipe.Client = client;
            pipe.State = PipeState.Connected;

            // A ConnectNamedPipe waiting for it completes.
            ProgressPipe(pipe);
            waits.Notify();
            SetLastError(ERROR_SUCCESS);
            return handle;
        }

        /// <summary>
        /// Starts a read, write or connect on a pipe end, as ReadFile, WriteFile,
        /// ConnectNamedPipe and the Ex functions do: it completes at once if it can; if not,
        /// it's pending (overlapped), fails (PIPE_NOWAIT), or blocks the thread.
        /// </summary>
        /// <param name="operation">The operation, on a pipe end.</param>
        /// <param name="handle">The handle it's on, which STATUS_POSSIBLE_DEADLOCK names.</param>
        /// <param name="lpOverlapped">Its OVERLAPPED, or 0.</param>
        /// <param name="lpNumberOfBytes">Receives the bytes transferred if it completes at once or blocks, or 0.</param>
        /// <param name="completionRoutine">The completion routine (ReadFileEx, WriteFileEx), or 0.</param>
        /// <returns>The call's return value: see ReadFile and the others.</returns>
        private bool StartPipeIo(IoOperation operation, ulong handle, ulong lpOverlapped, ulong lpNumberOfBytes, ulong completionRoutine) {
            PipeEndObject end = (PipeEndObject)operation.Target;

            if ((end.Overlapped || completionRoutine != 0) && lpOverlapped == 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return false;
            }

            bool async = end.Overlapped || completionRoutine != 0;
            operation.Overlapped = lpOverlapped;
            operation.Async = async;
            operation.CompletionRoutine = completionRoutine;

            // Behind operations of its kind already waiting on this end, it waits too, so
            // data stays in order.
            bool queued = Namespace.PendingIo.Exists(o => o.Target == end && o.Kind == operation.Kind);

            if (!queued && TryPerformPipeIo(operation, out uint status, out uint bytes)) {
                if (IsError(status)) {
                    SetLastError(ToWin32Error(status));
                    return false;
                }

                bool result = FinishAtOnce(operation, status, bytes, lpNumberOfBytes);

                // The other end's operations may go on now.
                ProgressPipe(end.Instance);
                return result;
            }

            if (end.NoWait && !async) {
                switch (operation.Kind) {
                    case IoKind.Read:
                        SetLastError(ERROR_NO_DATA);
                        return false;
                    case IoKind.Connect:
                        SetLastError(ERROR_PIPE_LISTENING);
                        return false;
                    default:
                        // Nothing written; the count is already 0.
                        return true;
                }
            }

            if (async && Namespace.PendingIo.Count >= MaxPendingIo) {
                SetLastError(ERROR_NOT_ENOUGH_MEMORY);
                return false;
            }

            if (lpOverlapped != 0 && !PrepareOverlapped(operation)) {
                SetLastError(ERROR_NOACCESS);
                return false;
            }

            Namespace.PendingIo.Add(operation);

            if (async) {
                if (completionRoutine != 0)
                    return true;

                SetLastError(ERROR_IO_PENDING);
                return false;
            }

            waits.Block(() => operation.Completed, null, outcome => {
                if (!operation.Completed) {
                    Namespace.PendingIo.Remove(operation);
                    operation.Event?.Release();
                    operation.Event = null;
                    SetLastError(ERROR_POSSIBLE_DEADLOCK);
                    RaiseDeadlock(handle);
                    return 0;
                }

                return ReportCompleted(operation, lpNumberOfBytes);
            });

            return false;
        }

        /// <summary>
        /// Performs a pipe operation if it can complete now.
        /// </summary>
        /// <param name="operation">The operation, on a pipe end.</param>
        /// <param name="status">The NTSTATUS it completed with.</param>
        /// <param name="bytes">The bytes it transferred.</param>
        /// <returns>Whether it completed; false if it must wait.</returns>
        private bool TryPerformPipeIo(IoOperation operation, out uint status, out uint bytes) {
            PipeEndObject end = (PipeEndObject)operation.Target;
            PipeInstance pipe = end.Instance;
            status = STATUS_SUCCESS;
            bytes = 0;

            if (end.Detached) {
                status = STATUS_PIPE_DISCONNECTED;
                return true;
            }

            switch (operation.Kind) {
                case IoKind.Connect:
                    status = pipe.State switch {
                        PipeState.Connected => STATUS_SUCCESS,
                        PipeState.ClientClosed => STATUS_PIPE_CLOSING,
                        PipeState.Disconnected => STATUS_PIPE_DISCONNECTED,
                        _ => STATUS_PENDING,
                    };

                    return status != STATUS_PENDING;

                case IoKind.Read: {
                    PipeBuffer incoming = end.Incoming;

                    if (!incoming.HasData) {
                        status = GetReadState(end);
                        return status != STATUS_PENDING;
                    }

                    if (!memory.TryGetRange(operation.Buffer, operation.Length, MemoryAccessKind.Write, out GuestRange range)) {
                        status = STATUS_ACCESS_VIOLATION;
                        return true;
                    }

                    long before = incoming.Count;
                    bool more = false;
                    int read = end.MessageRead ? incoming.ReadMessage(range, out more) : incoming.Read(range);
                    Namespace.PipeBytes -= before - incoming.Count;
                    bytes = (uint)read;
                    status = more ? STATUS_BUFFER_OVERFLOW : STATUS_SUCCESS;
                    return true;
                }

                default: {
                    status = GetWriteState(end);

                    if (status != STATUS_PENDING)
                        return true;

                    PipeBuffer outgoing = end.Outgoing;
                    uint length = operation.Length;
                    status = STATUS_SUCCESS;

                    if (length == 0) {
                        // A message pipe carries empty messages; a byte pipe has nothing to carry.
                        if (pipe.MessageType)
                            outgoing.Write(Array.Empty<byte>());

                        return true;
                    }

                    bool fits = outgoing.Count == 0 || outgoing.Count + length <= outgoing.Capacity;
                    bool budget = Namespace.PipeBytes == 0 || Namespace.PipeBytes + length <= MaxPipeBytes;

                    if (!fits || !budget)
                        return false;

                    if (!memory.TryGetRange(operation.Buffer, length, MemoryAccessKind.Read, out GuestRange range)) {
                        status = STATUS_ACCESS_VIOLATION;
                        return true;
                    }

                    byte[] data = new byte[length];
                    int offset = 0;

                    foreach (Span<byte> part in range) {
                        part.CopyTo(data.AsSpan(offset));
                        offset += part.Length;
                    }

                    outgoing.Write(data);
                    Namespace.PipeBytes += length;
                    bytes = length;
                    return true;
                }
            }
        }

        /// <summary>
        /// What a read finds on an end with nothing to read: STATUS_PENDING if it should wait
        /// for data, or the error it fails with.
        /// </summary>
        private static uint GetReadState(PipeEndObject end) {
            PipeState state = end.Instance.State;

            if (end.IsServer) {
                return state switch {
                    PipeState.Connected => STATUS_PENDING,
                    PipeState.Listening => STATUS_PIPE_LISTENING,
                    PipeState.ClientClosed => STATUS_PIPE_BROKEN,
                    _ => STATUS_PIPE_DISCONNECTED,
                };
            }

            return state == PipeState.Connected ? STATUS_PENDING : STATUS_PIPE_BROKEN;
        }

        /// <summary>
        /// Whether an end can write: STATUS_PENDING if so (the data goes in when it fits),
        /// or the error it fails with.
        /// </summary>
        private static uint GetWriteState(PipeEndObject end) {
            PipeState state = end.Instance.State;

            if (end.IsServer) {
                return state switch {
                    PipeState.Connected => STATUS_PENDING,
                    PipeState.Listening => STATUS_PIPE_LISTENING,
                    PipeState.ClientClosed => STATUS_PIPE_CLOSING,
                    _ => STATUS_PIPE_DISCONNECTED,
                };
            }

            return state switch {
                PipeState.Connected => STATUS_PENDING,
                PipeState.ServerClosed => STATUS_PIPE_CLOSING,
                _ => STATUS_PIPE_DISCONNECTED,
            };
        }

        /// <summary>
        /// Completes a pipe's pending operations that can complete now, in order: a read that
        /// makes room lets a write go on, which lets a read go on, and so on. Behind an
        /// operation that must still wait, the later ones of its kind on its end wait too.
        /// </summary>
        private void ProgressPipe(PipeInstance pipe) {
            bool progressed = true;

            while (progressed) {
                progressed = false;
                HashSet<(KernelObject, IoKind)> waiting = new();

                foreach (IoOperation operation in Namespace.PendingIo.ToArray()) {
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
        /// A pipe end's last handle closed: its pending operations are cancelled, what it
        /// would have read is dropped, and the other end sees the pipe broken. A server end
        /// takes its instance out of the pipe's name.
        /// </summary>
        private void OnPipeEndClosed(PipeEndObject end) {
            PipeInstance pipe = end.Instance;
            CancelPendingIo(o => o.Target == end);
            Namespace.PipeBytes -= end.Incoming.Clear();

            if (end.IsServer) {
                pipe.Server = null;
                pipe.State = PipeState.ServerClosed;

                if (pipe.Family is NamedPipe family) {
                    family.Instances.Remove(pipe);

                    if (family.Instances.Count == 0 && Namespace.Pipes.TryGetValue(family.Name, out NamedPipe? current) && current == family)
                        Namespace.Pipes.Remove(family.Name);
                }

                // Nobody will read what the client wrote.
                if (pipe.Client is null)
                    Namespace.PipeBytes -= pipe.ToClient.Clear();
            } else if (!end.Detached && pipe.Client == end) {
                pipe.Client = null;

                if (pipe.State == PipeState.Connected)
                    pipe.State = PipeState.ClientClosed;
                else if (pipe.State == PipeState.ServerClosed)
                    Namespace.PipeBytes -= pipe.ToServer.Clear();
            }

            ProgressPipe(pipe);
            waits.Notify();
        }

        /// <summary>
        /// Cancels the pending operations that match, completing them with an NTSTATUS.
        /// </summary>
        private void CancelPendingIo(Predicate<IoOperation> match, uint status) {
            foreach (IoOperation operation in Namespace.PendingIo.FindAll(match))
                operation.Owner.CompleteOperation(operation, status, 0);
        }

        /// <summary>
        /// Gets a pipe's name from a path: what follows <c>\\.\pipe\</c>.
        /// </summary>
        private static bool TryParsePipeName(string path, [NotNullWhen(true)] out string? name) {
            name = null;

            if (!IsPipePath(path) || path.Length == PipePrefix.Length || path.Length - PipePrefix.Length > MaxPipeNameLength)
                return false;

            name = path.Substring(PipePrefix.Length);
            return true;
        }

        /// <summary>
        /// Whether a path names a pipe.
        /// </summary>
        private static bool IsPipePath(string path) => path.StartsWith(PipePrefix, StringComparison.OrdinalIgnoreCase);

        private static int GetPipeBufferSize(uint requested) => (int)Math.Clamp(requested, MinPipeBuffer, MaxPipeBuffer);
    }
}
