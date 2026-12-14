// Optional enhancement only: native forms and all fields work without JavaScript.
document.querySelectorAll('[data-support-form]').forEach(form => {
  const radios = form.querySelectorAll('input[name="PreferredChannel"]');
  const email = form.querySelector('[data-email-field]');
  const refresh = () => { if (email) { const chosen = form.querySelector('input[name="PreferredChannel"]:checked'); email.hidden = chosen?.value !== 'EMAIL'; const input = email.querySelector('input'); if (input) input.required = chosen?.value === 'EMAIL'; } };
  radios.forEach(input => input.addEventListener('change', refresh)); refresh();
});
const feedback = document.querySelector('[data-form-feedback]');
if (feedback) { feedback.setAttribute('tabindex', '-1'); feedback.focus({ preventScroll: true }); }
