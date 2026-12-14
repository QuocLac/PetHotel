// Native Razor content first. Only edge gestures manipulate the decorative sheet.
const book = document.querySelector('[data-storybook]');
if (book) {
  const abort = new AbortController(), on = (el, type, fn, options = {}) => el?.addEventListener(type, fn, { ...options, signal: abort.signal });
  const frame = book.querySelector('[data-book-frame]'), source = book.querySelector('[data-book-source]'), pagesHost = book.querySelector('[data-book-pages]');
  const leaf = book.querySelector('[data-turning-sheet]'), front = leaf.firstElementChild, back = leaf.lastElementChild;
  const prev = book.querySelector('[data-book-prev]'), next = book.querySelector('[data-book-next]'), corners = [...book.querySelectorAll('[data-book-corner]')];
  const progress = book.querySelector('[data-book-progress]'), reduced = matchMedia('(prefers-reduced-motion: reduce)'), narrow = matchMedia('(max-width:899px)');
  const gsap = window.gsap;
  const calm = () => reduced.matches || navigator.connection?.saveData === true;
  const chapters = [...source.children].map(el => ({ label: el.dataset.bookChapter, id: el.id, cover: el.hasAttribute('data-book-cover'), blocks: [...el.children], el }));
  let pages = [], index = 0, state, pointer, tween, resizeTimer, observedWidth = 0, disposed = false, loading = false, extra;
  const stride = () => narrow.matches ? 1 : 2;
  const moving = () => !!state || loading;
  function paper(chapter) {
    const page = document.createElement('section'); page.className = 'sb-paper' + (chapter.cover ? ' sb-cover' : ''); page.dataset.chapter = chapter.label;
    page.setAttribute('aria-label', chapter.label); const content = document.createElement('div'); content.className = 'sb-paper-content'; page.append(content); return page;
  }
  function synchronize() {
    book.dataset.bookIndex = String(index); book.dataset.bookPages = String(pages.length); book.dataset.bookState = moving() ? 'turning' : 'idle';
    const atEnd = index + stride() >= pages.length;
    prev.disabled = moving() || index === 0; next.disabled = moving() || atEnd;
    for (const corner of corners) corner.disabled = moving() || (corner.dataset.bookCorner === 'prev' ? index === 0 : atEnd);
    const label = pages[index]?.dataset.chapter || '';
    progress.textContent = `${label} · Trang ${index + 1}${stride() === 2 ? '–' + Math.min(index + 2, pages.length) : ''} / ${pages.length}`;
  }
  function show(target) {
    index = Math.max(0, Math.min(Math.floor(target / stride()) * stride(), Math.max(0, pages.length - stride())));
    pages.forEach((p, i) => { p.hidden = i < index || i >= index + stride(); p.inert = p.hidden; p.dataset.bookSide = stride() === 1 || i === index ? 'left' : 'right'; });
    synchronize();
  }
  function fullContent(block, chapter, content) {
    extra ??= document.createElement('div'); extra.className = 'sb-tools'; extra.dataset.bookOverflow = '';
    if (!extra.isConnected) book.append(extra);
    const details = document.createElement('details'); details.className = 'sb-tool'; details.id = 'book-full-' + extra.children.length;
    const summary = document.createElement('summary'); summary.textContent = chapter.label + ' — nội dung đầy đủ'; details.append(summary, block); extra.append(details);
    const note = document.createElement('p'); note.dataset.bookBlock = ''; const link = document.createElement('a'); link.href = '#' + details.id; link.textContent = 'Mở nội dung đầy đủ'; note.append(link); content.append(note);
  }
  function paginate(keepNode) {
    if (disposed) return;
    if (state) finish(false);
    source.hidden = true; pagesHost.hidden = false; book.dataset.bookEnhanced = 'true';
    pagesHost.replaceChildren(); extra?.remove(); extra = undefined; pages = [];
    for (const chapter of chapters) {
      chapter.el.removeAttribute('id'); let page = paper(chapter), content = page.firstElementChild;
      page.classList.add('sb-measure'); pagesHost.append(page);
      const publish = () => {
        page.classList.remove('sb-measure'); if (!pages.some(p => p.id === chapter.id) && chapter.id) page.id = chapter.id;
        pages.push(page); page.hidden = true;
      };
      for (const block of chapter.blocks) {
        content.append(block);
        if (content.scrollHeight > content.clientHeight + 1 && content.children.length > 1) {
          block.remove(); publish(); page = paper(chapter); content = page.firstElementChild; page.classList.add('sb-measure'); pagesHost.append(page);
          const continuation = document.createElement('div'); continuation.className = 'sb-continuation'; continuation.textContent = chapter.label + ' · tiếp theo'; content.append(continuation, block);
        }
        if (content.scrollHeight > content.clientHeight + 1) { block.remove(); fullContent(block, chapter, content); }
      }
      publish();
    }
    if (stride() === 2 && pages.length % 2) {
      const last = paper({ label: 'Câu chuyện còn tiếp', cover: false }); last.firstElementChild.textContent = 'Hẹn bé ở những trang tiếp theo.'; pagesHost.append(last); pages.push(last);
    }
    pages.forEach((p, i) => {
      if (p.classList.contains('sb-cover')) return;
      const folio = document.createElement('div'); folio.className = 'sb-folio'; const title = document.createElement('span'), number = document.createElement('span');
      title.textContent = p.dataset.chapter; number.textContent = String(i + 1).padStart(2, '0'); folio.append(title, number); p.append(folio);
    });
    const preserved = keepNode?.closest('.sb-paper'); show(preserved ? pages.indexOf(preserved) : index);
    book.querySelector('[data-book-controls]').hidden = false; book.querySelector('[data-book-hint]').hidden = false; corners.forEach(b => b.hidden = false);
  }
  function cloneFace(page, host) {
    host.replaceChildren(); if (!page) return;
    const copy = page.cloneNode(true); copy.hidden = false; copy.inert = true; copy.removeAttribute('id'); copy.querySelectorAll('[id]').forEach(e => e.removeAttribute('id'));
    copy.querySelectorAll('form').forEach(form => { form.removeAttribute('action'); form.removeAttribute('method'); });
    copy.querySelectorAll('input,select,textarea,button').forEach(e => { e.disabled = true; e.removeAttribute('name'); }); host.append(copy);
  }
  function render(value) {
    if (!state) return; state.value = value;
    if (calm()) { book.dataset.bookAngle = '0'; return; }
    leaf.style.transform = `rotateY(${(state.direction === 1 ? -1 : 1) * 180 * value}deg)`;
    leaf.style.setProperty('--turn-shade', String(Math.sin(Math.PI * value) * .36));
    leaf.style.setProperty('--turn-light', String(Math.max(0, Math.cos(Math.PI * value)) * .1));
    leaf.style.setProperty('--turn-shadow-x', String(Math.sin(Math.PI * value) * (state.direction === 1 ? -18 : 18)));
    book.dataset.bookAngle = String(Math.round(value * 180));
  }
  function begin(direction) {
    const target = index + stride() * direction;
    if (moving() || target < 0 || target >= pages.length) return false;
    state = { from: index, target, direction, value: 0 }; leaf.classList.toggle('sb-turn-prev', direction === -1);
    if (calm()) { leaf.hidden = true; synchronize(); return true; }
    const first = stride() === 1 ? pages[index] : pages[index + (direction === 1 ? 1 : 0)];
    const reverse = stride() === 1 ? pages[target] : pages[target + (direction === 1 ? 0 : 1)];
    cloneFace(first, front); cloneFace(reverse, back); leaf.hidden = false;
    pages.forEach(p => { p.hidden = true; p.inert = true; });
    if (stride() === 1) { pages[target].hidden = false; pages[target].dataset.bookSide = 'left'; }
    else {
      const left = direction === 1 ? index : target, right = direction === 1 ? target + 1 : index + 1;
      pages[left].hidden = false; pages[left].dataset.bookSide = 'left'; pages[right].hidden = false; pages[right].dataset.bookSide = 'right';
    }
    render(0); synchronize(); return true;
  }
  function finish(commit) {
    if (!state) return; const destination = commit ? state.target : state.from;
    tween?.kill(); tween = undefined; state = undefined; pointer = undefined; leaf.hidden = true; front.replaceChildren(); back.replaceChildren(); leaf.style.removeProperty('transform'); show(destination);
  }
  function settle(commit) {
    if (!state) return;
    if (calm() || !gsap) { finish(commit); return; }
    const end = commit ? 1 : 0, proxy = { value: state.value };
    tween = gsap.to(proxy, { value: end, duration: Math.max(.18, Math.abs(end - proxy.value) * .62), ease: 'power2.inOut', onUpdate: () => render(proxy.value), onComplete: () => finish(commit) });
  }
  async function loadAlbum(link) {
    if (moving()) return;
    loading = true; synchronize(); let failed = false; progress.textContent = 'Đang mở thêm những trang ảnh…';
    try {
      const response = await fetch(link.href, { credentials: 'same-origin', signal: abort.signal });
      if (!response.ok) throw Error('Album unavailable');
      const documentPage = new DOMParser().parseFromString(await response.text(), 'text/html'), incoming = documentPage.querySelector('[data-album-source]');
      const chapter = chapters.find(c => c.id === 'pet-album');
      if (!incoming || !chapter || Number(incoming.dataset.albumPage) <= Number(chapter.el.dataset.albumPage)) { location.assign(link.href); return; }
      const blocks = [...incoming.children].filter(b => b.matches('[data-book-block]') && !b.querySelector('.sb-overline'));
      if (!blocks.length || !blocks.some(b => b.classList.contains('sb-album-pair'))) throw Error('Album unavailable');
      chapter.blocks = chapter.blocks.filter(b => !b.hasAttribute('data-album-paging'));
      const added = blocks.map(b => document.importNode(b, true)); chapter.blocks.push(...added); chapter.el.dataset.albumPage = incoming.dataset.albumPage;
      loading = false; paginate(added[0]); book.dataset.albumLoadedThrough = incoming.dataset.albumPage;
    } catch (error) { failed = !disposed; }
    finally { loading = false; synchronize(); if (failed) progress.textContent += ' · Chưa tải được ảnh, hãy thử lại.'; }
  }
  function turn(direction) {
    if (moving()) return;
    // More album data is fetched only when requested, never full-resolution in bulk.
    const more = direction === 1 && pages.slice(index, index + stride()).flatMap(p => [...p.querySelectorAll('[data-album-next]')])[0];
    if (more) { loadAlbum(more); return; }
    if (begin(direction)) settle(true);
  }
  on(prev, 'click', () => turn(-1)); on(next, 'click', () => turn(1));
  on(frame, 'pointerdown', event => {
    if (moving() || !event.isPrimary || event.button !== 0 || window.getSelection()?.toString()) return;
    const corner = event.target.closest('[data-book-corner]');
    if (!corner && event.target.closest('a,button,input,select,textarea,label,form,[contenteditable]')) return;
    const rect = frame.getBoundingClientRect(), x = event.clientX - rect.left;
    const direction = corner ? (corner.dataset.bookCorner === 'next' ? 1 : -1) : x >= rect.width - 25 ? 1 : x <= 25 ? -1 : 0;
    if (!direction || !begin(direction)) return;
    event.preventDefault(); pointer = { id: event.pointerId, x: event.clientX, width: rect.width * (stride() === 1 ? .85 : .7), moved: false };
    frame.setPointerCapture(event.pointerId);
  });
  on(frame, 'pointermove', event => {
    if (!pointer || event.pointerId !== pointer.id || !state) return;
    const distance = (pointer.x - event.clientX) * state.direction;
    if (Math.abs(distance) > 6) pointer.moved = true;
    render(Math.max(0, Math.min(1, distance / pointer.width)));
  });
  function release(event, cancelled) {
    if (!pointer || pointer.id !== event.pointerId || !state) return;
    const id = pointer.id, commit = !cancelled && (!pointer.moved || state.value >= .42); pointer = undefined;
    if (frame.hasPointerCapture(id)) frame.releasePointerCapture(id); settle(commit);
  }
  on(frame, 'pointerup', e => release(e, false)); on(frame, 'pointercancel', e => release(e, true));
  on(frame, 'lostpointercapture', () => { if (pointer) { pointer = undefined; settle(false); } });
  for (const corner of corners) on(corner, 'click', event => { if (event.detail === 0) turn(corner.dataset.bookCorner === 'next' ? 1 : -1); });
  on(document, 'keydown', event => {
    if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey || document.activeElement?.closest('input,textarea,select,button,summary,[contenteditable],dialog[open]')) return;
    if (event.key === 'ArrowRight' || event.key === 'ArrowLeft') { event.preventDefault(); turn(event.key === 'ArrowRight' ? 1 : -1); }
  });
  function followHash() {
    const target = document.getElementById(location.hash.slice(1)); if (!target) return;
    if (target instanceof HTMLDetailsElement) { target.open = true; target.querySelector('summary')?.focus({ preventScroll: true }); return; }
    const page = target.closest('.sb-paper'); if (page) { if (state) finish(false); show(pages.indexOf(page)); }
  }
  on(book, 'click', event => {
    const dataPage = event.target.closest('[data-album-page-link]');
    if (dataPage && !event.ctrlKey && !event.metaKey) { event.preventDefault(); loadAlbum(dataPage); return; }
    const link = event.target.closest('a[href^="#"]'); if (!link) return;
    const target = document.getElementById(link.hash.slice(1)); if (target instanceof HTMLDetailsElement) target.open = true;
  });
  on(window, 'hashchange', followHash);
  const resize = new ResizeObserver(entries => {
    const width = Math.round(entries[0].contentRect.width); if (width === observedWidth) return; observedWidth = width;
    clearTimeout(resizeTimer); resizeTimer = setTimeout(() => { const keep = pages[index]?.querySelector('[data-book-block]'); paginate(keep); }, 120);
  });
  on(reduced, 'change', () => { if (state) finish(false); });
  on(window, 'pagehide', () => { disposed = true; tween?.kill(); clearTimeout(resizeTimer); resize.disconnect(); abort.abort(); });
  await document.fonts.ready;
  if (!disposed) { paginate(); resize.observe(frame); followHash(); }
}
