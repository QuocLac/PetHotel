import { defineConfig } from '@playwright/test';

const baseURL = process.env.M2_BROWSER_BASE;
if (!baseURL || !/^http:\/\/127\.0\.0\.1:\d+$/.test(baseURL)) {
  throw new Error('M2 browser smoke requires its test-owned loopback MVC fixture.');
}

export default defineConfig({
  testDir: __dirname,
  testMatch: 'm2-care.spec.ts',
  workers: 1,
  retries: 0,
  timeout: 30_000,
  outputDir: process.env.M2_BROWSER_OUTPUT,
  use: { baseURL, channel: 'chrome', headless: true, viewport: { width: 450, height: 860 }, reducedMotion: 'reduce' },
});
