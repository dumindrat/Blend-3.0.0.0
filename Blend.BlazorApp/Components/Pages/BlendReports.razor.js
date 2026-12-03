export { showPdf, disposePdfViewer } from "../../js/pdf-report-viewer.js";

export function downloadExcel(blendNo, bytes) {
    const url = URL.createObjectURL(new Blob([bytes], { type: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" }));
    const link = document.createElement("a");
    link.href = url;
    link.download = `blend-sheet-${String(blendNo ?? "report").replace(/[^A-Za-z0-9_-]+/g, "-")}.xlsx`;
    document.body.append(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 600000);
}
