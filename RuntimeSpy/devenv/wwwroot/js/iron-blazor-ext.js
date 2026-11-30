function FepelBz(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) {
        e.className = cls;
    }
    if (text != null) {
        e.textContent = text;
    }
    return DotNet.createJSObjectReference(e);
}
