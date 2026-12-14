const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const path = require('node:path');
const { chromium } = require('@playwright/test');

async function smoke() {
  const [root, care, work] = process.argv.slice(2);
  const web = path.resolve(root, 'src', 'PetHotel.Web', 'wwwroot');
  const browser = await chromium.launch({
    channel: process.env.PETHOTEL_BROWSER_CHANNEL || (process.platform === 'win32' ? 'chrome' : undefined),
    headless: true
  });
  try {
    const page = await browser.newPage({ viewport: { width: 390, height: 844 }, reducedMotion: 'reduce', isMobile: true });
    await page.route('**/*', async route => {
      const url = new URL(route.request().url());
      if (url.hostname !== 'mypet.example.test') return route.abort();
      if (url.pathname === '/care') return route.fulfill({ path: care, contentType: 'text/html; charset=utf-8' });
      if (url.pathname === '/work') return route.fulfill({ path: work, contentType: 'text/html; charset=utf-8' });
      const asset = path.resolve(web, '.' + decodeURIComponent(url.pathname));
      if (!asset.startsWith(web + path.sep)) return route.abort();
      try {
        if ((await fs.stat(asset)).isFile()) return route.fulfill({ path: asset });
      } catch (error) {
        if (error.code !== 'ENOENT') throw error;
      }
      return route.fulfill({ status: 404, body: '' });
    });
    await page.goto('https://mypet.example.test/care', { waitUntil: 'domcontentloaded' });
    await page.getByRole('heading', { name: 'Chăm sóc Milo' }).waitFor();
    const disclosure = page.getByText('Ghi một lần chăm sóc', { exact: true });
    await disclosure.focus();
    await disclosure.press('Enter');
    await page.getByRole('button', { name: 'Lưu nhật ký' }).waitFor();
    const overflow = () => page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth + 1);
    assert.equal(await overflow(), false, 'Care page should fit a 390px viewport');
    await page.goto('https://mypet.example.test/work', { waitUntil: 'domcontentloaded' });
    await page.getByRole('heading', { name: 'Việc cần ưu tiên' }).waitFor();
    await page.getByRole('link', { name: /Chăm sóc trong ca/ }).waitFor();
    assert.equal(await overflow(), false, 'Work results should fit a 390px viewport');
    console.log('Chromium mobile care and queue smoke passed');
  } finally {
    await browser.close();
  }
}

smoke().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
