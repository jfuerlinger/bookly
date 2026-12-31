const retryInterval = 10_000;

const status = document.getElementById("components-reconnect-modal");
let retryTimer;
let retrying = false;
let focused;

status.addEventListener("components-reconnect-state-changed", ({ detail: { state } }) => {
    switch (state) {
        case "show":
            showDisconnected();
            break;
        case "hide":
            showConnected();
            break;
        case "rejected":
            location.reload();
            break;
        case "failed":
        case "paused":
        case "resume-failed":
            // Blazor stops trying here and expects a button. Nobody should have to press one, so go on quietly.
            retryTimer ??= setInterval(retry, retryInterval);
            break;
    }
});

window.addEventListener("online", retryNow);
document.addEventListener("visibilitychange", retryNow);

function showDisconnected() {
    if (document.documentElement.classList.contains("is-reconnecting"))
        return;
    document.documentElement.classList.add("is-reconnecting");
    status.textContent = "Verbindung wird wiederhergestellt …";
    // Without a connection every input would be lost silently
    focused = document.activeElement;
    for (const area of document.querySelectorAll("body > header, body > main"))
        area.inert = true;
}

function showConnected() {
    clearInterval(retryTimer);
    retryTimer = undefined;
    document.documentElement.classList.remove("is-reconnecting");
    status.textContent = "";
    for (const area of document.querySelectorAll("body > [inert]"))
        area.inert = false;
    if (focused?.isConnected && document.activeElement === document.body)
        focused.focus({ preventScroll: true });
    focused = undefined;
}

function retryNow() {
    if (retryTimer)
        retry();
}

async function retry() {
    if (retrying || document.visibilityState !== "visible")
        return;
    retrying = true;
    try {
        // false: the server answered but no longer knows this page, an exception: the server is out of reach
        if (await Blazor.reconnect())
            return;
        if (await Blazor.resumeCircuit())
            showConnected();
        else
            location.reload();
    } catch {
        // The timer tries again
    } finally {
        retrying = false;
    }
}
