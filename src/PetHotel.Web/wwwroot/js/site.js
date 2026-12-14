/* MyPet Lumina. Native forms own state; animation never decides an AUTH outcome. */
const abort = new AbortController();
const on = (target, name, fn, options = {}) => target?.addEventListener(name, fn, { ...options, signal: abort.signal });
const body = document.body;
body.classList.add('js-ready');
const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const saving = navigator.connection?.saveData === true;
// A shared policy pauses ambient motion during focused work, regardless of role or route.
const engaged = () => !!document.activeElement?.closest('input, select, textarea, dialog[open], [role=dialog]') || body.classList.contains('tray-open') || body.classList.contains('ws-sidebar-open') || !!document.querySelector('.ws-disclosure[open]') || !!document.querySelector('dialog[open]');
const gsap = window.gsap;
const motion = () => gsap && !reduced.matches && !saving;
const ctx = gsap?.context(() => {});
const tween = (target, vars) => ctx?.add(() => gsap.to(target, vars));
const cleanups = [];
let disposed = false;

for (const button of document.querySelectorAll('[data-password-toggle]')) {
  const field = document.getElementById(button.dataset.passwordToggle);
  if (!(field instanceof HTMLInputElement)) continue;
  button.hidden = false;
  on(button, 'click', () => {
    const visible = field.type === 'password';
    field.type = visible ? 'text' : 'password';
    button.setAttribute('aria-pressed', String(visible));
    button.querySelector('[data-toggle-label]').textContent = visible ? 'Ẩn' : 'Hiện';
  });
}
for (const form of document.querySelectorAll('form[data-auth-form]')) {
  const button = form.querySelector('button[type=submit]');
  const status = form.querySelector('[data-submit-status]');
  if (!button) continue;
  const initial = button.textContent;
  on(form, 'submit', event => {
    if (form.dataset.submitting === 'true') { event.preventDefault(); return; }
    form.dataset.submitting = 'true'; form.setAttribute('aria-busy', 'true');
    button.disabled = true; button.textContent = 'Đang gửi…';
    if (status) status.textContent = 'Đang xử lý yêu cầu của bạn.';
  });
  on(window, 'pageshow', () => {
    delete form.dataset.submitting; form.removeAttribute('aria-busy');
    button.disabled = false; button.textContent = initial;
    if (status) status.textContent = '';
  });
  const shuttle = form.querySelector('[data-cta-shuttle]');
  if (shuttle && !saving) {
    shuttle.hidden = false;
    let start = null, distance = 0, travel = 0;
    const reset = () => { start = null; distance = 0; shuttle.style.setProperty('--shuttle-x', '0px'); };
    on(shuttle, 'pointerdown', e => { if (e.button !== 0 || button.disabled) return; start = e.clientX; distance = 0; travel = Math.max(1, shuttle.parentElement.clientWidth - shuttle.offsetWidth - 12); shuttle.setPointerCapture(e.pointerId); e.preventDefault(); });
    on(shuttle, 'pointermove', e => { if (start === null) return; distance = Math.max(0, Math.min(travel, e.clientX - start)); shuttle.style.setProperty('--shuttle-x', `${distance}px`); });
    on(shuttle, 'pointerup', () => { if (start === null) return; const submit = distance >= travel * .76 || distance < 4; reset(); if (submit && !button.disabled) form.requestSubmit(button); });
    on(shuttle, 'pointercancel', reset);
    on(shuttle, 'lostpointercapture', reset);
    on(shuttle, 'click', e => { e.preventDefault(); e.stopPropagation(); });
  }
}
const errors = document.querySelector('[data-auth-errors]');
if (errors) {
  errors.focus();
  for (const link of errors.querySelectorAll('a[href^="#"]')) on(link, 'click', e => { const input = document.getElementById(link.hash.slice(1)); if (input) { e.preventDefault(); input.focus(); } });
}

// An ordinary native link remains beneath the orbital navigation enhancement.
const track = document.getElementById('dock-track');
const glider = document.getElementById('dock-active-glider');
const active = track?.querySelector('[data-dock-active]');
const syncDock = () => {
  if (!active || !glider) return;
  glider.hidden = false;
  glider.style.width = `${active.offsetWidth}px`;
  // Align immediately on first layout/fonts/resize so current-route text never outruns its background.
  const vars = { x: active.offsetLeft - 3, duration: 0, overwrite: true };
  if (gsap) tween(glider, vars); else { glider.style.transform = `translateX(${active.offsetLeft}px)`; glider.style.width = `${active.offsetWidth}px`; }
};
syncDock(); document.fonts.ready.then(() => { if (!disposed) syncDock(); }); on(window, 'resize', syncDock);
if (active && glider) {
  let start = null, origin = 0;
  on(glider, 'pointerdown', e => { if (e.button !== 0) return; start = e.clientX; origin = active.offsetLeft; glider.setPointerCapture(e.pointerId); });
  on(glider, 'pointermove', e => { if (start === null) return; const x = Math.max(0, Math.min(track.clientWidth - glider.clientWidth, origin + e.clientX - start)); if (gsap) gsap.set(glider, { x }); else glider.style.transform = `translateX(${x}px)`; });
  on(glider, 'pointerup', e => { if (start === null) return; const dragged = Math.abs(e.clientX - start) > 12; start = null; const x = e.clientX - track.getBoundingClientRect().left; const nearest = [...track.querySelectorAll('.dock-step')].sort((a,b) => Math.abs(a.offsetLeft+a.offsetWidth/2-x)-Math.abs(b.offsetLeft+b.offsetWidth/2-x))[0]; syncDock(); if (dragged && nearest instanceof HTMLAnchorElement) location.assign(nearest.href); });
  on(glider, 'pointercancel', () => { start = null; syncDock(); });
}

const toggle = document.getElementById('concierge-toggle');
const tray = document.getElementById('concierge-tray');
const close = document.getElementById('tray-close');
const scrim = document.getElementById('concierge-scrim');
const main = document.querySelector('main');
const footer = document.querySelector('footer');
let returnFocus;
function setTray(open) {
  if (open) returnFocus = document.activeElement;
  toggle.setAttribute('aria-expanded', String(open));
  body.classList.toggle('tray-open', open); tray.hidden = !open; scrim.hidden = !open;
  document.dispatchEvent(new Event('mypet:overlaychange'));
  main.inert = open; footer.inert = open;
  for (const child of document.getElementById('concierge-dock').children) child.inert = open;
  if (open) { if (motion()) ctx.add(() => gsap.fromTo(tray, { y: -18, opacity: 0, z: -30 }, { y: 0, opacity: 1, z: 0, duration: .42, clearProps: 'transform,opacity', ease: 'power3.out' })); close.focus(); }
  else returnFocus?.focus();
}
if (toggle && tray) {
  toggle.hidden = false;
  on(toggle, 'click', () => setTray(tray.hidden)); on(close, 'click', () => setTray(false)); on(scrim, 'click', () => setTray(false));
  on(document, 'keydown', e => {
    if (tray.hidden) return;
    if (e.key === 'Escape') { e.preventDefault(); setTray(false); }
    if (e.key === 'Tab') { const focusable = [...tray.querySelectorAll('a[href],button:not([disabled]),[tabindex="0"]')]; const i = focusable.indexOf(document.activeElement); if ((e.shiftKey && i <= 0) || (!e.shiftKey && i === focusable.length-1)) { e.preventDefault(); (e.shiftKey ? focusable.at(-1) : focusable[0]).focus(); } }
  });
}

const slides = [...document.querySelectorAll('.reel-slide')];
const pills = [...document.querySelectorAll('[data-space-pill]')];
const reel = document.getElementById('reel-viewport');
const range = document.getElementById('reel-scrubber');
const slots = [{x:0,y:0,z:34,rotationY:6,rotationX:1.5,scale:1,opacity:1},{x:76,y:-22,z:-95,rotationY:14,rotationX:2,scale:.9,opacity:.82},{x:138,y:-42,z:-210,rotationY:19,rotationX:2.5,scale:.8,opacity:.46},{x:-42,y:16,z:-155,rotationY:2,rotationX:1,scale:.85,opacity:.18}];
let slideIndex = 0;
function selectSlide(index, immediate = false) {
  if (!slides.length) return;
  slideIndex = (index + slides.length) % slides.length;
  slides.forEach((slide,i) => { const rel = (i-slideIndex+slides.length)%slides.length, slot = slots[rel]; slide.classList.toggle('is-front', rel === 0); slide.setAttribute('aria-hidden', String(rel !== 0)); slide.style.zIndex = String(10-rel*2); if (gsap) tween(slide,{...slot,duration:immediate || !motion()?0:.72,ease:'power3.out',overwrite:true}); else slide.style.transform = `translate3d(${slot.x}px,${slot.y}px,${slot.z}px) rotateY(${slot.rotationY}deg) scale(${slot.scale})`; });
  pills.forEach((p,i) => { p.classList.toggle('is-active',i===slideIndex);p.setAttribute('aria-pressed',String(i===slideIndex)); });
  if (range) range.value = slideIndex;
  document.getElementById('reel-status').textContent = pills[slideIndex].textContent;
}
selectSlide(0,true);
pills.forEach((p,i) => on(p,'click',()=>selectSlide(i)));
on(range,'input',()=>selectSlide(Number(range.value)));
on(document.getElementById('reel-prev'),'click',()=>selectSlide(slideIndex-1)); on(document.getElementById('reel-next'),'click',()=>selectSlide(slideIndex+1));
if (reel) { let start; on(reel,'pointerdown',e=>{start=e.clientX;reel.setPointerCapture(e.pointerId);}); on(reel,'pointerup',e=>{if(start!==undefined&&Math.abs(e.clientX-start)>36) selectSlide(slideIndex+(e.clientX<start?1:-1)); start=undefined;}); on(reel,'pointercancel',()=>{start=undefined;}); }
const desk = document.getElementById('auth-desk');
on(desk,'pointermove',e=>{ if(!motion() || e.pointerType!=='mouse') return; const rect=desk.getBoundingClientRect();desk.style.setProperty('--glow-x',`${e.clientX-rect.left}px`);desk.style.setProperty('--glow-y',`${e.clientY-rect.top}px`); },{passive:true});

// Public storytelling only; never attach ScrollTrigger to an AUTH form.
if (body.dataset.route === 'Index' && body.dataset.account !== 'true' && document.querySelector('[data-scroll-reveal]') && window.ScrollTrigger && gsap) {
  gsap.registerPlugin(window.ScrollTrigger);
  const media=gsap.matchMedia();
  media.add('(prefers-reduced-motion: no-preference)',()=>{ if(saving)return; gsap.from('[data-scroll-reveal]',{y:28,opacity:.6,duration:.8,ease:'power3.out',scrollTrigger:{trigger:'[data-scroll-reveal]',start:'top 90%',once:true}}); });
  cleanups.push(()=>media.revert());
}

const entranceTargets = document.querySelectorAll('.public-hero-copy,.public-hero-photo,[data-entrance-group] > *');
if (body.dataset.motionEntry === 'true' && motion() && entranceTargets.length) {
  ctx.add(()=>gsap.fromTo(entranceTargets,
    {y:12,opacity:.8},{y:0,opacity:1,duration:.36,stagger:.045,ease:'power3.out',clearProps:'transform,opacity'}));
}

// Native document navigation leaves forms and security redirects untouched.
// Shared workspace.js owns local menu/sidebar/chart animation.


on(window,'pagehide',()=>{disposed=true;abort.abort();cleanups.forEach(fn=>fn());ctx?.revert();document.getElementById('mp-curtain-loader')?.setAttribute('hidden','');},{once:true});
// A restored page keeps native controls; reload enhancements without replaying the first-entry veil.
window.addEventListener('pageshow',e=>{if(e.persisted)location.reload();});
for (const group of document.querySelectorAll('[data-cancellation-reason]')) {
  const choice = group.querySelector('select');
  const other = group.querySelector('[data-cancellation-other]');
  const detail = other.querySelector('textarea');
  const sync = () => {
    const custom = choice.value === 'other';
    other.hidden = !custom;
    detail.required = custom;
    detail.disabled = !custom;
  };
  choice.addEventListener('change', sync);
  sync();
}
for (const button of document.querySelectorAll('[data-bank-copy]')) {
  if (!navigator.clipboard) {
    button.hidden = true;
    continue;
  }
  button.addEventListener('click', async () => {
    try {
      await navigator.clipboard.writeText(button.dataset.bankCopy);
      button.textContent = 'Đã chép';
    } catch {
      button.textContent = 'Hãy sao chép trực tiếp';
    }
  });
}
