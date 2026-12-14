import { defineConfig } from '@playwright/test';
import path from 'node:path';
const baseURL = process.env.MYPET_BRAND_BASE_URL || 'http://127.0.0.1:8081';
const url = new URL(baseURL);
if (!['127.0.0.1','localhost'].includes(url.hostname)) throw new Error('Run brand QA against a local Web instance.');
export default defineConfig({
  testDir: __dirname, testMatch: 'brand-home.spec.ts', workers: 1, retries: 0, timeout: 45_000,
  outputDir: path.resolve(__dirname,'../../artifacts/brand-home/browser'),
  reporter: 'list', use: { baseURL, browserName: 'chromium', headless: true, viewport: { width: 1440, height: 900 } }
});
