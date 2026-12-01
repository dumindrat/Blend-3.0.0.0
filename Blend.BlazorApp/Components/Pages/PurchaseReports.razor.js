export { showPdf, disposePdfViewer } from "../../js/pdf-report-viewer.js";

export function bindGenerate(button, outputSelect, callback, generateMethod) {
    let pending = false;
    button.addEventListener("click", async () => {
        if (button.disabled || pending) return;
        const output = outputSelect.value;
        if (output !== "pdf" && output !== "excel") return;
        pending = true;
        try {
            await callback.invokeMethodAsync(generateMethod, 0, output);
        } catch (error) {
            console.error(error);
            alert("The report could not be generated. Please try again.");
        } finally {
            pending = false;
        }
    });
}

export function downloadExcel(saleId, bytes, reportName = "sales-summary") {
    const url = URL.createObjectURL(new Blob([bytes], { type: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" }));
    const link = document.createElement("a");
    link.href = url;
    link.download = `${reportName}-${saleId}.xlsx`;
    document.body.append(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 600000);
}
