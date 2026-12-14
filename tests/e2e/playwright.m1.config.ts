import { defineConfig } from '@playwright/test';
import path from 'node:path';

// Separate M1 opt-in suite. G02's dedicated Playwright configuration is untouched.
const baseURL = process.env.M1_LOCAL_BASE_URL ?? 'http://127.0.0.1:5292';
if (!/^https?:\/\/(?:127\.0\.0\.1|localhost):\d+\/?$/.test(baseURL)) {
  throw new Error('M1 browser tests may target only a Human-approved loopback Kestrel port.');
}

export default defineConfig({
  testDir: __dirname, testMatch: 'm1-qa.spec.ts',
  fullyParallel: false, workers: 1, retries: 0,
  timeout: 60_000, expect: { timeout: 10_000 },
  outputDir: path.resolve(__dirname, '../../.git/m1-qa/playwright-results'),
  reporter: [['list']],
  use: { baseURL, browserName: 'chromium', headless: true,
    ignoreHTTPSErrors: true, viewport: { width: 1440, height: 900 },
    trace: 'off', screenshot: 'off', video: 'off', actionTimeout: 15_000 },
});
