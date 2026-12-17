import { defineConfig } from '@playwright/test';
import browserConfig from './playwright.config';

const frontend = process.env.DOGFINDER_E2E_FRONTEND;
const api = process.env.DOGFINDER_E2E_API;
if (!frontend || !api || ![frontend, api].every(address => /^http:\/\/127\.0\.0\.1:\d+$/.test(address))) {
  throw new Error('Start the isolated stack with npm run test:integrated.');
}

export default defineConfig({
  testDir: './integrated',
  globalSetup: './integrated/setup.ts',
  outputDir: './test-results/integrated',
  use: { baseURL: frontend, locale: 'en-US', timezoneId: 'Europe/Warsaw' },
  projects: browserConfig.projects,
});
