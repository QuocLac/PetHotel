const assert = require("node:assert/strict");
const { chromium } = require("@playwright/test");

async function main() {
    const origin = new URL(process.env.PETHOTEL_GROOMING_BASE_URL || "http://localhost:5063");
    if (!["localhost", "127.0.0.1"].includes(origin.hostname)) throw new Error("Use local test host only");
    const email = process.env.PETHOTEL_GROOMING_CUSTOMER_EMAIL;
    const password = process.env.PETHOTEL_GROOMING_CUSTOMER_PASSWORD;
    if (!email || !password) throw new Error("Set local test customer email and password");
    const browser = await chromium.launch();
    try {
        for (const viewport of [{ width: 1440, height: 900 }, { width: 390, height: 844 }]) {
            const page = await browser.newPage({ viewport, reducedMotion: "reduce" });
            try {
                await page.goto(new URL("/Customer/Grooming/New", origin).href);
                await page.locator('input[name="Email"]').fill(email);
                await page.locator('input[name="Password"]').fill(password);
                await page.locator('form:has(input[name="Password"]) button[type="submit"]').first().click();
                await page.waitForURL(/\/Customer\/Grooming\/New/i);
                const cards = page.locator("[data-groom-service-card]");
                assert.ok(await cards.count() > 1, "Seed catalog and customer pets first");
                const sizes = await cards.evaluateAll(nodes => nodes.map(n => {
                    const r = n.getBoundingClientRect();
                    return [r.width, r.height];
                }));
                assert.ok(sizes.every(([w,h]) => Math.abs(w-sizes[0][0]) < 2 && Math.abs(h-sizes[0][1]) < 2));
                const pet = page.locator('select[name="PetId"]');
                await pet.selectOption({ index: 1 });
                const petId = await pet.inputValue();
                const note = page.locator('textarea[name="Note"]');
                await note.fill("Kiểm tra xem nhanh");
                const compatible = page.locator('[data-groom-service-card][data-compatible="true"]').first();
                const check = compatible.locator("[data-groom-selection]");
                const initial = await check.isChecked();
                const preview = compatible.locator("[data-groom-preview]");
                await preview.click();
                await page.locator("dialog[open] [data-groom-dialog-select]").click();
                assert.equal(await check.isChecked(), !initial);
                assert.equal(await pet.inputValue(), petId);
                assert.equal(await note.inputValue(), "Kiểm tra xem nhanh");
                assert.ok(await preview.evaluate(el => el === document.activeElement));
                await preview.click();
                await page.keyboard.press("Escape");
                assert.equal(await check.isChecked(), !initial);
                assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth + 1), false);
                console.log("PASS booking catalog", viewport.width);
            } finally { await page.close(); }
        }
    } finally { await browser.close(); }
}
main().catch(error => { console.error(error.message); process.exitCode = 1; });
