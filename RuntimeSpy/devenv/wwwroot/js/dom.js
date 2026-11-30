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
            e.dataTransfer.effectAllowed = "copyMove";
        }
    });
}
