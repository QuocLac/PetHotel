/* Progressive PET-only enhancement. Native links, all content and POST forms work without this file. */
const abort = new AbortController();
const on = (target, name, fn, options = {}) => target?.addEventListener(name, fn, { signal: abort.signal, ...options });
const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const saving = navigator.connection?.saveData === true;
const gsap = window.gsap;
const context = gsap?.context(() => {});
let turn, dirty = false, disposed = false;
const settle = () => { turn?.kill(); document.querySelectorAll('.pet-paper,.pet-book-cover').forEach(el => { gsap?.killTweensOf(el); gsap?.set(el, { clearProps: 'transform,opacity' }); }); };
function openSection(section, focus = true) {
  if (!section || disposed) return;
  settle();
  document.querySelectorAll('[data-pet-tab]').forEach(link => {
    if (link.hash === '#' + section.id) link.setAttribute('aria-current', 'location');
    else link.removeAttribute('aria-current');
  });
  if (gsap && !reduced.matches && !saving && !document.querySelector('[data-pet-errors]')) {
    context.add(() => {
      turn = gsap.fromTo(section, { rotationY: -5, opacity: .86, transformOrigin: 'left center' },
        { rotationY: 0, opacity: 1, duration: .42, ease: 'power2.out', overwrite: true, clearProps: 'transform,opacity' });
    });
  }
  // Content is never hidden; focus is immediate, independent of the tween.
  if (focus) section.focus({ preventScroll: true });
}
document.querySelectorAll('[data-pet-tab]').forEach(link => on(link, 'click', () => openSection(document.getElementById(link.hash.slice(1)))));
document.querySelectorAll('[data-pet-open]').forEach(button => {
  button.hidden = false;
  on(button, 'click', () => {
    const section = document.getElementById('pet-information');
    const cover = button.closest('.pet-book-cover');
    openSection(section);
    if (gsap && !reduced.matches && !saving) context.add(() => {
      gsap.to(cover, { rotationY: -7, duration: .55, ease: 'power2.inOut', overwrite: true,
        onComplete: () => gsap.set(cover, { clearProps: 'transform' }) });
    });
    section?.scrollIntoView({ block: 'nearest', behavior: 'instant' });
  });
});
const dirtyForms = [...document.querySelectorAll('[data-pet-dirty]')];
dirtyForms.forEach(form => {
  on(form, 'input', () => { dirty = true; });
  on(form, 'change', () => { dirty = true; });
});
on(window, 'beforeunload', event => { if (dirty) { event.preventDefault(); event.returnValue = ''; } });
on(document, 'submit', event => {
  const form = event.target;
  if (!(form instanceof HTMLFormElement) || !form.closest('#main-content')) return;
  if (dirty && !dirtyForms.includes(form)) {
    if (!window.confirm('Bạn có nội dung chưa lưu. Tiếp tục thao tác khác và bỏ nội dung này?')) {
      event.preventDefault(); event.stopImmediatePropagation(); return;
    }
  }
  if (form.dataset.petSubmitting === 'true') { event.preventDefault(); event.stopImmediatePropagation(); return; }
  dirty = false;
  form.dataset.petSubmitting = 'true'; form.setAttribute('aria-busy', 'true');
  const button = event.submitter || form.querySelector('button[type=submit]');
  if (button) { button.disabled = true; button.textContent = 'Đang xử lý…'; }
  const status = document.querySelector('[data-pet-submit-status]');
  if (status) status.hidden = false;
}, { capture: true });
on(document, 'click', event => {
  const link = event.target.closest('a[href]');
  if (!dirty || !link || link.getAttribute('href').startsWith('#') || link.protocol === 'tel:') return;
  if (!window.confirm('Bạn có nội dung chưa lưu. Rời trang và bỏ nội dung này?')) {
    event.preventDefault(); event.stopImmediatePropagation();
  } else dirty = false;
});
on(reduced, 'change', settle);
const errors = document.querySelector('[data-pet-errors]');
if (errors) { if (dirtyForms.length) dirty = true; settle(); errors.focus(); }
on(window, 'pagehide', () => { disposed = true; settle(); context?.revert(); abort.abort(); });
on(window, 'pageshow', event => { if (event.persisted) location.reload(); });
