(() => {
    const normalize = value => (value || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
    const currency = new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND', maximumFractionDigits: 0 });
    document.querySelectorAll('[data-price-picker]').forEach(picker => {
        const form = picker.closest('form');
        const draft = form?.matches('[data-price-draft]');
        const rows = Array.from(picker.querySelectorAll('[data-price-row]'));
        const search = picker.querySelector('[data-price-search]');
        const service = form?.querySelector('[data-price-service]');
        const selectedScope = form?.querySelector('input[name="Scope"][value="selected"]');
        const allScope = form?.querySelector('input[name="Scope"][value="all"]');
        const adjustment = form?.querySelector('[data-price-adjustment]');
        const value = form?.querySelector('[data-price-value]');
        const count = picker.querySelector('[data-price-count]');
        const empty = picker.querySelector('[data-price-empty]');
        const limit = picker.querySelector('[data-price-limit]');
        const box = row => row.querySelector('input[name="Targets"]');
        const eligible = row => !draft || service.value === 'All' || row.dataset.group === service.value;
        const checked = () => rows.filter(row => box(row)?.checked && eligible(row));
        const refresh = () => {
            if (draft) {
                selectedScope.disabled = service.value === 'All';
                if (selectedScope.disabled) allScope.checked = true;
            }
            const all = draft && allScope.checked;
            const term = normalize(search?.value).trim();
            let visible = 0;
            rows.forEach(row => {
                const input = box(row);
                const permitted = eligible(row);
                if (input) {
                    if (!permitted || all) input.checked = false;
                    input.disabled = !permitted || all;
                }
                row.hidden = !permitted || !normalize(row.dataset.search).includes(term);
                if (!row.hidden) visible++;
                const after = row.querySelector('[data-price-after]');
                if (after) {
                    const raw = value.value.trim();
                    const amounts = (row.dataset.amounts || '').split(',').filter(Boolean).map(Number);
                    const v = Number(raw);
                    const updated = amounts.map(p => adjustment.value === 'Percent' ? Math.round(p * (1 + v / 100)) : adjustment.value === 'Amount' ? p + v : v);
                    after.textContent = !raw || !amounts.length || (!all && !input.checked) ? '—' :
                        updated.some(p => !Number.isFinite(p) || p < 0 || p > 1e9 || !Number.isInteger(p)) ? 'Kiểm tra mức giá' :
                        Math.min(...updated) === Math.max(...updated) ? currency.format(updated[0]) : currency.format(Math.min(...updated)) + ' – ' + currency.format(Math.max(...updated));
                }
            });
            if (count) count.textContent = all ? 'Toàn bộ nhóm · ' + rows.filter(eligible).length + ' đối tượng trong danh mục đang xem' : checked().length + ' đối tượng được chọn';
            if (limit) limit.hidden = all || checked().length < 50;
            if (empty) empty.hidden = visible !== 0;
            if (draft) {
                picker.querySelector('[data-price-select]').disabled = all;
                picker.querySelector('[data-price-clear]').disabled = all;
            }
        };
        search?.addEventListener('input', refresh);
        if (draft) {
            service.addEventListener('change', refresh);
            form.querySelectorAll('input[name="Scope"]').forEach(el => el.addEventListener('change', refresh));
            adjustment.addEventListener('change', refresh);
            value.addEventListener('input', refresh);
            rows.forEach(row => box(row)?.addEventListener('change', () => {
                if (checked().length > 50) { box(row).checked = false; }
                refresh();
            }));
            picker.querySelector('[data-price-select]').addEventListener('click', () => {
                for (const row of rows) {
                    if (checked().length >= 50) break;
                    if (!row.hidden && eligible(row) && !box(row).disabled) box(row).checked = true;
                }
                refresh();
            });
            picker.querySelector('[data-price-clear]').addEventListener('click', () => { rows.forEach(row => { box(row).checked = false; }); refresh(); });
            form.addEventListener('submit', event => {
                if (!allScope.checked && checked().length === 0) {
                    event.preventDefault();
                    count.textContent = 'Hãy chọn ít nhất một đối tượng hoặc chọn toàn bộ nhóm.';
                    search?.focus();
                }
            });
        }
        refresh();
    });
    document.querySelectorAll('[data-price-thumbnail]').forEach(img => {
        const fail = () => { img.hidden = true; };
        img.addEventListener('error', fail);
        if (img.complete && img.naturalWidth === 0) fail();
    });
})();
