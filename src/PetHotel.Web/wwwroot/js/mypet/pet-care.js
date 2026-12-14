const page = document.querySelector("[data-care-page]");

if (page) {
    const journeyLinks = [...page.querySelectorAll(".care-journey a")];
    const openRequestedSection = () => {
        const id = window.location.hash.slice(1);
        const section = id ? document.getElementById(id) : null;
        if (section instanceof HTMLDetailsElement) section.open = true;
        const target = section?.closest(".care-card") ?? section;
        const current = journeyLinks.find(link => link.hash === "#" + target?.id) ?? journeyLinks[0];
        journeyLinks.forEach(link => {
            if (link === current) link.setAttribute("aria-current", "location");
            else link.removeAttribute("aria-current");
        });
    };

    openRequestedSection();
    window.addEventListener("hashchange", openRequestedSection);
    page.querySelector("[data-care-feedback]")?.focus();

    const belongings = page.querySelector("[data-care-belongings]");
    const add = belongings?.querySelector("[data-care-add]");
    if (belongings && add) {
        const rows = [...belongings.querySelectorAll("[data-care-belonging]")];
        const counter = belongings.querySelector("[data-care-belonging-count]");
        const updateCount = () => {
            if (!counter) return;
            const count = rows.filter(row => row.querySelector('input[name$=".Name"]').value.trim()).length;
            counter.textContent = count + " món";
            counter.hidden = count === 0;
        };
        const lastFilled = rows.findLastIndex(row => [...row.querySelectorAll("input")].some(input => input.value.trim()));
        rows.forEach((row, index) => { row.hidden = index > Math.max(0, lastFilled); });
        add.hidden = !rows.some(row => row.hidden);
        updateCount();
        belongings.addEventListener("input", updateCount);
        add.addEventListener("click", () => {
            const next = rows.find(row => row.hidden);
            if (!next) return;
            next.hidden = false;
            next.classList.add("care-row-added");
            next.querySelector("input")?.focus();
            add.hidden = !rows.some(row => row.hidden);
        });
    }

    for (const upload of page.querySelectorAll("[data-care-upload]")) {
        const input = upload.querySelector('input[type="file"]');
        const preview = upload.querySelector("figure");
        const image = preview.querySelector("img");
        const caption = preview.querySelector("figcaption");
        let objectUrl;
        const updatePreview = () => {
            if (objectUrl) URL.revokeObjectURL(objectUrl);
            objectUrl = undefined;
            image.removeAttribute("src");
            preview.hidden = true;
            const file = input.files[0];
            if (!file || !["image/jpeg", "image/png"].includes(file.type) || file.size > 2 * 1024 * 1024) return;
            objectUrl = URL.createObjectURL(file);
            image.src = objectUrl;
            caption.textContent = file.name;
            preview.hidden = false;
        };
        input.addEventListener("change", updatePreview);
        updatePreview();
    }

    if (window.matchMedia("(prefers-reduced-motion: no-preference)").matches && "IntersectionObserver" in window) {
        const observer = new IntersectionObserver(entries => {
            for (const entry of entries) {
                if (!entry.isIntersecting) continue;
                entry.target.classList.add("care-enter");
                observer.unobserve(entry.target);
            }
        }, { threshold: .16 });

        page.querySelectorAll(".care-card").forEach(card => {
            if (card.getBoundingClientRect().top > window.innerHeight) observer.observe(card);
        });
    }
}
