// Design-demo: a single arrival, action feedback, and native HTML fallbacks.
const controller = new AbortController(),
  on = (el, event, fn, opts = {}) =>
    el?.addEventListener(event, fn, { ...opts, signal: controller.signal });
const reduce = matchMedia("(prefers-reduced-motion: reduce)"),
  save = navigator.connection?.saveData,
  gsap = window.gsap;
const ctx = gsap?.context(() => {});
const syncAtmosphere = () => {
  const focused = document.activeElement?.closest(
    "input,textarea,select,dialog[open]",
  );
  document.body.dataset.atmosphere =
    reduce.matches || save
      ? "still"
      : document.hidden ||
          focused ||
          document.body.classList.contains("ws-ambient-paused")
        ? "paused"
        : "ambient";
};
on(document, "focusin", syncAtmosphere);
on(document, "focusout", () => queueMicrotask(syncAtmosphere));
on(document, "visibilitychange", syncAtmosphere);
on(document, "mypet:overlaychange", syncAtmosphere);
on(window, "pageshow", syncAtmosphere);
syncAtmosphere();
const hero = document.querySelector(".retreat-hero:not([data-brand-home] *)");
if (hero && gsap && !reduce.matches && !save) {
  ctx.add(() => {
    const intro = gsap.timeline({ defaults: { ease: "power3.out" } });
    intro
      .fromTo(
        ".retreat-hero-copy",
        { y: 20, opacity: 0.6 },
        { y: 0, opacity: 1, duration: 0.7, clearProps: "transform,opacity" },
        0,
      )
      .fromTo(
        ".retreat-window",
        { y: 30, rotation: 4, opacity: 0.5 },
        {
          y: 0,
          rotation: 2,
          opacity: 1,
          duration: 1,
          clearProps: "transform,opacity",
        },
        0.12,
      );
  });
}
const cards = [...document.querySelectorAll(".retreat-experience")].filter(card => !card.closest("[data-brand-home]"));
if (gsap && !reduce.matches && !save) {
  for (const card of cards) {
    const arrow = card.querySelector(".retreat-circle");
    on(card, "pointerenter", () =>
      ctx.add(() =>
        gsap.to(arrow, {
          x: 4,
          rotation: -35,
          duration: 0.24,
          overwrite: "auto",
        }),
      ),
    );
    on(card, "pointerleave", () =>
      ctx.add(() =>
        gsap.to(arrow, {
          x: 0,
          rotation: 0,
          duration: 0.24,
          overwrite: "auto",
        }),
      ),
    );
  }
}
on(reduce, "change", () => {
  if (reduce.matches) ctx?.revert();
  syncAtmosphere();
});
on(window, "pagehide", (event) => {
  ctx?.revert();
  if (!event.persisted) controller.abort();
});
