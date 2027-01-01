const form = document.querySelector("#merge-form");
const fileInputs = [document.querySelector("#backup-file-1"), document.querySelector("#backup-file-2")];
const fileList = document.querySelector("#selected-files");
const mergeButton = document.querySelector("#merge-button");
const resetButton = document.querySelector("#reset-button");
const statusMessage = document.querySelector("#status");
const progressContainer = document.querySelector("#merge-progress");
const progressBar = document.querySelector("#progress-bar");
const progressLabel = document.querySelector("#progress-label");
const maximumFileBytes = 512 * 1024 * 1024;
let isMerging = false;

function setStatus(message, isError = false) {
    statusMessage.textContent = message;
    statusMessage.dataset.kind = isError ? "error" : "info";
}

function updateSelection() {
    const files = fileInputs.map(input => input.files?.[0] ?? null);
    fileList.replaceChildren();

    files.forEach((file, index) => {
        if (!file) return;
        const item = document.createElement("li");
        const size = `${(file.size / (1024 * 1024)).toFixed(1)} MiB`;
        item.textContent = `Backup file ${index + 1}: ${file.name} (${size})`;
        fileList.append(item);
    });

    const invalidFile = files.some(file => file && !file.name.toLowerCase().endsWith(".jwlibrary"));
    const oversizedFile = files.some(file => file && file.size > maximumFileBytes);
    const noFilesSelected = files.every(file => !file);
    const bothFilesSelected = files.every(Boolean);
    mergeButton.disabled = isMerging || !bothFilesSelected || invalidFile || oversizedFile;
    resetButton.disabled = isMerging;

    if (noFilesSelected) {
        setStatus("");
    } else if (invalidFile) {
        setStatus("Both files must have a .jwlibrary extension.", true);
    } else if (oversizedFile) {
        setStatus("Each backup file must be no larger than 512 MiB.", true);
    } else if (bothFilesSelected) {
        setStatus("Ready to merge.");
    } else {
        setStatus("Choose one backup file in each selector.");
    }
}

fileInputs.forEach(input => input.addEventListener("change", updateSelection));
form.addEventListener("reset", () => {
    if (isMerging) return;
    progressContainer.hidden = true;
    progressBar.value = 0;
    progressBar.setAttribute("aria-label", "Upload progress");
    progressLabel.textContent = "";
    window.setTimeout(updateSelection, 0);
});

form.addEventListener("submit", event => {
    event.preventDefault();
    const files = fileInputs.map(input => input.files?.[0] ?? null);
    if (!files.every(Boolean) || files.some(file => file.size > maximumFileBytes || !file.name.toLowerCase().endsWith(".jwlibrary"))) {
        updateSelection();
        return;
    }

    isMerging = true;
    updateSelection();
    progressContainer.hidden = false;
    progressBar.value = 0;
    progressBar.setAttribute("aria-label", "Upload progress");
    progressLabel.textContent = "Uploading backups: 0%";
    setStatus("Uploading backups. Keep this page open until the download starts.");

    const body = new FormData();
    files.forEach(file => body.append("files", file, file.name));

    const token = form.querySelector('input[name="__RequestVerificationToken"]').value;
    const request = new XMLHttpRequest();
    request.open("POST", form.action);
    request.responseType = "blob";
    request.withCredentials = true;
    request.setRequestHeader("RequestVerificationToken", token);

    request.upload.addEventListener("progress", event => {
        if (!event.lengthComputable) return;
        const percent = Math.round((event.loaded / event.total) * 100);
        progressBar.value = percent;
        progressLabel.textContent = `Uploading backups: ${percent}%`;
    });

    request.upload.addEventListener("load", () => {
        progressBar.removeAttribute("value");
        progressBar.setAttribute("aria-label", "Merging backups");
        progressLabel.textContent = "Upload complete. Merging backups…";
        setStatus("Merging backups. Large backups may take a few minutes.");
    });

    request.addEventListener("load", async () => {
        let finalMessage;
        let finalMessageIsError = false;
        try {
            if (request.status < 200 || request.status >= 300) {
                let message = `Merge failed (${request.status}).`;
                if (request.response instanceof Blob) {
                    try {
                        const result = JSON.parse(await request.response.text());
                        if (result.error) message = result.error;
                    } catch {
                        // Keep the generic status message when the server returns a non-JSON error page.
                    }
                }
                throw new Error(message);
            }

            const download = URL.createObjectURL(request.response);
            const link = document.createElement("a");
            link.href = download;
            link.download = "JWLMerge.jwlibrary";
            document.body.append(link);
            link.click();
            link.remove();
            window.setTimeout(() => URL.revokeObjectURL(download), 60_000);
            progressContainer.hidden = true;
            finalMessage = "Merge complete. Your download should begin shortly.";
        } catch (error) {
            progressContainer.hidden = true;
            finalMessage = error instanceof Error ? error.message : "The merge failed. Please try again.";
            finalMessageIsError = true;
        } finally {
            isMerging = false;
            updateSelection();
            setStatus(finalMessage, finalMessageIsError);
        }
    });

    request.addEventListener("error", () => {
        progressContainer.hidden = true;
        isMerging = false;
        updateSelection();
        setStatus("The upload or merge failed because of a network error. Please try again.", true);
    });

    request.addEventListener("abort", () => {
        progressContainer.hidden = true;
        isMerging = false;
        updateSelection();
        setStatus("The upload was cancelled.", true);
    });

    request.send(body);
});

updateSelection();
