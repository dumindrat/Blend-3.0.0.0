(() => {
    if (window.parent !== window && document.body.classList.contains("account-popup-content")) {
        if (document.body.dataset.accountPopupCompleted === "true") {
            window.parent.postMessage({ type: "account-popup-completed" }, window.location.origin);
            return;
        }
        document.addEventListener("click", event => {
            if (event.target.closest("[data-account-popup-cancel]"))
                window.parent.postMessage({ type: "account-popup-cancel" }, window.location.origin);
        });
        document.addEventListener("keydown", event => {
            if (event.key === "Escape") {
                event.preventDefault();
                window.parent.postMessage({ type: "account-popup-cancel" }, window.location.origin);
            }
        });
        return;
    }

    let active;
    document.addEventListener("click", event => {
        const link = event.target.closest("a[data-account-popup]");
        if (!link || event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        if (active) return;
        const menu = link.closest("details.profile-menu");
        if (menu) menu.open = false;
        const dialog = document.createElement("dialog");
        dialog.className = "account-popup";
        dialog.setAttribute("aria-label", link.dataset.accountPopup);
        const header = document.createElement("div");
        header.className = "account-popup__header";
        const title = document.createElement("h2");
        title.textContent = link.dataset.accountPopup;
        const close = document.createElement("button");
        close.type = "button";
        close.className = "account-popup__close";
        close.setAttribute("aria-label", "Close account settings");
        close.textContent = "\u00d7";
        close.addEventListener("click", () => dialog.close());
        header.append(title, close);
        const frame = document.createElement("iframe");
        frame.className = "account-popup__frame";
        frame.title = link.dataset.accountPopup;
        const url = new URL(link.href, window.location.href);
        url.searchParams.set("modal", "true");
        dialog.append(header, frame);
        dialog.addEventListener("close", () => {
            frame.removeAttribute("src");
            dialog.remove();
            active = undefined;
            if (menu) menu.querySelector("summary").focus();
            else link.focus();
        }, { once: true });
        document.body.append(dialog);
        try {
            dialog.showModal();
            active = { dialog, frame, company: url.pathname.toLowerCase() === "/account/workingcompany" };
            frame.src = url.href;
            close.focus();
        } catch (error) {
            dialog.remove();
            console.error(error);
            window.location.assign(link.href);
        }
    }, true);
    window.addEventListener("message", event => {
        if (!active || event.origin !== window.location.origin || event.source !== active.frame.contentWindow) return;
        if (event.data?.type === "account-popup-cancel") active.dialog.close();
        if (event.data?.type === "account-popup-completed") {
            if (active.company) window.location.assign("/");
            else window.location.reload();
        }
    });
})();
