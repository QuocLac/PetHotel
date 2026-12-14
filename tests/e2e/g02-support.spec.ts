import { test, expect, Browser, BrowserContext, Page } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';

const root = path.resolve(__dirname, '../..');
const privateFile = process.env.G02_FIXTURE_PRIVATE;
const fixture = privateFile ? JSON.parse(fs.readFileSync(privateFile, 'utf8').replace(/^\uFEFF/, '')) : null;
const evidence = path.join(root, '.git/g02-execution');
const receipts: string[] = [];
let ticketPath = '', customerPath = '';
test.describe.configure({ mode: 'serial' });
test.skip(!fixture || process.env.G02_DEV_SQL_GO !== 'GO-G02-ONEPASS-01', 'NOT_RUN: native SQL fixture and G02 GO required.');
const guestEmail = () => fixture.GuestEmail;
async function safeContext(browser: Browser, options: Parameters<Browser['newContext']>[0] = {}) {
  const context = await browser.newContext({ baseURL: 'http://127.0.0.1:5292', ...options });
  await context.route('**/*', route => { const url = new URL(route.request().url()); return url.origin === 'http://127.0.0.1:5292' ? route.continue() : route.abort(); });
  return context;
}
async function login(context: BrowserContext, role: string) {
  const page = await context.newPage(); await page.goto('/Account/Login');
  await page.getByLabel('Email', { exact: true }).fill(fixture.Emails[role]);
  await page.locator('#Password').fill(fixture.Password);
  await Promise.all([page.waitForURL(/\/Home\//), page.getByRole('button', { name: 'Đăng nhập', exact: true }).click()]);
  return page;
}
async function compose(page: Page, name: string, email: string) {
  await page.goto('/Contact');
  const callback=page.locator('.sp-callback-option');
  if(await callback.count())await callback.locator('summary').click();
  await page.getByLabel('Tên của bạn', { exact: true }).fill(name);
  await page.getByLabel('Số điện thoại', { exact: true }).fill('0900000000');
  await page.locator('input[type=radio][value=EMAIL]').check(); await page.locator('#support-email').fill(email);
  await page.getByLabel('Bạn cần MyPet hỗ trợ điều gì?', { exact: true }).fill('Tôi muốn tìm hiểu không gian yên tĩnh cho mèo, cách chuẩn bị và chi phí lưu trú.');
  await page.locator('input[name=PurposeAcknowledged]').check();
  const result = page.waitForResponse(r => r.request().method() === 'POST' && r.url().endsWith('/Contact/SupportRequests'));
  await page.getByRole('button', { name: 'Gửi lời nhắn', exact: true }).click(); expect((await result).status()).toBe(303);
  await expect(page).toHaveURL(/\/Contact\/Received$/); await expect(page.getByRole('heading', { name: 'MyPet đã nhận lời nhắn.' })).toBeVisible();
  const code = (await page.locator('main dd').first().innerText()).trim(); receipts.push(code);
  fs.writeFileSync(path.join(evidence, 'browser-receipts.json'), JSON.stringify(receipts));
  expect(await page.locator('main').innerText()).not.toContain(email); return code;
}
test('Public journey reads approved SQL content and reaches a real contact form', async ({ browser }) => {
  const context = await safeContext(browser); const page = await context.newPage(); const errors: string[] = []; page.on('pageerror', e => errors.push(e.message));
  await page.goto('/About'); await expect(page.getByRole('heading', { level: 1 })).toHaveText('Bé có chốn nghỉ.Bạn có an tâm.');
  await expect(page.locator('.pi-welcome-photo img')).toBeVisible(); expect(await page.locator('.pi-welcome-photo img').evaluate((e: HTMLImageElement) => e.naturalWidth)).toBeGreaterThan(100);
  await page.getByRole('link', { name: 'Tìm hiểu không gian lưu trú', exact: true }).click(); await expect(page).toHaveURL(/\/Rooms$/); await expect(page.locator('.rc-room').first()).toBeVisible();
  await page.locator('.rc-room h2 a').first().click(); await page.getByRole('link', { name: 'Hỏi MyPet về không gian này', exact: true }).click();
  await expect(page).toHaveURL(/\/Contact\?context=ROOMS/); await expect(page.getByRole('link', { name: 'Tiếp tục nội dung đang xem' })).toHaveAttribute('href', /\/Rooms\//);
  await page.goto('/Policies/PRIVACY_POLICY'); await expect(page.locator('.pi-prose')).not.toBeEmpty();
  await page.goto('/Contact?context=POLICIES'); await expect(page.locator('form[action="/Contact/SupportRequests"]')).toBeVisible();
  expect(await page.locator('main').innerText()).not.toMatch(/demo|minh họa|fixture|NULL|môi trường thử nghiệm/i);
  // Human waived external destination verification for Development-only placeholders.
  // Assert rendered native link shapes only; the browser fixture still blocks external network calls.
  await expect(page.locator('main a[href^="tel:"]')).toHaveAttribute('href', 'tel:0000000000');
  await expect(page.locator('main a[href^="mailto:"]')).toHaveAttribute('href', 'mailto:support@mypet.invalid');
  await expect(page.locator('main a[href^="https://zalo.me/"]')).toHaveAttribute('href', 'https://zalo.me/0353905365');
  await expect(page.locator('main a[href^="https://www.google.com/maps/dir/"]')).toHaveCount(1);
  await page.screenshot({ path: path.join(evidence, 'native-contact-desktop.png'), fullPage: true }); expect(errors).toEqual([]); await context.close();
});
test('Guest submit is persisted and cannot be read by code or another browser', async ({ browser }) => {
  const context = await safeContext(browser); const page = await context.newPage(); await compose(page, 'Lê Kim An', guestEmail());
  await expect(page.locator('main')).not.toContainText('0900000000'); await page.screenshot({ path: path.join(evidence, 'native-guest-receipt.png') });
  const stranger = await safeContext(browser); const other = await stranger.newPage(); expect((await other.goto('/Contact/Received'))?.status()).toBe(404); expect((await other.goto('/Customer/Support'))?.status()).toBe(200); await expect(other).toHaveURL(/\/Account\/Login/);
  await stranger.close(); await context.close();
});
test('Admin assigns once, stale form conflicts, Staff starts and resolves, Admin closes', async ({ browser }) => {
  const adminContext = await safeContext(browser); const admin = await login(adminContext, 'Admin'); await admin.goto('/Admin/Support');
  await admin.getByLabel('Tìm theo mã yêu cầu').fill(receipts[0]); await admin.getByRole('button', { name: 'Tìm yêu cầu', exact: true }).click();
  ticketPath = await admin.locator('.sp-request-meta a').first().getAttribute('href') || ''; await admin.goto(ticketPath);
  const stale = await adminContext.newPage(); await stale.goto(ticketPath);
  await admin.getByLabel('Giao cho nhân viên', { exact: true }).selectOption(fixture.Users[3]);
  await Promise.all([admin.waitForResponse(r => r.request().method() === 'POST' && r.url().endsWith('/Assign')).then(r => expect(r.status()).toBe(303)), admin.getByRole('button', { name: 'Giao xử lý', exact: true }).click()]);
  await expect(admin.locator('.sp-details')).toContainText('Mai Thanh');
  await stale.getByLabel('Giao cho nhân viên', { exact: true }).selectOption(fixture.Users[4]);
  await Promise.all([stale.waitForResponse(r => r.request().method() === 'POST' && r.url().endsWith('/Assign')).then(r => expect(r.status()).toBe(409)), stale.getByRole('button', { name: 'Giao xử lý', exact: true }).click()]);
  await expect(stale.getByRole('alert')).toContainText('vừa được cập nhật'); await expect(stale.locator('.sp-details')).toContainText('Mai Thanh');
  const staffContext = await safeContext(browser); const staff = await login(staffContext, 'Staff'); await staff.goto('/Staff/Support'); await staff.getByRole('link', { name: receipts[0], exact: true }).click();
  await expect(staff.getByRole('button', { name: 'Bắt đầu xử lý', exact: true })).toBeVisible(); await staff.getByRole('button', { name: 'Bắt đầu xử lý', exact: true }).click();
  await staff.getByLabel('Kết quả trao đổi', { exact: true }).fill('Đã liên hệ và hướng dẫn khách chuẩn bị kỳ nghỉ cho bé, giải đáp chi phí lưu trú.');
  await staff.screenshot({ path: path.join(evidence, 'native-staff-work.png'), fullPage: true }); await staff.getByRole('button', { name: 'Hoàn tất xử lý', exact: true }).click(); await expect(staff).toHaveURL(/\/Staff\/Support$/);
  await admin.goto(ticketPath); await expect(admin.locator('.sp-resolution')).toContainText('Đã liên hệ');
  await admin.getByLabel('Lý do đóng', { exact: true }).selectOption('SUPPORT_FOLLOWUP_COMPLETED'); await admin.getByRole('button', { name: 'Xác nhận đóng yêu cầu', exact: true }).click();
  await expect(admin.locator('main .sp-status')).toHaveText('Đã đóng'); await admin.screenshot({ path: path.join(evidence, 'native-admin-closed.png'), fullPage: true });
  expect((await staff.goto(ticketPath.replace('/Admin/', '/Staff/')))?.status()).toBe(404); await staffContext.close(); await adminContext.close();
});
test('Customer owns only their support and can cancel without exposing internal notes', async ({ browser }) => {
  const ownerContext = await safeContext(browser); const owner = await login(ownerContext, 'Customer'); const code = await compose(owner, 'Nguyễn An', 'an@mypet.invalid');
  await owner.getByRole('link', { name: 'Theo dõi yêu cầu của tôi', exact: true }).click(); await owner.getByRole('link', { name: code, exact: true }).click(); customerPath = new URL(owner.url()).pathname;
  await expect(owner.locator('main')).not.toContainText('Kết quả trao đổi');
  const otherContext = await safeContext(browser); const other = await login(otherContext, 'Other'); expect((await other.goto(customerPath))?.status()).toBe(404); expect((await other.goto('/Admin/Support'))?.status()).toBe(403);
  await owner.getByText('Tôi không cần hỗ trợ nữa', { exact: true }).click(); await owner.getByRole('button', { name: 'Xác nhận đóng yêu cầu', exact: true }).click(); await expect(owner.locator('main .sp-status')).toHaveText('Đã đóng');
  await expect(owner.locator('main')).not.toContainText('Đã xử lý:'); await owner.screenshot({ path: path.join(evidence, 'native-customer-history.png'), fullPage: true });
  await otherContext.close(); await ownerContext.close();
});
test('Validation remains local to the field and no receipt appears on a failed write', async ({ browser }) => {
  const context = await safeContext(browser); const page = await context.newPage(); await page.goto('/Contact');
  await page.getByLabel('Tên của bạn', { exact: true }).fill('Lê Kim An'); await page.getByLabel('Số điện thoại', { exact: true }).fill('bad'); await page.getByLabel('Bạn cần MyPet hỗ trợ điều gì?', { exact: true }).fill('Tôi muốn hỏi về dịch vụ lưu trú.'); await page.locator('input[name=PurposeAcknowledged]').check();
  await Promise.all([page.waitForResponse(r => r.request().method() === 'POST' && r.url().endsWith('/SupportRequests')).then(r => expect(r.status()).toBe(422)), page.getByRole('button', { name: 'Gửi lời nhắn', exact: true }).click()]);
  await expect(page.locator('#support-phone')).toHaveAttribute('aria-invalid', 'true'); await expect(page.locator('#support-phone-error')).not.toBeEmpty(); await expect(page.locator('#support-message')).toHaveValue('Tôi muốn hỏi về dịch vụ lưu trú.');
  expect((await page.goto('/Contact/Received'))?.status()).toBe(404); await context.close();
});
test('Native no-JavaScript form, 320px, keyboard, zoom and reduced motion stay usable', async ({ browser }) => {
  const context = await safeContext(browser, { javaScriptEnabled: false, reducedMotion: 'reduce', viewport: { width: 320, height: 740 } }); const page = await context.newPage();
  await page.goto('/Contact'); await expect(page.getByRole('heading', { name: 'Để MyPet liên hệ lại', exact: true })).toBeVisible(); await page.screenshot({ path: path.join(evidence, 'native-contact-320-nojs.png'), fullPage: true });
  await compose(page, 'Lê Kim An', guestEmail()); await context.close();
  const keyboardContext = await safeContext(browser, { reducedMotion: 'reduce', viewport: { width: 640, height: 900 } }); const keyboard = await keyboardContext.newPage(); await keyboard.goto('/About');
  await keyboard.keyboard.press('Tab'); await expect(keyboard.getByRole('link', { name: 'Đến nội dung chính' })).toBeFocused(); await keyboard.keyboard.press('Enter');
  await keyboard.goto('/Contact'); await keyboard.locator('html').evaluate(e => { (e as HTMLElement).style.zoom = '2'; });
  expect(await keyboard.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1)).toBe(true); await keyboard.getByLabel('Tên của bạn', { exact: true }).focus(); await expect(keyboard.getByLabel('Tên của bạn', { exact: true })).toBeFocused(); await keyboardContext.close();
});
test('Role queues and accepted room and pet pages keep usable navigation on mobile', async ({ browser }) => {
  for (const role of ['Admin', 'Staff', 'Customer']) {
    const context = await safeContext(browser, { viewport: { width: 320, height: 740 }, reducedMotion: 'reduce' }); const page = await login(context, role);
    await page.goto(`/${role}/Support`); await expect(page.locator('h1')).toBeVisible(); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBe(true); await page.screenshot({ path: path.join(evidence, `native-${role.toLowerCase()}-320.png`), fullPage: true });
    if (role === 'Customer') { await page.goto('/Customer/Pets'); await expect(page.locator('main')).toContainText('Mây'); }
    if (role === 'Admin') { await page.goto('/Admin/Inventory/Types'); await expect(page.locator('main')).not.toBeEmpty(); }
    if (role === 'Staff') { await page.goto('/Staff/Rooms'); await expect(page.locator('main')).not.toBeEmpty(); }
    await context.close();
  }
});
test('Installed Playwright CLI independently navigates the native public journey', async () => {
  const cli = path.join(process.env.APPDATA!, 'npm/playwright-cli.cmd'); const logs: string[] = [];
  const run = (args: string) => logs.push(execFileSync(process.env.ComSpec || 'cmd.exe', ['/d', '/s', '/c', `""${cli}" -s=g02-native ${args}"`], { cwd: root, encoding: 'utf8', timeout: 30_000, windowsVerbatimArguments: true }));
  try { run('open http://127.0.0.1:5292/About'); run('goto http://127.0.0.1:5292/Contact'); run('resize 320 740'); run('snapshot'); run('screenshot --filename=.git/g02-execution/native-cli-contact.png'); } finally { run('close'); fs.writeFileSync(path.join(evidence, 'playwright-cli-receipt.txt'), logs.join('\n')); }
  expect(logs.join('\n')).toContain('Liên hệ MyPet');
});
