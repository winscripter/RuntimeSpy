// Reads a file the user picked piece by piece, so a large one does not have to fit in memory. BlobStream.cs uses it.
export function open(input) {
    const file = input.files[0];
    input.value = "";       // so that picking the same file again raises "change"
    return {
        name: function () { return file.name; },
        size: function () { return file.size; },
        read: async function (start, end) { return new Uint8Array(await file.slice(start, end).arrayBuffer()); }
    };
}
