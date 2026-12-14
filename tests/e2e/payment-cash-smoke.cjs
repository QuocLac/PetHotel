const assert = require('node:assert/strict');
const { chromium } = require('playwright');

async function run() {
    const [baseURL, booking] = process.argv.slice(2);
    assert.match(baseURL, /^http:\/\/127\.0\.0\.1:\d+$/);
    assert.match(booking, /^\/Staff\/Bookings\/[a-f0-9-]{36}$/);

    const browser = await chromium.launch({ channel: 'chrome', headless: true });
    try {
        const page = await browser.newPage({ baseURL, viewport: { width: 390, height: 844 }, reducedMotion: 'reduce' });
        await page.goto('/Account/Login?returnUrl=' + encodeURIComponent(booking));
        await page.locator('input[name="Email"]').fill('guest@example.invalid');
        await page.locator('input[name="Password"]').fill('Example123');
        await page.locator('form').filter({ has: page.locator('input[name="Password"]') }).locator('button[type="submit"]').click();
        await page.waitForURL(baseURL + booking);
        await page.getByRole('heading', { name: 'Quyết toán lưu trú' }).waitFor();
        await page.getByText('Ghi nhận tiền mặt', { exact: true }).click();
        const cash = page.locator('.payment-form').filter({ has: page.locator('input[name="cashReceived"]') });
        assert.equal(await cash.evaluate(form => getComputedStyle(form).animationName), 'none');
        await page.emulateMedia({ reducedMotion: 'no-preference' });
        assert.equal(await cash.evaluate(form => getComputedStyle(form).animationName), 'payment-enter');
        await cash.getByLabel('Số tiền (₫)').fill('120000');
        await cash.getByLabel('Đã nhận đủ tiền mặt tại quầy').check();
        const receipt = page.waitForResponse(response =>
            response.request().method() === 'POST' && response.url().endsWith(booking + '/Payments'));
        await cash.getByRole('button', { name: 'Xác nhận đã thu' }).click();
        assert.equal((await receipt).status(), 302);
        await page.waitForURL(baseURL + booking + '#booking-payment');
        assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), true);
    } finally {
        await browser.close();
    }
}

run().catch(error => { process.stderr.write(String(error)); process.exitCode = 1; });
