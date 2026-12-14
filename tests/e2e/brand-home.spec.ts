import { test, expect } from '@playwright/test';

test('editorial home offers discovery before booking, without video', async ({ page }) => {
  const errors: string[]=[];
  page.on('pageerror',e=>errors.push(e.message));
  await page.goto('/');
  const home=page.locator('[data-brand-home]');
  await expect(home).toBeVisible();
  await expect(home.locator('h1')).toHaveCount(1);
  await expect(home.locator('video')).toHaveCount(0);
  await expect(home.locator('.mp-editorial-card')).toHaveCount(6);
  await home.locator('a[href="#home-services"]').click();
  await expect(page).toHaveURL(/#home-services$/);
  await expect(home.locator('#home-stay a[href="/Rooms"]').first()).toBeVisible();
  await expect(home.locator('#home-spa a[href="/Grooming"]').first()).toBeVisible();
  await expect(home.locator('#home-reviews')).toBeVisible();
  await home.locator('.retreat-faq summary').first().click();
  await expect(home.locator('.retreat-faq details').first()).toHaveAttribute('open','');
  expect(errors).toEqual([]);
});

test('desktop and mobile stay within viewport',async({page})=>{
  for(const viewport of [{width:1440,height:900},{width:1280,height:800},{width:390,height:844}]){
    await page.setViewportSize(viewport);await page.goto('/');
    await expect(page.locator('[data-brand-home] h1')).toBeVisible();
    expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1)).toBeTruthy();
  }
});

test('reduced motion preserves content and static images',async({page})=>{
  await page.emulateMedia({reducedMotion:'reduce'});await page.goto('/');
  const home=page.locator('[data-brand-home]');
  await expect(home.locator('.mp-welcome-main img')).toBeVisible();
  await expect(home.locator('.mp-welcome-main img')).toHaveCSS('transform','none');
  await expect(home.locator('.brand-scroll-progress')).toBeHidden();
  await expect(home.locator('#home-spa')).toBeVisible();
});

test('FAQ guide CTA has readable contrast and does not stretch across its header',async({page})=>{
  await page.setViewportSize({width:1440,height:900});
  await page.goto('/');
  const cta=page.locator('.mp-home-faq .mp-faq-cta');
  await expect(cta).toBeVisible();
  await expect(cta).toHaveAttribute('href','/Help');
  await expect(cta).toHaveCSS('color','rgb(255, 255, 255)');
  await expect(cta).toHaveCSS('background-color','rgb(33, 66, 56)');
  expect(await cta.evaluate(el=>el.getBoundingClientRect().width < el.parentElement!.getBoundingClientRect().width)).toBeTruthy();
  await cta.hover();
  await expect(cta).toHaveCSS('color','rgb(255, 255, 255)');
  await expect(cta).toHaveCSS('background-color','rgb(54, 93, 72)');
  await cta.focus();
  await expect(cta).toHaveCSS('color','rgb(255, 255, 255)');
  const question=page.locator('.mp-home-faq details').first();
  await question.locator('summary').click();
  await expect(question).toHaveAttribute('open','');
  await expect(question.locator('p')).toBeVisible();
  await question.locator('summary').click();
  await expect(question).not.toHaveAttribute('open','');
});


test('home mascot stays inline in care and uses a static fallback with reduced motion',async({page})=>{
  await page.emulateMedia({reducedMotion:'reduce'});
  await page.goto('/');
  const mascot=page.locator('#home-care [data-pet-mascot]');
  await expect(mascot).toHaveCount(1);
  await expect(page.locator('[data-pet-mascot]')).toHaveCount(1);
  await expect(mascot).toHaveCSS('position','relative');
  await expect(mascot).toHaveAttribute('data-mascot-renderer','fallback');
  await expect(mascot.locator('[data-mascot-fallback]')).toBeVisible();
  await expect(mascot.locator('[data-mascot-controls]')).toBeHidden();
  await expect(page.locator('[data-brand-home] video')).toHaveCount(0);
  const cta=page.locator('#home-care .mp-home-actions');
  const a=await cta.boundingBox(), b=await mascot.boundingBox();
  expect(a).not.toBeNull();expect(b).not.toBeNull();
  expect(b!.y).toBeGreaterThanOrEqual(a!.y+a!.height-1);
});
