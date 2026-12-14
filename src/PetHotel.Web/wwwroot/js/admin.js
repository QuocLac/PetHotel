// Native forms and disclosures work without this optional presentation enhancement.
const abort = new AbortController();
const listen = (node, event, fn) => node.addEventListener(event, fn, { signal: abort.signal });
const media = window.gsap?.matchMedia();
const dialog = document.getElementById('audit-dialog');
let activeDetail;
function restoreDetail() {
    if (!activeDetail) return;
    const { content, marker, trigger } = activeDetail;
    marker.replaceWith(content); activeDetail = undefined;
    document.dispatchEvent(new Event('mypet:overlaychange'));
    trigger.focus();
}
if (dialog instanceof HTMLDialogElement && typeof dialog.showModal === 'function') {
    for (const trigger of document.querySelectorAll('[data-audit-open]')) {
        const detail = trigger.nextElementSibling;
        const content = detail.querySelector('.adm-event-body');
        trigger.hidden = false; detail.hidden = true;
        listen(trigger, 'click', () => {
            const marker = document.createComment('original encoded audit details');
            content.before(marker);
            dialog.querySelector('[data-dialog-body]').append(content);
            activeDetail = { content, marker, trigger };
            // Move the original server-encoded nodes; no HTML parsing or duplicate IDs.
            try {
                dialog.showModal();
                dialog.scrollTop = 0;
                document.dispatchEvent(new Event('mypet:overlaychange'));
                dialog.querySelector('[data-dialog-close]').focus();
            } catch { restoreDetail(); detail.hidden = false; trigger.hidden = true; detail.open = true; }
        });
    }
    listen(dialog, 'close', restoreDetail);
    listen(dialog.querySelector('[data-dialog-close]'), 'click', () => dialog.close());
    listen(dialog, 'keydown', event => {
        if (event.key !== 'Tab') return;
        const controls = [...dialog.querySelectorAll('a[href],button,input,select,textarea,[tabindex]')]
            .filter(node => node.tabIndex >= 0 && !node.disabled && node.getClientRects().length);
        const first = controls[0], last = controls.at(-1);
        // Keep keyboard traversal inside the dialog even when native Tab would enter browser chrome.
        if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last?.focus(); }
        else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first?.focus(); }
    });
}
media?.add('(prefers-reduced-motion: no-preference)', context => {
    const cleanups = [];
    for (const detail of document.querySelectorAll('.adm-event-detail, .adm-action, .adm-advanced')) {
        const reveal = () => {
            if (detail.open) context.add(() => window.gsap.fromTo(detail.querySelector('div, form'),
                { opacity: .7, y: 3 }, { opacity: 1, y: 0, duration: .16, clearProps: 'opacity,transform', overwrite: true }));
        };
        detail.addEventListener('toggle', reveal);
        // matchMedia owns the tween context, including a mid-animation preference change.
        cleanups.push(() => detail.removeEventListener('toggle', reveal));
    }
    return () => cleanups.splice(0).forEach(fn => fn());
});
for (const button of document.querySelectorAll('[data-copy-target]')) {
    button.hidden = false;
    listen(button, 'click', async () => {
        const source = document.getElementById(button.dataset.copyTarget);
        const status = button.closest('.adm-event-body').querySelector('[role=status]');
        try {
            await navigator.clipboard.writeText(source.value);
            status.textContent = 'Đã sao chép đầy đủ.';
        } catch {
            source.focus(); source.select();
            status.textContent = 'Văn bản đã được chọn. Dùng Ctrl+C hoặc ⌘C để sao chép.';
        }
    });
}
const errors = document.querySelector('[data-adm-errors]');
if (errors?.textContent.trim()) errors.focus();
document.querySelector('[data-adm-feedback]')?.focus();
for (const form of document.querySelectorAll('.adm-page form[method=post]')) {
    listen(form, 'submit', event => {
        if (form.dataset.submitting) { event.preventDefault(); return; }
        form.dataset.submitting = 'true'; form.setAttribute('aria-busy', 'true');
        form.querySelector('button[type=submit]')?.setAttribute('aria-disabled', 'true');
        const status = form.querySelector('.adm-submit-status');
        if (status) status.textContent = 'Đang lưu thay đổi…';
    });
}
listen(window, 'pageshow', () => {
    for (const form of document.querySelectorAll('.adm-page form')) {
        delete form.dataset.submitting; form.removeAttribute('aria-busy');
        form.querySelector('button[type=submit]')?.removeAttribute('aria-disabled');
        const status = form.querySelector('.adm-submit-status'); if (status) status.textContent = '';
    }
});
listen(window, 'pagehide', () => { if (dialog?.open) dialog.close(); restoreDetail(); abort.abort(); media?.revert(); });
