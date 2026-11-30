(() => {
    const video = document.getElementById("qr-video");
    const message = document.getElementById("scanner-message");
    const retryButton = document.getElementById("retry-scanner");
    const form = document.getElementById("qr-preview-form");
    const tokenInput = document.getElementById("qr-token");

    if (!video || !message || !retryButton || !form || !tokenInput) return;

    let controls = null;
    let generation = 0;
    let starting = false;
    let scanning = false;
    let submitting = false;
    let stoppedForHiddenPage = false;
    let disposed = false;

    function show(messageText, type = "info") {
        message.className = `alert alert-${type}`;
        message.textContent = messageText;
    }

    function stopControls(scanControls) {
        try {
            scanControls?.stop();
        } catch {
            // Track cleanup below remains the fallback if library cleanup fails.
        }
    }

    function stopCameraResources() {
        const stream = video.srcObject;
        const activeControls = controls;
        controls = null;

        stopControls(activeControls);

        const streams = new Set(stream ? [stream] : []);
        if (video.srcObject) {
            streams.add(video.srcObject);
        }
        const tracks = new Set();
        for (const activeStream of streams) {
            if (typeof activeStream.getTracks !== "function") continue;
            for (const track of activeStream.getTracks()) tracks.add(track);
        }
        for (const track of tracks) {
            if (track.readyState !== "ended") track.stop();
        }
        if (video.srcObject) {
            video.srcObject = null;
        }
    }

    function explainCameraError(error) {
        starting = false;
        scanning = false;
        stopCameraResources();

        let explanation;
        let canRetry = true;
        if (error && (error.name === "NotAllowedError" || error.name === "SecurityError")) {
            explanation = "Bạn chưa cấp quyền camera. Hãy bật quyền truy cập camera trong cài đặt trình duyệt rồi chọn Thử lại.";
        } else if (error && (error.name === "NotFoundError" || error.name === "DevicesNotFoundError")) {
            explanation = "Không tìm thấy camera trên thiết bị này. Hãy dùng thiết bị có camera hoặc nhờ nhân viên trạm hỗ trợ.";
            canRetry = false;
        } else if (!window.isSecureContext) {
            explanation = "Quét camera cần kết nối HTTPS hoặc localhost. Hãy mở địa chỉ an toàn của trang.";
            canRetry = false;
        } else {
            explanation = "Không thể khởi động camera. Hãy kiểm tra quyền camera và thử lại.";
        }
        retryButton.hidden = !canRetry;
        retryButton.disabled = false;
        show(explanation, "warning");
    }

    async function startScanner() {
        if (starting || scanning || submitting || disposed || document.hidden) return;

        const attempt = ++generation;
        starting = true;
        retryButton.hidden = true;
        retryButton.disabled = true;
        video.muted = true;
        video.playsInline = true;
        show("Đang khởi động camera...");

        if (!window.isSecureContext) {
            starting = false;
            retryButton.disabled = false;
            explainCameraError({ name: "InsecureContextError" });
            return;
        }
        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            starting = false;
            retryButton.disabled = false;
            retryButton.hidden = true;
            show("Trình duyệt hoặc thiết bị này không hỗ trợ camera. Hãy mở trang bằng trình duyệt có hỗ trợ camera trên điện thoại.", "warning");
            return;
        }
        if (!window.ZXingBrowser || !window.ZXingBrowser.BrowserQRCodeReader) {
            starting = false;
            retryButton.disabled = false;
            retryButton.hidden = true;
            show("Không tải được công cụ quét QR. Hãy tải lại trang hoặc liên hệ quản trị viên.", "danger");
            return;
        }

        try {
            const reader = new window.ZXingBrowser.BrowserQRCodeReader();
            const scanControls = await reader.decodeFromConstraints(
                { audio: false, video: { facingMode: { ideal: "environment" } } },
                video,
                (result, error, scanControls) => {
                    if (scanControls) {
                        if (disposed || attempt !== generation || document.hidden) {
                            stopControls(scanControls);
                            return;
                        }
                        controls = scanControls;
                    }
                    if (result && !submitting && !disposed && attempt === generation) {
                        submitting = true;
                        generation++;
                        starting = false;
                        scanning = false;
                        retryButton.hidden = true;
                        stopCameraResources();
                        tokenInput.value = result.getText();
                        show("Đã quét mã xe. Đang tải thông tin để bạn xác nhận…", "success");
                        form.requestSubmit();
                    } else if (error && error.name !== "NotFoundException") {
                        // Per-frame decode misses are expected; startup failures are handled below.
                    }
                });
            if (disposed || attempt !== generation || document.hidden) {
                starting = false;
                stopControls(scanControls);
                stopCameraResources();
                showVisibilityRecoveryIfReady();
                return;
            }

            controls = scanControls;
            if (video.srcObject && video.paused) await video.play();
            if (disposed || attempt !== generation || document.hidden) {
                starting = false;
                stopCameraResources();
                showVisibilityRecoveryIfReady();
                return;
            }

            starting = false;
            scanning = true;
            retryButton.disabled = false;
            show("Đang quét mã QR...", "success");
        } catch (error) {
            if (disposed || attempt !== generation || document.hidden) {
                starting = false;
                stopCameraResources();
                showVisibilityRecoveryIfReady();
                return;
            }
            explainCameraError(error);
        }
    }

    function showVisibilityRecoveryIfReady() {
        if (stoppedForHiddenPage && !document.hidden && !disposed && !starting) {
            retryButton.hidden = false;
            retryButton.disabled = false;
            show("Camera đã dừng khi trang ở nền. Chọn Thử lại để tiếp tục quét.", "info");
        }
    }

    function stopForHiddenPage() {
        if (submitting || disposed) return;
        generation++;
        scanning = false;
        stoppedForHiddenPage = true;
        retryButton.hidden = true;
        retryButton.disabled = starting;
        stopCameraResources();
    }

    function onVisibilityChange() {
        if (document.hidden) {
            stopForHiddenPage();
        } else {
            showVisibilityRecoveryIfReady();
        }
    }

    function onPageHide() {
        stopForHiddenPage();
        disposed = true;
        document.removeEventListener("visibilitychange", onVisibilityChange);
        window.removeEventListener("pagehide", onPageHide);
        retryButton.removeEventListener("click", onRetry);
        window.addEventListener("pageshow", onPageShow, { once: true });
    }

    function onPageShow(event) {
        if (event.persisted) {
            show("Camera đã dừng khi rời trang. Hãy tải lại trang để quét lại.", "info");
        }
    }

    function onRetry() {
        if (retryButton.hidden || starting || scanning || submitting || disposed) return;
        retryButton.disabled = true;
        void startScanner();
    }

    retryButton.addEventListener("click", onRetry);
    document.addEventListener("visibilitychange", onVisibilityChange);
    window.addEventListener("pagehide", onPageHide);

    // The scan page is the user's explicit entry point, so request camera access once now.
    void startScanner();
})();
