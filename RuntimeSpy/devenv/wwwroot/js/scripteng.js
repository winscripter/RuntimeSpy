
// Status flag that the scripting engine was initted.
let g_scriptingEngineWasInitialized = false;


function InitializeScriptingEngine() {
    if (g_scriptingEngineWasInitialized)
        throw new Error("Scripting engine was already initialized");
    g_scriptingEngineWasInitialized = true;

    window.dev = {
        features: {},
        system: {},
        debug: {}
    };
}
