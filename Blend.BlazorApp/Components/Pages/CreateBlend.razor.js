import { show as showDialog, close as closeDialog } from "./Buyers.razor.js";

const duration = 220;

function shouldAnimate(dialog) {
    return dialog.classList.contains("blend-editor-drawer") && !window.matchMedia("(prefers-reduced-motion: reduce)").matches;
}

export function show(dialog, callback, cancelMethod) {
    const wasOpen = dialog.open;
    showDialog(dialog, callback, cancelMethod);
    if (!wasOpen && shouldAnimate(dialog)) {
        dialog.animate([{ transform: "translateX(100%)" }, { transform: "translateX(0)" }], { duration, easing: "ease-out" });
    }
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
