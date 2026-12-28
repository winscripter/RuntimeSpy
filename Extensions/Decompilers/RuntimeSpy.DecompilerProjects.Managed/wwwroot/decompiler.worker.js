// Copyright (C) 2023-2026, RuntimeSpy
//
//  This file is part of RuntimeSpy, licensed under the GNU GPL v3 or later.
//
// The decompiler worker: loads the .NET runtime a second time, without starting the IDE in it, and calls
// DecompilerWorker.cs. decompiler.js talks to it.

let api = null;

async function load(dotnetUrl) {
    const start = performance.now();
    const { dotnet } = await import(dotnetUrl);
    // If .NET fails while it starts, create() may never complete, but these are called.
    let fail;
    const failed = new Promise(function (resolve, reject) { fail = reject; });
    failed.catch(function () { });
    // Without debugging, so it does not load the PDBs of the IDE.
    const runtime = await Promise.race([failed, dotnet
        .withConfig({ debugLevel: 0 })
        .withModuleConfig({
            onAbort: function (reason) { fail(new Error(".NET stopped: " + messageOf(reason))); },
            onExit: function (code) { fail(new Error(".NET exited with code " + code)); }
        })
        .create()]);
    const exports = await Promise.race([failed, runtime.getAssemblyExports("RuntimeSpy.DecompilerProjects.Managed.dll")]);
    console.log("Decompiler worker: .NET started in " + Math.round(performance.now() - start) + " ms");
    return exports.RuntimeSpy.DecompilerProjects.Managed.Decompilation.DecompilerWorker;
}

// Not self.onmessage: dotnet.js takes a worker that has it for one of the runtime's own threads, and then create()
// waits forever for the main thread.
self.addEventListener("message", async function (e) {
    const { id, name, args, dotnetUrl } = e.data;
    let decompiler;
    try {
        api ??= load(dotnetUrl);
        decompiler = await api;
    } catch (error) {
        self.postMessage({ id: id, fatal: "The decompiler could not be loaded: " + messageOf(error) });
        return;
    }
    if (name === "Load") {
        self.postMessage({ id: id, reply: {} });
        return;
    }
    try {
        const start = performance.now();
        const text = decompiler[name](...args);
        console.log("Decompiler worker: " + name + " took " + Math.round(performance.now() - start) + " ms");
        self.postMessage({ id: id, reply: { text: text } });
    } catch (error) {
        self.postMessage({ id: id, reply: { error: messageOf(error) } });
    }
});

function messageOf(error) {
    return (error && error.message) || String(error);
}
