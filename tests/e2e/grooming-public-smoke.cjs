const assert = require("node:assert/strict");
const { chromium } = require("@playwright/test");

async function main() {
    const origin = new URL(process.env.PETHOTEL_GROOMING_BASE_URL || "http://localhost:5063");
    if (!["localhost", "127.0.0.1"].includes(origin.hostname)) {
        throw new Error("Run this smoke check against a local MyPet host.");
    }

    const browser = await chromium.launch();
    try {
        const viewports = [{ width: 1440, height: 900 }, { width: 390, height: 844 }];
        for (const viewport of viewports) {
            const page = await browser.newPage({ viewport, reducedMotion: "reduce" });
            try {
                const response = await page.goto(new URL("/Grooming", origin).href);
                assert.equal(response.status(), 200);
                const heading = page.getByRole("heading", { level: 1, name: /Spa & Grooming/ });
                assert.equal(await heading.count(), 1);
                assert.ok(await heading.isVisible());
                const book = page.getByRole("link", { name: "Chọn giờ cho bé" });
                assert.ok(await book.isVisible());
                const overflow = await page.evaluate(() => document.documentElement.scrollWidth > innerWidth + 1);
                assert.equal(overflow, false);
                await book.focus();
                assert.ok(await book.evaluate(link => link === document.activeElement));
                await page.keyboard.press("Enter");
                await page.waitForURL(/\/Account\/Login/i);
                assert.equal(new URL(page.url()).searchParams.get("returnUrl"), "/Customer/Grooming/New");
                console.log("PASS public Grooming", viewport.width);
            } finally {
                await page.close();
            }
        }
    } finally {
        await browser.close();
    }
}
main().catch(error => {
    console.error(error.message);
    process.exitCode = 1;
});
