/**
 * Given the iframe HTML element, stops the webpage inside of it that's currently being loaded.
 * @param {any} iframe The iframe element
 */
export function abortIframe(iframe) {
    iframe.contentWindow.stop();
}

export function isntHTTPS() {
    return window.location.protocol !== "https:";
}
