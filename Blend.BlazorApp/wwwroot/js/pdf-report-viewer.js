let activeViewer;

export function showPdf(bytes, title) {
    if (navigator.pdfViewerEnabled === false) {
        throw new Error("This browser does not support embedded PDF viewing.");
    }
    disposePdfViewer();
    const dialog = document.createElement("dialog");
    dialog.className = "pdf-report-viewer";
    dialog.setAttribute("aria-label", title);

    const header = document.createElement("div");
    header.className = "pdf-report-viewer__header";
    const heading = document.createElement("h2");
    heading.textContent = title;
    const close = document.createElement("button");
    close.type = "button";
    close.className = "pdf-report-viewer__close";
    close.setAttribute("aria-label", "Close PDF viewer");
    close.textContent = "\u00d7";
    close.addEventListener("click", () => dialog.close());
    header.append(heading, close);

    const help = document.createElement("p");
    help.className = "pdf-report-viewer__help";
    help.textContent = "Use the PDF toolbar to print and zoom. To find text, click the document and press Ctrl+F (or Command+F on Mac).";
    const frame = document.createElement("iframe");
    frame.className = "pdf-report-viewer__frame";
    frame.title = title;
    const url = URL.createObjectURL(new Blob([bytes], { type: "application/pdf" }));
    frame.src = url;
    dialog.append(header, help, frame);
    let cleaned = false;
    const cleanup = () => {
        if (cleaned) return;
        cleaned = true;
        frame.removeAttribute("src");
        URL.revokeObjectURL(url);
        dialog.remove();
        if (activeViewer && activeViewer.dialog === dialog) activeViewer = undefined;
    };
    dialog.addEventListener("close", cleanup, { once: true });
    try {
        document.body.append(dialog);
        dialog.showModal();
        activeViewer = { dialog, cleanup };
        close.focus();
    } catch (error) {
        cleanup();
        throw error;
    }
}

export function disposePdfViewer() {
    if (!activeViewer) return;
    const viewer = activeViewer;
    viewer.dialog.close();
    viewer.cleanup();
}
