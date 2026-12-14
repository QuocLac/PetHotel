(() => {
    'use strict';
    const workspace = document.querySelector('.inv-admin-workspace');
    if (!workspace) return;
    const feedback = workspace.querySelector('[data-inventory-feedback]');
    if (feedback) {
        workspace.querySelectorAll('[aria-invalid="true"],.field-validation-error').forEach(field => {
            let details = field.closest('details');
            while (details) { details.open = true; details = details.parentElement.closest('details'); }
        });
        feedback.focus({ preventScroll: true });
    }
    workspace.querySelectorAll('[data-rate-upper]').forEach(select => {
        const maximum = select.closest('[data-rate-editor]')?.querySelector('[data-rate-maximum]');
        if (!maximum) return;
        const update = () => {
            const inclusive = select.value === 'TYPE_MAX';
            maximum.readOnly = inclusive;
            maximum.required = !inclusive;
            maximum.closest('label').hidden = inclusive;
        };
        select.addEventListener('change', update);
        update();
    });
    workspace.querySelectorAll('[data-surcharge-method]').forEach(select => {
        const form = select.closest('form');
        const flat = form?.querySelector('[data-surcharge-flat]');
        const percent = form?.querySelector('[data-surcharge-percent]');
        if (!flat || !percent) return;
        const update = () => {
            const proportional = select.value === 'PERCENT_OF_BASE_NIGHT';
            flat.disabled = proportional;
            percent.disabled = !proportional;
            flat.closest('label').hidden = proportional;
            percent.closest('label').hidden = !proportional;
        };
        select.addEventListener('change', update);
        update();
    });
    let dirty = false;
    workspace.querySelectorAll('[data-inventory-draft]').forEach(form => {
        form.addEventListener('input', () => { dirty = true; });
        form.addEventListener('submit', () => { dirty = false; });
    });
    window.addEventListener('beforeunload', event => {
        if (!dirty) return;
        event.preventDefault();
        event.returnValue = '';
    });
})();
