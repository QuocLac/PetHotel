const motion = window.matchMedia("(prefers-reduced-motion: reduce)");

function bindPages(journal) {
    const tabs = journal.querySelector("[data-care-tabs]");
    if (!tabs) return;

    const links = [...tabs.querySelectorAll("a")];
    const pages = links.map(link => document.getElementById(link.hash.slice(1)));
    if (pages.some(page => !page)) return;

    let active = 0;
    let turn;
    function openPage(next, focus, animate) {
        if (next < 0 || next >= pages.length) return;
        const direction = next < active ? -1 : 1;
        const changed = active !== next;
        active = next;
        links.forEach((link, index) => {
            const current = index === active;
            link.setAttribute("aria-selected", String(current));
            link.tabIndex = current ? 0 : -1;
            pages[index].hidden = !current;
        });
        if (focus) links[next].focus();
        if (changed && turn) turn.cancel();
        if (!changed || !animate || motion.matches || !pages[next].animate) return;
        turn = pages[next].animate([
            { opacity: .36, transform: `translateX(${direction * 18}px) scale(.992)` },
            { opacity: 1, transform: "translateX(0) scale(1)" }
        ], { duration: 420, easing: "cubic-bezier(.19, .74, .24, 1)" });
    }

    tabs.setAttribute("role", "tablist");
    links.forEach((link, index) => {
        link.id = `${pages[index].id}-tab`;
        link.setAttribute("role", "tab");
        link.setAttribute("aria-controls", pages[index].id);
        pages[index].setAttribute("role", "tabpanel");
        pages[index].setAttribute("aria-labelledby", link.id);
        link.addEventListener("click", event => {
            if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            event.preventDefault();
            openPage(index, false, true);
        });
        link.addEventListener("keydown", event => {
            const next = {
                ArrowLeft: (index + links.length - 1) % links.length,
                ArrowRight: (index + 1) % links.length,
                Home: 0,
                End: links.length - 1,
                " ": index
            }[event.key];
            if (next === undefined) return;
            event.preventDefault();
            openPage(next, true, true);
        });
    });

    const initial = pages.findIndex(page => `#${page.id}` === location.hash);
    openPage(initial < 0 ? 0 : initial, false, false);
    window.addEventListener("hashchange", () => openPage(pages.findIndex(page => `#${page.id}` === location.hash), false, false));

    let pointerStart;
    const panels = journal.querySelector("[data-care-pages]");
    panels.addEventListener("pointerdown", event => {
        if (event.pointerType !== "touch" || event.target.closest("a, button")) return;
        pointerStart = { x: event.clientX, y: event.clientY, id: event.pointerId };
    });
    panels.addEventListener("pointerup", event => {
        if (!pointerStart || pointerStart.id !== event.pointerId) return;
        const dx = event.clientX - pointerStart.x;
        const dy = event.clientY - pointerStart.y;
        pointerStart = undefined;
        if (Math.abs(dx) >= 55 && Math.abs(dx) > Math.abs(dy) * 1.5)
            openPage(active + (dx < 0 ? 1 : -1), false, true);
    });
    panels.addEventListener("pointercancel", () => { pointerStart = undefined; });
}

function bindClock(journal) {
    const clock = journal.querySelector("[data-care-clock]");
    if (!clock) return;
    const target = Number(clock.dataset.target);
    const started = Number(clock.dataset.start);
    const serverNow = Number(clock.dataset.now);
    if (!target || !serverNow) return;

    const initial = performance.now();
    const heading = journal.querySelector("[data-care-clock-heading]");
    const past = journal.querySelector("[data-care-clock-past]");
    const dial = clock.querySelector(".care-clock-dial");
    const toggle = clock.querySelector("[data-care-clock-toggle]");
    const numbers = ["first", "second", "third"].map(slot => clock.querySelector(`[data-care-clock-${slot}]`));
    const labels = ["first", "second", "third"].map(slot => clock.querySelector(`[data-care-clock-${slot}-label]`));
    let ticker;
    let paused = false;

    function stop() {
        window.clearInterval(ticker);
        ticker = undefined;
    }

    function update() {
        const now = serverNow + performance.now() - initial;
        const seconds = Math.max(0, Math.ceil((target - now) / 1000));
        if (seconds === 0) {
            stop();
            clock.hidden = true;
            heading.textContent = clock.dataset.pastLabel;
            past.hidden = false;
            return;
        }
        const days = Math.floor(seconds / 86400);
        const hours = Math.floor(seconds / 3600) % 24;
        const minutes = Math.floor(seconds / 60) % 60;
        const values = days > 0 ? [days, hours, minutes] : [hours, minutes, seconds % 60];
        const units = days > 0 ? ["ngày", "giờ", "phút"] : ["giờ", "phút", "giây"];
        numbers.forEach((node, index) => {
            node.textContent = String(values[index]).padStart(2, "0");
            labels[index].textContent = units[index];
        });
        const total = target - started;
        const progress = total > 0 ? Math.max(0, Math.min(100, 100 * (now - started) / total)) : 0;
        dial.style.setProperty("--care-clock-progress", `${progress}%`);
    }

    function start() {
        update();
        if (!clock.hidden && !document.hidden && ticker === undefined) ticker = setInterval(update, 1000);
    }
    clock.hidden = false;
    start();
    toggle.addEventListener("click", () => {
        paused = !paused;
        toggle.textContent = paused ? "Tiếp tục đếm" : "Tạm dừng";
        if (paused) stop();
        else start();
    });
    document.addEventListener("visibilitychange", () => {
        if (document.hidden) stop();
        else if (!paused && !clock.hidden) start();
    });
}

document.querySelectorAll("[data-stay-journey]").forEach(journal => {
    bindPages(journal);
    bindClock(journal);
});
