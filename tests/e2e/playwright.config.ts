import { defineConfig } from '@playwright/test';
import path from 'node:path';

const baseURL = process.env.G02_BASE_URL || 'http://127.0.0.1:5292';
if (baseURL !== 'http://127.0.0.1:5292') throw new Error('G02 browser checks require the task-owned local host.');
export default defineConfig({
  testDir: __dirname, testMatch: 'g02-support.spec.ts', fullyParallel: false, workers: 1, retries: 0,
  timeout: 60_000, expect: { timeout: 10_000 },
  outputDir: path.resolve(__dirname, '../../.git/g02-execution/playwright-results'),
  reporter: [['list'], ['junit', { outputFile: path.resolve(__dirname, '../../.git/g02-execution/g02-browser.xml') }]],
  use: { baseURL, browserName: 'chromium', headless: true, viewport: { width: 1440, height: 1000 },
    trace: 'off', screenshot: 'off', video: 'off', actionTimeout: 15_000 },
});
