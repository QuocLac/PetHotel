import { expect, test } from '@playwright/test';

test('Staff sees missing vaccine evidence and can enter a localized intake form', async ({ page }) => {
  const intake = process.env.M2_BROWSER_INTAKE;
  if (!intake || !/^\/Staff\/Bookings\/[a-f0-9-]{36}\/Intake\/[a-f0-9-]{36}$/.test(intake))
    throw new Error('M2 intake fixture route is required.');

  await page.goto('/Account/Login?returnUrl=' + encodeURIComponent(intake));
  await page.locator('input[name="Email"]').fill('guest@example.invalid');
  await page.locator('input[name="Password"]').fill('Example123');
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
  await expect(page).toHaveURL(new RegExp(intake + '$'));
  await expect(page.getByRole('heading', { name: 'Tiếp nhận Mây Trắng' })).toBeVisible();
  await expect(page.getByText('0/3 mũi đủ điều kiện')).toBeVisible();
  await expect(page.getByText('Chưa rõ hạn')).toBeVisible();
  await expect(page.locator('.care-hero')).toHaveCSS('animation-name', 'none');
  await page.emulateMedia({ reducedMotion: 'no-preference' });
  await expect(page.locator('.care-hero')).toHaveCSS('animation-name', 'care-arrive');
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await expect(page.getByRole('progressbar', { name: 'Mũi vaccine đủ điều kiện' })).toHaveAttribute('max', '3');

  const handoff = page.getByRole('navigation', { name: 'Các bước tiếp nhận' }).getByRole('link', { name: /Bàn giao/ });
  await handoff.click();
  await expect(handoff).toHaveAttribute('aria-current', 'location');
  await page.getByText('Đồ dùng gửi cùng bé').click();
  await expect(page.getByRole('group', { name: 'Vật dụng 2' })).toBeHidden();
  await page.getByRole('button', { name: '+ Thêm vật dụng' }).click();
  await expect(page.getByRole('group', { name: 'Vật dụng 2' })).toBeVisible();
  const first = page.getByRole('group', { name: 'Vật dụng 1' });
  await first.getByLabel('Tên vật dụng').fill('Dây dắt');
  await expect(page.getByText('1 món', { exact: true })).toBeVisible();
  await first.getByLabel('Số lượng').fill('1');
  await page.getByRole('checkbox', { name: 'Tôi đã đối chiếu mã đặt chỗ, người giao và đúng bé.' }).check();
  await page.getByLabel('Cân nặng tại quầy (kg)').fill('8,5');
  await page.getByLabel('Người đưa bé đến').fill('Khách QA');
  await page.getByLabel('Số liên hệ khi giao bé').fill('0901234567');
  await page.getByLabel('Tình trạng quan sát được').fill('Đã quan sát tại quầy');
  const responsePromise = page.waitForResponse(r => r.request().method() === 'POST' && r.url().endsWith(intake));
  await page.getByRole('button', { name: 'Xác nhận nhận bé' }).click();
  const response = await responsePromise;
  expect(response.status()).toBe(200);
  expect(await response.json()).toEqual({ weightKg: 8.5, identityConfirmed: true, healthDecision: 'CLEAR', belonging: 'Dây dắt' });
});
