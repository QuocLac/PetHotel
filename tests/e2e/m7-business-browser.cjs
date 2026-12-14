const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const path = require('node:path');
const { chromium } = require('playwright');

async function main() {
    const fixture = process.argv[2];
    assert(fixture && path.isAbsolute(fixture), 'Supply the absolute M7 browser fixture directory.');
    const web = path.resolve(__dirname, '../../src/PetHotel.Web/wwwroot');
    const origin = 'https://mypet-fixture.test';
    const pages = new Map([
        ['/Home/Admin', ['admin.html', 'ADMIN']],
        ['/Admin/BusinessPricing', ['pricing.html', null]],
        ['/Admin/OperatingResults', ['results.html', null]],
        ['/Admin/OperatingResults/Trends', ['trends.html', null]],
        ['/Admin/OperatingCosts', ['costs.html', null]],
        ['/Home/Staff', ['staff.html', 'STAFF']],
        ['/Home/Customer', ['customer.html', 'CUSTOMER']]
    ]);
    const browser = await chromium.launch({ channel: 'chrome' });
    try {
        for (const width of [390, 768, 1280, 1440]) {
            const context = await browser.newContext({ viewport: { width, height: 920 }, reducedMotion: 'reduce' });
            await context.route('**/*', async route => {
                const url = new URL(route.request().url());
                if (url.origin !== origin) return route.abort();
                const item = pages.get(url.pathname);
                if (item) return route.fulfill({ path: path.join(fixture, item[0]), contentType: 'text/html; charset=utf-8' });
                const resource = url.pathname === '/Account/Avatar' ? '/images/site/avatar-default.svg' : url.pathname;
                const file = path.resolve(web, '.' + decodeURIComponent(resource));
                if (!file.startsWith(web + path.sep)) return route.abort();
                try { await fs.access(file); }
                catch { return route.fulfill({ status: 404 }); }
                return route.fulfill({ path: file });
            });
            for (const [url, [fixtureFile, role]] of pages) {
                const page = await context.newPage();
                const errors = [];
                page.on('pageerror', error => errors.push(error.message));
                await page.goto(origin + url, { waitUntil: 'load' });
                const main = role ? page.locator('[data-role-dashboard=' + role + ']') : page.locator('.business-workspace');
                await main.waitFor();
                assert(!/sandbox|thử nghiệm|minh họa|dữ liệu mẫu|placeholder/i.test(await main.innerText()), url);
                const links = main.locator('a.m7-primary, a.m7-secondary, a.business-link, nav.business-tabs a');
                for (const link of await links.all()) {
                    assert.equal(await link.evaluate(a => getComputedStyle(a).textDecorationLine), 'none', url);
                }
                async function assertPageWidth() {
                    const dimensions = await page.evaluate(() => [document.documentElement.scrollWidth, document.documentElement.clientWidth]);
                    assert(dimensions[0] <= dimensions[1] + 2, url + ' has page-level horizontal overflow at ' + width);
                }
                await assertPageWidth();
                if (url.endsWith('BusinessPricing')) {
                    await page.getByText('Lập chương trình giá', { exact: true }).focus();
                    await page.keyboard.press('Enter');
                    await page.getByLabel('Tên chương trình').fill('Giá cuối tuần');
                    assert.equal(await page.getByLabel('Tên chương trình').inputValue(), 'Giá cuối tuần');
                    await assertPageWidth();
                    await page.getByText('Lập chương trình giá', { exact: true }).click();
                }
                if (url.endsWith('OperatingResults')) {
                    await page.getByText('Xem số liệu biểu đồ', { exact: true }).click();
                    assert(await page.getByRole('table', { name: '' }).count() >= 1);
                    await assertPageWidth();
                    await page.getByText('Xem số liệu biểu đồ', { exact: true }).click();
                }
                if (url.endsWith('OperatingCosts')) {
                    await page.getByText('Ghi nhận khoản chi', { exact: true }).focus();
                    await page.keyboard.press('Enter');
                    await page.locator('#entries').getByLabel('Tên khoản chi').fill('Tiền điện trong kỳ');
                    await assertPageWidth();
                    await page.getByText('Ghi nhận khoản chi', { exact: true }).click();
                }
                assert.deepEqual(errors, [], url);
                await page.evaluate(() => window.scrollTo(0, 0));
                await page.screenshot({ path: path.join(fixture, fixtureFile.replace('.html', '-' + width + '.png')) });
                console.log('PASS ' + url + ' · ' + width + ' px');
                await page.close();
            }
            await context.close();
        }
    } finally { await browser.close(); }
}

main().catch(error => { console.error(error); process.exitCode = 1; });
