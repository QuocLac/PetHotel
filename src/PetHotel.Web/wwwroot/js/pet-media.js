// Media preview/viewer is independent from the page-turn controller and native POSTs.
const abort = new AbortController(), on = (el, name, fn, options = {}) => el?.addEventListener(name, fn, { ...options, signal: abort.signal });
const input = document.querySelector('[data-photo-files]'), previews = document.querySelector('[data-photo-previews]'), status = document.querySelector('[data-photo-validation]');
let urls = [], returnFocus;
function showMissingPetPhoto(image) {
  if (!(image instanceof HTMLImageElement) || !image.matches('[data-pet-photo]')) return;
  const placeholder = image.parentElement?.querySelector('[data-pet-photo-placeholder]');
  if (!placeholder) return;
  image.hidden = true;
  placeholder.hidden = false;
}
on(document, 'error', event => showMissingPetPhoto(event.target), { capture: true });
for (const photo of document.querySelectorAll('[data-pet-photo]')) {
  if (photo.complete && photo.naturalWidth === 0) showMissingPetPhoto(photo);
}
const clear = () => { urls.forEach(url => URL.revokeObjectURL(url)); urls = []; previews?.replaceChildren(); };
on(input, 'change', () => {
  clear(); const files = [...input.files];
  const invalid = files.length > 5 || files.some(f => !['image/jpeg', 'image/png'].includes(f.type) || f.size === 0 || f.size > 2 * 1024 * 1024);
  input.setCustomValidity(invalid ? 'Vui lòng chọn tối đa 5 ảnh JPG hoặc PNG, mỗi ảnh không quá 2 MB.' : '');
  status.textContent = invalid ? input.validationMessage : `${files.length} ảnh đã chọn.`;
  if (invalid) return;
  for (const file of files) { const url = URL.createObjectURL(file); urls.push(url); const image = new Image(); image.src = url; image.alt = 'Xem trước ảnh được chọn'; previews.append(image); }
});
const dialog = document.querySelector('[data-photo-dialog]'), image = dialog?.querySelector('[data-photo-large]'), caption = dialog?.querySelector('[data-photo-full-caption]');
on(document, 'click', event => {
  const link = event.target.closest('[data-photo-open]');
  if (!link || !dialog?.showModal || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
  event.preventDefault(); returnFocus = link; image.hidden = false; image.src = link.href; image.alt = 'Ảnh kỷ niệm của bé'; caption.textContent = link.dataset.photoCaption || 'Một khoảnh khắc của bé'; dialog.showModal();
});
on(image, 'error', () => {
  if (dialog?.open) {
    image.hidden = true;
    caption.textContent = 'Ảnh chưa tải được. Bạn có thể thử lại sau.';
  }
});
on(dialog?.querySelector('[data-photo-close]'), 'click', () => dialog.close());
on(dialog, 'click', event => { if (event.target === dialog) dialog.close(); });
on(dialog, 'close', () => { image.removeAttribute('src'); returnFocus?.focus(); });
on(window, 'pagehide', () => { clear(); image?.removeAttribute('src'); abort.abort(); });
