const hero = document.querySelector("[data-groom-hero]");
const motion = window.gsap?.matchMedia();
if (hero && motion) {
    motion.add("(prefers-reduced-motion: no-preference)", () => {
        window.gsap.fromTo(hero.querySelector("img"), { scale: 1.045 }, {
            scale: 1, duration: 1.35, ease: "power2.out", clearProps: "transform"
        });
    });
    window.addEventListener("pagehide", () => motion.revert(), { once: true });
}

for (const form of document.querySelectorAll("[data-groom-assign]")) {
    const slot = form.querySelector("[data-groom-slot]");
    const staff = form.querySelector("[data-groom-staff]");
    if (!slot || !staff) continue;
    const updateStaff = () => {
        const available = new Set((slot.selectedOptions[0]?.dataset.staff || "").split(" "));
        for (const option of staff.options) {
            option.disabled = Boolean(option.value && !available.has(option.value));
        }
        if (staff.selectedOptions[0]?.disabled) staff.value = "";
    };
    slot.addEventListener("change", updateStaff);
    updateStaff();
}
