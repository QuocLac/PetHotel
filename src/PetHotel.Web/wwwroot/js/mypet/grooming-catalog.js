// Native dialog keeps focus inside the preview; controls never submit the quote form.
for (const image of document.querySelectorAll("[data-groom-cover]")) {
    const fallback = () => {
        const cover = image.dataset.groomFallback;
        if (cover && image.getAttribute("src") !== cover) image.src = cover;
        else image.hidden = true;
    };
    image.addEventListener("error", fallback);
    if (image.complete && !image.naturalWidth) fallback();
}

for (const trigger of document.querySelectorAll("[data-groom-preview]")) {
    const dialog = document.getElementById(trigger.dataset.groomPreview);
    if (!(dialog instanceof HTMLDialogElement) || typeof dialog.showModal !== "function") continue;
    trigger.hidden = false;
    const select = dialog.querySelector("[data-groom-dialog-select]");
    const checkbox = select && document.getElementById(select.dataset.groomDialogSelect);
    const sync = () => {
        if (checkbox) select.textContent = checkbox.checked ? "Bỏ chọn dịch vụ" : "Chọn dịch vụ";
    };
    trigger.addEventListener("click", () => {
        sync();
        if (!dialog.open) dialog.showModal();
    });
    for (const close of dialog.querySelectorAll("[data-groom-dialog-close]"))
        close.addEventListener("click", () => dialog.close());
    dialog.addEventListener("click", event => {
        if (event.target !== dialog) return;
        const rect = dialog.getBoundingClientRect();
        if (event.clientX < rect.left || event.clientX > rect.right ||
            event.clientY < rect.top || event.clientY > rect.bottom) dialog.close();
    });
    dialog.addEventListener("close", () => trigger.focus({ preventScroll: true }));
    if (checkbox) {
        checkbox.addEventListener("change", sync);
        select.addEventListener("click", () => {
            if (checkbox.disabled) return;
            checkbox.checked = !checkbox.checked;
            checkbox.dispatchEvent(new Event("change", { bubbles: true }));
            dialog.close();
        });
    }
}

const form = document.querySelector("[data-groom-quote-form]");
if (form) {
    const checks = [...form.querySelectorAll("[data-groom-selection]")];
    const count = form.querySelector("[data-groom-selected-count]");
    const feedback = form.querySelector("[data-groom-selection-feedback]");
    const quoteSubmit = form.querySelector("[data-groom-quote-submit]");
    const summary = document.querySelector("[data-groom-book-summary]");
    const summaryList = document.querySelector("[data-groom-book-summary-list]");
    const pet = form.querySelector('[name="PetId"]');
    const coat = form.querySelector('[name="Coat"]');
    const rows = checks.map(check => {
        const card = check.closest("[data-groom-service-card]");
        let rates = [];
        try { rates = JSON.parse(card.dataset.rates || "[]"); } catch { /* server remains authoritative */ }
        return { check, card, rates, name: card.dataset.name,
            package: card.dataset.package === "true", components: (card.dataset.components || "").toLowerCase().split(" ").filter(Boolean) };
    });
    const selectionIssues = () => {
        const selected = rows.filter(row => row.check.checked);
        const petOption = pet?.selectedOptions[0];
        const weight = Number(petOption?.dataset.weight);
        const hasPet = Boolean(pet?.value && petOption?.dataset.species && weight > 0);
        const incompatible = [];
        for (const row of rows) {
            const fits = !hasPet || row.rates.some(r => r.species === petOption.dataset.species &&
                r.coat === coat.value && weight >= r.from && (r.under === null || weight < r.under));
            row.card.dataset.compatible = String(fits);
            if (!fits && row.check.checked) incompatible.push(row.name);
            // Never silently remove a choice on pet/coat change.
            row.check.disabled = !fits && !row.check.checked;
            const label = row.card.querySelector("[data-groom-choice-label]");
            if (label) label.textContent = row.check.checked ? "Đã chọn" : fits ? "Chọn dịch vụ" : "Chưa phù hợp";
            const action = document.getElementById(row.card.querySelector("[data-groom-preview]")?.dataset.groomPreview)
                ?.querySelector("[data-groom-dialog-select]");
            if (action) action.disabled = row.check.disabled;
        }
        if (!selected.length) return "Chọn ít nhất một dịch vụ cho bé.";
        if (selected.length > 6) return "Chọn tối đa 6 dịch vụ hoặc gói.";
        if (incompatible.length) return "Bỏ chọn dịch vụ chưa phù hợp với bé hoặc loại lông: " + incompatible.join(", ") + ".";
        if (selected.filter(row => row.package).length > 1) return "Chỉ chọn một gói chăm sóc trong mỗi lịch.";
        const ids = new Set(selected.map(row => row.check.value.toLowerCase()));
        if (selected.some(row => row.components.some(id => ids.has(id)))) return "Có dịch vụ đã nằm trong gói. Bỏ chọn dịch vụ lẻ bị trùng.";
        return "";
    };
    const updateCount = () => {
        const selected = rows.filter(row => row.check.checked);
        if (count) count.textContent = `Đã chọn ${selected.length} dịch vụ / gói`;
        if (summary && summaryList) {
            summary.hidden = !selected.length;
            summaryList.replaceChildren(...selected.map(row => {
                const li = document.createElement("li");
                li.textContent = row.name;
                return li;
            }));
        }
    };
    const confirm = document.querySelector("[data-groom-confirm-form]");
    const notice = document.querySelector("[data-groom-stale-quote]");
    const snapshot = () => JSON.stringify([...new FormData(form)].filter(([key]) => key !== "__RequestVerificationToken"));
    const initial = snapshot();
    const refresh = () => {
        updateCount();
        const issue = selectionIssues();
        if (feedback) {
            feedback.textContent = issue;
            feedback.hidden = !issue;
        }
        if (quoteSubmit) quoteSubmit.disabled = Boolean(issue);
        if (!confirm) return;
        const stale = snapshot() !== initial;
        if (notice) notice.hidden = !stale;
        const button = confirm.querySelector('button[type="submit"]');
        if (button) button.disabled = stale;
    };
    refresh();
    form.addEventListener("submit", event => {
        if (selectionIssues()) { event.preventDefault(); refresh(); }
    });
    form.addEventListener("change", refresh);
    form.addEventListener("input", refresh);
    confirm?.addEventListener("submit", event => {
        if (snapshot() !== initial) { event.preventDefault(); refresh(); }
    });
}
