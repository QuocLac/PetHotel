(() => {
    const form = document.querySelector('[data-avatar-upload]');
    if (!form) return;

    const input = form.querySelector('input[type="file"]');
    const current = form.querySelector('[data-avatar-current]');
    const frame = form.querySelector('[data-avatar-preview]');
    const preview = frame.querySelector('img');
    const caption = form.querySelector('[data-avatar-caption]');
    const choose = form.querySelector('[data-avatar-choose]');
    const save = form.querySelector('button[type="submit"]');
    const cancel = form.querySelector('[data-avatar-cancel]');
    const status = form.querySelector('[role="status"]');
    const fallback = '/images/site/avatar-default.svg';
    let previewUrl;
    let submitting = false;

    const useDefault = () => {
        if (current.getAttribute('src') !== fallback) current.src = fallback;
    };
    current?.addEventListener('error', useDefault);
    if (current?.complete && !current.naturalWidth) useDefault();
    if (input.disabled) return;

    const releasePreview = () => {
        if (previewUrl) URL.revokeObjectURL(previewUrl);
        previewUrl = undefined;
        frame.hidden = true;
        preview.removeAttribute('src');
        if (current) current.hidden = false;
        if (caption) caption.textContent = 'Ảnh hiện tại';
        if (choose) save.disabled = true;
    };
    const reset = () => {
        releasePreview();
        input.value = '';
        input.removeAttribute('aria-invalid');
        if (choose) {
            choose.textContent = 'Chọn ảnh mới';
            choose.disabled = false;
            cancel.hidden = true;
            cancel.disabled = false;
        } else {
            save.disabled = false;
        }
        status.textContent = '';
        status.removeAttribute('data-error');
        save.textContent = 'Lưu ảnh đại diện';
        submitting = false;
    };
    const showError = message => {
        input.setAttribute('aria-invalid', 'true');
        status.dataset.error = 'true';
        status.textContent = message;
        save.disabled = true;
    };

    if (choose) {
        input.hidden = true;
        form.querySelector('[data-avatar-native-label]').hidden = true;
        choose.hidden = false;
        save.disabled = true;
    }

    choose?.addEventListener('click', () => input.click());
    cancel?.addEventListener('click', () => {
        reset();
        choose.focus();
    });
    input.addEventListener('change', async () => {
        releasePreview();
        const file = input.files[0];
        if (!file) { reset(); return; }

        input.removeAttribute('aria-invalid');
        status.removeAttribute('data-error');
        status.textContent = '';
        if (choose) {
            choose.textContent = 'Chọn ảnh khác';
            cancel.hidden = false;
        }
        if (!['image/jpeg', 'image/png'].includes(file.type) || file.size === 0) {
            showError('Vui lòng chọn ảnh JPG hoặc PNG.');
            return;
        }
        if (file.size > Number(form.dataset.maxBytes ?? 2 * 1024 * 1024)) {
            showError('Ảnh lớn hơn 2 MB. Hãy chọn ảnh nhỏ hơn.');
            return;
        }

        const source = URL.createObjectURL(file);
        previewUrl = source;
        preview.src = source;
        status.textContent = 'Đang mở ảnh xem trước…';
        try {
            await preview.decode();
        } catch {
            if (previewUrl !== source) return;
            releasePreview();
            showError('Không mở được ảnh này. Hãy chọn ảnh khác.');
            return;
        }
        if (previewUrl !== source) return;
        const size = Number(form.dataset.maxDimension ?? 4096);
        if (preview.naturalWidth > size || preview.naturalHeight > size ||
            preview.naturalWidth * preview.naturalHeight > Number(form.dataset.maxPixels ?? 4 * 1024 * 1024)) {
            releasePreview();
            showError('Ảnh có kích thước quá lớn. Hãy chọn ảnh nhỏ hơn.');
            return;
        }

        if (current) current.hidden = true;
        frame.hidden = false;
        if (caption) caption.textContent = 'Xem trước · Chưa lưu';
        status.textContent = 'Ảnh đã sẵn sàng để lưu.';
        save.disabled = false;
    });
    form.addEventListener('submit', event => {
        if (submitting || save.disabled) { event.preventDefault(); return; }

        submitting = true;
        if (choose) choose.disabled = true;
        if (cancel) cancel.disabled = true;
        save.disabled = true;
        save.textContent = 'Đang lưu…';
        status.textContent = 'Đang cập nhật ảnh đại diện.';
    });
    window.addEventListener('pagehide', releasePreview);
    window.addEventListener('pageshow', event => { if (event.persisted) reset(); });
})();
