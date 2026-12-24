const pdfJsVersion = "5.4.530";
const pdfJsBaseUrl = `https://cdn.jsdelivr.net/npm/pdfjs-dist@${pdfJsVersion}/build`;
const root = document.getElementById("digitalReader");

if (root) {
    const status = root.querySelector("[data-reader-status]");
    const fallback = root.querySelector("[data-reader-fallback]");
    const nativePdf = root.querySelector("[data-native-pdf]");
    const stage = root.querySelector("[data-reader-stage]");
    const canvas = root.querySelector("[data-pdf-canvas]");
    const pageInput = root.querySelector("[data-page-input]");
    const pageCount = root.querySelector("[data-page-count]");
    const currentPageLabel = root.querySelector("[data-current-page-label]");
    const totalPagesLabel = root.querySelector("[data-total-pages-label]");
    const progressBar = root.querySelector("[data-progress-bar]");
    const zoomReadout = root.querySelector("[data-zoom-readout]");
    const searchInput = root.querySelector("[data-search-input]");
    const prevButton = root.querySelector('[data-action="previous"]');
    const nextButton = root.querySelector('[data-action="next"]');
    const fitWidthButton = root.querySelector('[data-action="fit-width"]');
    const fitPageButton = root.querySelector('[data-action="fit-page"]');
    const fullscreenButton = root.querySelector('[data-action="fullscreen"]');
    const context = canvas.getContext("2d", { alpha: false });
    let pdfDocument;
    let currentPage = Number.parseInt(root.dataset.resumePage, 10) || 1;
    let zoom = 1;
    let fitMode = "width";
    let renderTask;
    let progressTimer;

    const setStatus = message => {
        status.textContent = message || "";
    };

    const updateReaderIndicators = () => {
        if (currentPageLabel) currentPageLabel.textContent = String(currentPage);
        if (zoomReadout) zoomReadout.textContent = `${Math.round(zoom * 100)}%`;
        fitWidthButton?.classList.toggle("is-active", fitMode === "width");
        fitPageButton?.classList.toggle("is-active", fitMode === "page");
        if (pdfDocument) {
            if (totalPagesLabel) totalPagesLabel.textContent = String(pdfDocument.numPages);
            if (prevButton) prevButton.disabled = currentPage <= 1;
            if (nextButton) nextButton.disabled = currentPage >= pdfDocument.numPages;
            if (progressBar) {
                const percent = Math.max(0, Math.min(100, (currentPage / pdfDocument.numPages) * 100));
                progressBar.style.width = `${percent.toFixed(1)}%`;
            }
        }
    };

    const showNativeFallback = () => {
        status.hidden = true;
        stage.hidden = true;
        const toolbar = root.querySelector(".digital-reader-toolbar");
        if (toolbar) toolbar.hidden = true;
        fallback.hidden = false;
        nativePdf.src = root.dataset.documentUrl;
        nativePdf.hidden = false;
    };

    const saveProgress = () => {
        window.clearTimeout(progressTimer);
        progressTimer = window.setTimeout(async () => {
            const token = root.querySelector('input[name="__RequestVerificationToken"]')?.value;
            const body = new URLSearchParams({ bookId: root.dataset.bookId, page: String(currentPage) });
            try {
                const response = await fetch(root.dataset.progressUrl, {
                    method: "POST",
                    credentials: "same-origin",
                    headers: { "Content-Type": "application/x-www-form-urlencoded", RequestVerificationToken: token || "" },
                    body
                });
                if (!response.ok) setStatus(root.dataset.progressError);
            } catch {
                setStatus(root.dataset.progressError);
            }
        }, 600);
    };

    const renderPage = async (pageNumber, persist = true) => {
        if (!pdfDocument) return;
        const previousPage = currentPage;
        currentPage = Math.max(1, Math.min(pdfDocument.numPages, Number(pageNumber) || 1));
        const pageChanged = currentPage !== previousPage;
        pageInput.value = String(currentPage);
        updateReaderIndicators();
        if (renderTask) {
            renderTask.cancel();
        }

        const page = await pdfDocument.getPage(currentPage);
        const baseViewport = page.getViewport({ scale: 1 });
        const availableWidth = Math.max(240, stage.clientWidth - 40);
        let scale = fitMode === "page"
            ? Math.min(availableWidth / baseViewport.width, Math.max(300, stage.clientHeight - 40) / baseViewport.height)
            : availableWidth / baseViewport.width;
        scale *= zoom;
        const viewport = page.getViewport({ scale });
        const outputScale = window.devicePixelRatio || 1;
        canvas.width = Math.floor(viewport.width * outputScale);
        canvas.height = Math.floor(viewport.height * outputScale);
        canvas.style.width = `${viewport.width}px`;
        canvas.style.height = `${viewport.height}px`;
        const transform = outputScale !== 1 ? [outputScale, 0, 0, outputScale, 0, 0] : null;
        renderTask = page.render({ canvasContext: context, viewport, transform });
        try {
            await renderTask.promise;
            setStatus("");
        } catch (error) {
            if (error?.name !== "RenderingCancelledException") {
                console.error("[Digital Reader] PDF page rendering failed.", error);
                setStatus(root.dataset.renderError);
            }
        }

        if (persist && pageChanged) saveProgress();
    };

    const searchDocument = async () => {
        const term = searchInput.value.trim().toLocaleLowerCase();
        if (!term || !pdfDocument) return;
        setStatus(root.dataset.loading);
        try {
            for (let offset = 0; offset < pdfDocument.numPages; offset++) {
                const pageNumber = ((currentPage - 1 + offset) % pdfDocument.numPages) + 1;
                const page = await pdfDocument.getPage(pageNumber);
                const content = await page.getTextContent();
                const text = content.items.map(item => item.str || "").join(" ").toLocaleLowerCase();
                if (text.includes(term)) {
                    await renderPage(pageNumber);
                    setStatus(root.dataset.searchFound.replace("{0}", String(pageNumber)));
                    return;
                }
            }
            setStatus(root.dataset.searchNone);
        } catch (error) {
            console.error("[Digital Reader] PDF text search failed.", error);
            setStatus(root.dataset.loadError);
        }
    };

    root.querySelectorAll("[data-action]").forEach(button => {
        button.addEventListener("click", () => {
            switch (button.dataset.action) {
                case "previous": renderPage(currentPage - 1); break;
                case "next": renderPage(currentPage + 1); break;
                case "zoom-in": fitMode = "width"; zoom = Math.min(2.5, zoom + 0.15); renderPage(currentPage, false); break;
                case "zoom-out": fitMode = "width"; zoom = Math.max(0.5, zoom - 0.15); renderPage(currentPage, false); break;
                case "fit-width": fitMode = "width"; zoom = 1; renderPage(currentPage, false); break;
                case "fit-page": fitMode = "page"; zoom = 1; renderPage(currentPage, false); break;
                case "fullscreen":
                    if (document.fullscreenElement) document.exitFullscreen();
                    else root.querySelector(".digital-reader-frame").requestFullscreen?.();
                    break;
                case "search": searchDocument(); break;
            }
        });
    });

    pageInput.addEventListener("change", () => renderPage(pageInput.value));
    stage.addEventListener("keydown", event => {
        if (event.target !== stage) return;
        if (event.key === "ArrowLeft" || event.key === "PageUp") {
            event.preventDefault();
            renderPage(currentPage - 1);
        } else if (event.key === "ArrowRight" || event.key === "PageDown") {
            event.preventDefault();
            renderPage(currentPage + 1);
        }
    });
    searchInput.addEventListener("keydown", event => {
        if (event.key === "Enter") {
            event.preventDefault();
            searchDocument();
        }
    });
    window.addEventListener("resize", () => renderPage(currentPage, false));
    document.addEventListener("fullscreenchange", () => {
        const icon = fullscreenButton?.querySelector("i");
        const isFullscreen = Boolean(document.fullscreenElement);
        icon?.classList.toggle("bi-fullscreen", !isFullscreen);
        icon?.classList.toggle("bi-fullscreen-exit", isFullscreen);
        renderPage(currentPage, false);
    });

    const loadDocument = async () => {
        try {
            const pdfjsLib = await import(`${pdfJsBaseUrl}/pdf.min.mjs`);
            pdfjsLib.GlobalWorkerOptions.workerSrc = `${pdfJsBaseUrl}/pdf.worker.min.mjs`;
            pdfDocument = await pdfjsLib.getDocument({ url: root.dataset.documentUrl }).promise;
            pageInput.max = String(pdfDocument.numPages);
            pageCount.textContent = String(pdfDocument.numPages);
            const storedPage = currentPage;
            currentPage = Math.min(currentPage, pdfDocument.numPages);
            await renderPage(currentPage, false);
            if (currentPage !== storedPage) saveProgress();
        } catch (error) {
            console.error("[Digital Reader] PDF loading failed.", { documentUrl: root.dataset.documentUrl, error });
            showNativeFallback();
        }
    };

    loadDocument();
}
