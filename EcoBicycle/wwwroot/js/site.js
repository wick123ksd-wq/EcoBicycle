// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.
document.addEventListener("click", async (event) => {
    const button = event.target.closest("[data-copy-target]");
    if (!button) return;

    const source = document.getElementById(button.dataset.copyTarget);
    const statusId = button.getAttribute("aria-controls")?.split(" ").at(-1);
    const status = statusId ? document.getElementById(statusId) : null;
    const value = source?.textContent?.trim();
    if (!value) return;

    if (!navigator.clipboard?.writeText) {
        if (status) status.textContent = "Trình duyệt không hỗ trợ sao chép tự động. Hãy chọn và sao chép mã bên cạnh.";
        return;
    }

    button.disabled = true;
    try {
        await navigator.clipboard.writeText(value);
        if (status) status.textContent = "Đã sao chép mã chuyển khoản.";
    } catch {
        if (status) status.textContent = "Không thể sao chép tự động. Hãy chọn và sao chép mã bên cạnh.";
    } finally {
        button.disabled = false;
    }
});

document.addEventListener("click", (event) => {
    const button = event.target.closest("[data-topup-amount]");
    if (!(button instanceof HTMLButtonElement)) return;

    const form = button.closest("form");
    const amountInput = form?.querySelector('input[name="Form.Amount"]');
    if (!(amountInput instanceof HTMLInputElement) || amountInput.disabled) return;

    amountInput.value = button.dataset.topupAmount;
    amountInput.dispatchEvent(new Event("input", { bubbles: true }));
    amountInput.dispatchEvent(new Event("change", { bubbles: true }));

    for (const preset of form.querySelectorAll("[data-topup-amount]")) {
        preset.setAttribute("aria-pressed", String(preset === button));
    }

    amountInput.focus({ preventScroll: true });
});

document.addEventListener("submit", (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || !form.hasAttribute("data-lock-submit")) return;
    if (form.dataset.submitting === "true") {
        event.preventDefault();
        return;
    }

    form.dataset.submitting = "true";
    form.setAttribute("aria-busy", "true");
    for (const button of form.querySelectorAll('button[type="submit"], input[type="submit"]')) {
        button.disabled = true;
    }
});
