import { defineConfig } from '@playwright/test';

const baseURL = 'http://127.0.0.1:4205';

export default defineConfig({
  testIgnore: '**/integrated/**',
  outputDir: './test-results/mock',
  use: { baseURL },
  webServer: {
    command: 'npm --prefix ../frontend start -- --configuration development --host 127.0.0.1 --port 4205',
    url: baseURL,
  },
  projects: [
    { name: 'desktop', use: { viewport: { width: 1440, height: 900 } } },
    { name: 'mobile', use: { viewport: { width: 390, height: 844 }, isMobile: true } },
  ],
});
