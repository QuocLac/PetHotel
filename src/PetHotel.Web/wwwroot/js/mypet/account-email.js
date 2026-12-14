const form = document.querySelector('[data-account-email-link]');
if (form && window.location.hash) {
    const proof = new URLSearchParams(window.location.hash.slice(1));
    const token = proof.get('token');
    const tokenField = form.querySelector('input[name="Token"], input[name="token"]');
    if (tokenField && token && token.length <= 4096) {
        tokenField.value = token;
        if (form.hasAttribute('data-email-confirm')) {
            form.hidden = false;
            document.querySelector('[data-email-link-help]').hidden = true;
        }
    }
    const email = proof.get('email');
    const emailField = form.querySelector('input[name="Email"]');
    if (emailField && email && email.length <= 254) emailField.value = email;
    if (proof.has('token') || proof.has('email')) {
        window.history.replaceState(null, '', window.location.pathname + window.location.search);
    }
}
