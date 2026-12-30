function DomSetId(e, id) {
    e.id = id;
}

// Downloads bytes from .NET (a Uint8Array) to the host as a file.
function DomDownloadFile(fileName, bytes, mimeType) {
    var blob = new Blob([bytes], { type: mimeType || "application/octet-stream" });
    var url = URL.createObjectURL(blob);
    var a = document.createElement("a");
    a.href = url;
    a.download = fileName;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(function () { URL.revokeObjectURL(url); }, 10000);
}

// Focuses a text input and selects its first `end` characters (all of it when end < 0).
function DomFocusAndSelect(el, end) {
    if (!el) {
        return;
    }
    el.focus();
    el.setSelectionRange(0, end < 0 ? el.value.length : end);
}

// Scrolls the child of `container` with data-index="index" into view.
function DomScrollChildIntoView(container, index) {
    if (!container) {
        return;
    }
    var child = container.querySelector('[data-index="' + index + '"]');
    if (child) {
        child.scrollIntoView({ block: "nearest" });
    }
}

function DomClick(el) {
    if (el) {
        el.click();
    }
}

// Drag and drop onto elements with one of these attributes:
//   data-fe-file-drop       files from the user's computer
//   data-fe-storage-drop    items of the file explorer
// Blazor sees the drop event itself. It only carries the names of files, so their contents follow in the change
// event of the <InputFile data-fe-dropped-files> inside the closest element with data-fe-drop-root.
var DOM_STORAGE_TYPE = "application/x-runtimespy-storage";

(function () {
    var over = null;

    function setOver(zone) {
        if (over && over !== zone) {
            over.classList.remove("fe-drop-over");
        }
        over = zone;
        if (zone) {
            zone.classList.add("fe-drop-over");
        }
    }

    function has(e, type) {
        return !!e.dataTransfer && Array.from(e.dataTransfer.types).indexOf(type) >= 0;
    }

    function closest(e, selector) {
        var el = e.target.closest ? e.target : e.target.parentElement;
        return el && el.closest(selector);
    }

    document.addEventListener("dragover", function (e) {
        var files = has(e, "Files");
        if (files && closest(e, "input[type=file]")) {
            setOver(null);
            return;     // the browser handles these
        }
        var zone = files ? closest(e, "[data-fe-file-drop]")
            : has(e, DOM_STORAGE_TYPE) ? closest(e, "[data-fe-storage-drop]") : null;
        setOver(zone);
        if (files || zone) {
            // Otherwise, the browser would leave the IDE and open the file.
            e.preventDefault();
            e.dataTransfer.dropEffect = zone ? "copy" : "none";
        }
    }, true);

    document.addEventListener("dragleave", function (e) {
        if (!e.relatedTarget) {
            setOver(null);      // left the page
        }
    }, true);

    document.addEventListener("dragend", function () { setOver(null); }, true);

    document.addEventListener("drop", function (e) {
        setOver(null);
        if (!has(e, "Files")) {
            if (has(e, DOM_STORAGE_TYPE)) {
                e.preventDefault();
            }
            return;
        }
        if (closest(e, "input[type=file]")) {
            return;
        }
        e.preventDefault();
        var root = closest(e, "[data-fe-file-drop]") && closest(e, "[data-fe-drop-root]");
        var input = root && root.querySelector("input[data-fe-dropped-files]");
        if (!input) {
            return;
        }
        // Folders look like files that cannot be read. Everything has to be read before this event ends.
        var kept = new DataTransfer();
        Array.from(e.dataTransfer.items).forEach(function (item) {
            var entry = item.kind === "file" && item.webkitGetAsEntry ? item.webkitGetAsEntry() : null;
            var file = item.kind === "file" && !(entry && entry.isDirectory) ? item.getAsFile() : null;
            if (file) {
                kept.items.add(file);
            }
        });
        // After Blazor got the drop event, which says where the files go.
        setTimeout(function () {
            input.files = kept.files;
            input.dispatchEvent(new Event("change"));
        }, 0);
    }, true);
})();

// Keyboard setup of the file explorer. Blazor cannot decide per key whether to prevent
// the browser's default, so this native listener does it before Blazor sees the event:
// F5 must not reload the page, Alt+Left must not navigate back, Ctrl+A must not select
// the page text, arrows must not scroll while they move the selection.
function DomInitExplorer(root) {
    if (!root || root.feExplorerInit) {
        return;
    }
    root.feExplorerInit = true;
    var always = ["F5", "Alt+ArrowLeft", "Alt+ArrowRight", "Alt+ArrowUp"];
    var outsideInputs = ["Ctrl+A", "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Home", "End", "PageUp", "PageDown", "Backspace", " ", "Enter"];
    root.addEventListener("keydown", function (e) {
        var k = (e.ctrlKey ? "Ctrl+" : "") + (e.altKey ? "Alt+" : "") + (e.shiftKey ? "Shift+" : "") + (e.key.length === 1 ? e.key.toUpperCase() : e.key);
        var inInput = e.target.closest && e.target.closest("input, textarea");
        if (always.indexOf(k) >= 0 || (!inInput && outsideInputs.indexOf(k.replace("Shift+", "")) >= 0)) {
            e.preventDefault();
        }
    });
    // Firefox only starts a drag when the drag carries data.
    root.addEventListener("dragstart", function (e) {
        if (e.dataTransfer) {
            e.dataTransfer.setData("text/plain", "");
            e.dataTransfer.setData(DOM_STORAGE_TYPE, "1");
            e.dataTransfer.effectAllowed = "copyMove";
        }
    });
}
