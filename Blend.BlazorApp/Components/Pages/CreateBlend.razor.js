import { show as showDialog, close as closeDialog } from "./Buyers.razor.js";

const duration = 220;

function shouldAnimate(dialog) {
    return dialog.classList.contains("blend-editor-drawer") && !window.matchMedia("(prefers-reduced-motion: reduce)").matches;
}

const listHandlers = new WeakMap();

export function initializeList(page) {
    if (listHandlers.has(page)) return;
    const onToggle = event => {
        const card = event.target;
        if (!(card instanceof HTMLElement) || !card.classList.contains("line-list-info__card") || event.newState !== "open") return;
        const trigger = page.querySelector(`[popovertarget="${CSS.escape(card.id)}"]`);
        if (!trigger) return;
        const anchor = trigger.getBoundingClientRect();
        const bounds = card.getBoundingClientRect();
        const above = anchor.bottom + 10 + bounds.height > window.innerHeight && anchor.top >= bounds.height + 10;
        card.classList.toggle("above", above);
        card.style.left = `${Math.max(8, Math.min(anchor.right - bounds.width, window.innerWidth - bounds.width - 8))}px`;
        card.style.top = `${above ? anchor.top - bounds.height - 10 : Math.min(anchor.bottom + 10, window.innerHeight - bounds.height - 8)}px`;
    };
    const dismiss = event => {
        for (const card of page.querySelectorAll(".line-list-info__card:popover-open")) {
            if (!(event.target instanceof Node) || !card.contains(event.target)) card.hidePopover();
        }
    };
    page.addEventListener("toggle", onToggle, true);
    window.addEventListener("scroll", dismiss, true);
    window.addEventListener("resize", dismiss);
    listHandlers.set(page, { onToggle, dismiss });
}

export function disposeList(page) {
    const handlers = listHandlers.get(page);
    if (!handlers) return;
    page.removeEventListener("toggle", handlers.onToggle, true);
    window.removeEventListener("scroll", handlers.dismiss, true);
    window.removeEventListener("resize", handlers.dismiss);
    listHandlers.delete(page);
}

export function showMorePopup(popup, callback, generation) {
    const trigger = popup.parentElement.querySelector(".blend-more__toggle");
    const listeners = new AbortController();
    const position = () => {
        const anchor = trigger.getBoundingClientRect();
        const bounds = popup.getBoundingClientRect();
        const left = Math.max(8, Math.min(anchor.right - bounds.width, window.innerWidth - bounds.width - 8));
        const top = Math.max(8, Math.min(anchor.top - bounds.height - 8, window.innerHeight - bounds.height - 8));
        popup.style.left = `${left}px`;
        popup.style.top = `${top}px`;
    };
    const observer = new MutationObserver(() => {
        if (!popup.isConnected) { listeners.abort(); observer.disconnect(); }
    });
    popup.addEventListener("toggle", event => {
        if (event.newState === "closed") {
            listeners.abort();
            observer.disconnect();
            callback.invokeMethodAsync("MorePopupClosedAsync", generation).catch(error => console.error("Unable to close blend actions popup", error));
        }
    }, { signal: listeners.signal });
    window.addEventListener("resize", position, { signal: listeners.signal });
    window.addEventListener("scroll", position, { capture: true, passive: true, signal: listeners.signal });
    observer.observe(document.body, { childList: true, subtree: true });
    try {
        popup.showPopover();
        position();
    } catch (error) {
        listeners.abort();
        observer.disconnect();
        throw error;
    }
}

export function show(dialog, callback, cancelMethod) {
    const wasOpen = dialog.open;
    showDialog(dialog, callback, cancelMethod);
    if (!wasOpen && shouldAnimate(dialog)) {
        dialog.animate([{ transform: "translateX(100%)" }, { transform: "translateX(0)" }], { duration, easing: "ease-out" });
    }
}

export function focusStraightAllocation(dialog, inputId) {
    const input = dialog.querySelector(`#${inputId}`);
    if (!(input instanceof HTMLInputElement) || input.disabled) throw new Error("The allocation input is unavailable.");
    input.focus();
    input.select();
}

export async function close(dialog) {
    if (dialog.open && shouldAnimate(dialog)) {
        const animation = dialog.animate([{ transform: "translateX(0)" }, { transform: "translateX(100%)" }], { duration, easing: "ease-in", fill: "forwards" });
        await animation.finished;
        closeDialog(dialog);
        animation.cancel();
    } else {
        closeDialog(dialog);
    }
}

let storesPrintCleanup;

export function disposeStoresPrint() {
    storesPrintCleanup?.();
}

export async function printStoresInstructions(company, blendNo, instructions) {
    disposeStoresPrint();
    const frame = document.createElement("iframe");
    frame.title = "Stores Instructions print view";
    frame.style.cssText = "position:fixed;width:0;height:0;border:0;left:-10000px;top:0";
    let timer;
    const cleanup = () => {
        clearTimeout(timer);
        frame.remove();
        if (storesPrintCleanup === cleanup) storesPrintCleanup = undefined;
    };
    storesPrintCleanup = cleanup;
    try {
        await new Promise((resolve, reject) => {
            frame.onload = resolve;
            frame.onerror = () => reject(new Error("The print view could not be loaded."));
            timer = setTimeout(() => reject(new Error("The print view took too long to load.")), 10000);
            frame.srcdoc = "<!doctype html><html><head><title>Stores Instructions</title></head><body></body></html>";
            document.body.append(frame);
        });
        clearTimeout(timer);
        const printWindow = frame.contentWindow;
        const doc = frame.contentDocument;
        if (!printWindow || !doc) throw new Error("The print view is unavailable.");
        const style = doc.createElement("style");
        style.textContent = "@page{size:A4;margin:20mm}body{font:10pt Arial,sans-serif;color:#111}h1{font-size:15pt;margin:0 0 12pt}h2{font-size:13pt;margin:0 0 8pt}p{margin:0 0 12pt}.instruction{white-space:pre-wrap;overflow-wrap:anywhere;margin:0 0 8pt}";
        doc.head.append(style);
        for (const [tag, text] of [["h1", company], ["h2", "Stores Instructions"], ["p", `Blend no: ${blendNo}`]]) {
            const element = doc.createElement(tag);
            element.textContent = text;
            doc.body.append(element);
        }
        for (const instruction of instructions) {
            const element = doc.createElement("p");
            element.className = "instruction";
            element.textContent = instruction;
            doc.body.append(element);
        }
        printWindow.addEventListener("afterprint", cleanup, { once: true });
        timer = setTimeout(cleanup, 600000);
        printWindow.focus();
        printWindow.print();
    } catch (error) {
        cleanup();
        throw error;
    }
}

export function downloadFile(fileName, contentType, bytes) {
    const url = URL.createObjectURL(new Blob([bytes], { type: contentType }));
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    document.body.append(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 600000);
}
