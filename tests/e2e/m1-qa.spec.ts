import { test, expect, Browser, BrowserContext, Page } from '@playwright/test';
import fs from 'node:fs';

type UserLogin = { Email: string; Password: string };
type M1PrivateFixture = {
  Customer: UserLogin;
  Admin?: UserLogin;
  Staff?: UserLogin;
  AlternateStaff?: UserLogin;
  Booking?: { RoomTypeId: string; PhysicalRoomId: string; CustomerPetIds: string[];
    StaffUserId: string; AlternateStaffUserId: string; From: string; To: string };
};

const privateFile = process.env.M1_PRIVATE_FIXTURE;
const fixture: M1PrivateFixture | null = privateFile
  ? JSON.parse(fs.readFileSync(privateFile, 'utf8').replace(/^\uFEFF/, ''))
  : null;
const enabled = process.env.M1_LOCAL_QA_GO === 'GO-M1-QA-LOOPBACK' && Boolean(fixture?.Customer);
const baseURL = process.env.M1_LOCAL_BASE_URL ?? 'http://127.0.0.1:5292';

async function localContext(browser: Browser, options: Parameters<Browser['newContext']>[0] = {}) {
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true, ...options });
  await context.route('**/*', async route => {
    const url = new URL(route.request().url());
    if (url.origin === new URL(baseURL).origin) await route.continue();
    else await route.abort();
  });
  return context;
}
async function login(context: BrowserContext, actor: UserLogin): Promise<Page> {
  const page = await context.newPage();
  await page.goto('/Account/Login');
  await page.getByLabel('Email', { exact: true }).fill(actor.Email);
  await page.locator('#Password').fill(actor.Password);
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  await expect(page).toHaveURL(/\/Home\/(Customer|Staff|Admin)/);
  return page;
}

test.describe('M1 QA — explicit opt-in, loopback only', () => {
  test.skip(!enabled, 'NOT_RUN: requires private M1 credentials and M1_LOCAL_QA_GO.');

  test('M1-QA-01: mouse hover, click and Escape return focus', async ({ browser }) => {
    const context = await localContext(browser);
    const page = await login(context, fixture!.Customer);
    const profile = page.locator('details.ws-profile-menu');
    const summary = profile.locator('summary');
    await summary.hover();
    await expect(profile).toHaveAttribute('open', '');
    await summary.click(); // First click after hover must not immediately close the menu.
    await expect(profile).toHaveAttribute('open', '');
    await summary.click(); // Next click explicitly toggles it closed.
    await expect(profile).not.toHaveAttribute('open', '');
    await summary.focus();
    await summary.press('Enter');
    await expect(profile).toHaveAttribute('open', '');
    await summary.press('Escape');
    await expect(profile).not.toHaveAttribute('open', '');
    await expect(summary).toBeFocused();
    await summary.press('ArrowDown');
    await expect(profile).toHaveAttribute('open', '');
    await expect(profile.locator('.ws-account-panel a').first()).toBeFocused();
    await page.keyboard.press('Escape');
    await expect(profile).not.toHaveAttribute('open', '');
    await expect(summary).toBeFocused();
    await context.close();
  });

  test('M1-QA-01: touch-only viewport retains native tap toggle', async ({ browser }) => {
    const context = await localContext(browser, {
      hasTouch: true, isMobile: true, viewport: { width: 390, height: 844 },
    });
    const page = await login(context, fixture!.Customer);
    const profile = page.locator('details.ws-profile-menu');
    const summary = profile.locator('summary');
    await expect(profile).not.toHaveAttribute('open', '');
    await summary.tap();
    await expect(profile).toHaveAttribute('open', '');
    await summary.tap();
    await expect(profile).not.toHaveAttribute('open', '');
    await context.close();
  });

  test('M1 health readiness checks the configured SQL connection, not just Kestrel', async ({ request }) => {
    const response = await request.get(baseURL + '/health/ready');
    expect(response.status()).toBe(200);
  });

  test('M1 G03-G04: real Customer → Admin → Staff reassignment and revocation',
    async ({ browser }) => {
      test.skip(!fixture?.Admin || !fixture?.Staff || !fixture?.AlternateStaff || !fixture?.Booking,
        'NOT_RUN: requires explicitly provided isolated M1 SQL fixture and all role credentials.');
      test.skip(process.env.M1_SQL_FLOW_GO !== 'GO-M1-ISOLATED-SQL',
        'NOT_RUN: database-writing booking scenario requires separate isolated SQL opt-in.');
      const data = fixture!.Booking!;
      const customerContext = await localContext(browser);
      const customer = await login(customerContext, fixture!.Customer);
      const params = new URLSearchParams({
        roomTypeId: data.RoomTypeId, from: data.From, to: data.To,
      });
      await customer.goto('/Customer/Bookings/New?' + params);
      for (const id of data.CustomerPetIds) await customer.locator(`input[name="PetIds"][value="${id}"]`).check();
      await customer.getByRole('button', { name: /Xem tổng tiền/ }).click();
      await expect(customer.locator('.booking-quote-table')).toBeVisible();
      await customer.locator('input[name="PriceAccepted"]').check();
      await customer.getByRole('button', { name: /Gửi yêu cầu/ }).click();
      await expect(customer).toHaveURL(/\/Customer\/Bookings\/[a-f0-9-]{36}$/i);
      const bookingPath = new URL(customer.url()).pathname;
      await expect(customer.locator('main .booking-pill')).toHaveText('Chờ xác nhận');

      const adminContext = await localContext(browser);
      const admin = await login(adminContext, fixture!.Admin!);
      const id = bookingPath.split('/').pop()!;
      await admin.goto('/Admin/Bookings/' + id);
      await admin.locator('select[name="roomId"]').selectOption(data.PhysicalRoomId);
      await admin.locator('select[name="staffId"]').first().selectOption(data.StaffUserId);
      await admin.getByRole('button', { name: /Xác nhận & phân công/ }).click();
      await expect(admin.locator('main .booking-pill')).toHaveText('Đã xác nhận');

      const staffContext = await localContext(browser);
      const staff = await login(staffContext, fixture!.Staff!);
      await staff.goto('/Staff/Bookings/' + id);
      await expect(staff.locator('main')).toContainText('Phòng');

      await admin.locator('select[name="staffId"]').selectOption(data.AlternateStaffUserId);
      const [reassigned] = await Promise.all([
        admin.waitForResponse(response => response.request().method() === 'POST' &&
          new URL(response.url()).pathname === '/Admin/Bookings/' + id + '/Reassign'),
        admin.getByRole('button', { name: /Cập nhật phân công/ }).click(),
      ]);
      expect(reassigned.status()).toBe(302);

      // Chromium may abort navigation on an empty 404. Read the HTTP response with the old Staff session.
      const revoked = await staff.request.get('/Staff/Bookings/' + id, {
        failOnStatusCode: false, maxRedirects: 0,
      });
      expect(revoked.status()).toBe(404);
      const otherContext = await localContext(browser);
      const other = await login(otherContext, fixture!.AlternateStaff!);
      await other.goto('/Staff/Bookings/' + id);
      await expect(other.locator('main')).toContainText('Phòng');
      await customer.goto(bookingPath);
      await expect(customer.locator('main .booking-pill')).toHaveText('Đã xác nhận');
      await Promise.all([otherContext.close(), staffContext.close(), adminContext.close(), customerContext.close()]);
    });
});
