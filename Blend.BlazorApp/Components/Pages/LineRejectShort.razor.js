import { show as showDrawer, close as closeDrawer, focusStraightAllocation, initializeList, disposeList } from "./CreateBlend.razor.js";

const outsideHandlers = new WeakMap();

export { focusStraightAllocation, initializeList, disposeList };

export function show(dialog, callback, cancelMethod) {
    showDrawer(dialog, callback, cancelMethod);
    if (outsideHandlers.has(dialog)) return;

    const onPointerDown = event => {
        const details = dialog.querySelector("details.line-adjust-info[open]");
        if (details && !details.contains(event.target)) details.open = false;
    };
    document.addEventListener("pointerdown", onPointerDown);
    outsideHandlers.set(dialog, onPointerDown);
}

export function dispose(dialog) {
    const handler = outsideHandlers.get(dialog);
    if (handler) {
        document.removeEventListener("pointerdown", handler);
        outsideHandlers.delete(dialog);
    }
}

export async function close(dialog) {
    dispose(dialog);
    await closeDrawer(dialog);
}
