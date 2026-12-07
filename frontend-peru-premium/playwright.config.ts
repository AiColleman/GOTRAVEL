import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { defineConfig, devices } from '@playwright/test';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const apiDir = path.resolve(__dirname, '../src/DMGoTravel.Api');
const apiDll = path.join(apiDir, 'bin', 'Debug', 'net10.0', 'DMGoTravel.Api.dll');

export default defineConfig({
  testDir: './e2e',
  timeout: 45_000,
  expect: { timeout: 10_000 },
  fullyParallel: false,
  workers: 1,
  retries: 0,
  reporter: [['list']],
  use: {
    baseURL: process.env.E2E_BASE_URL || 'http://localhost:5174',
    trace: 'off',
    screenshot: 'only-on-failure',
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'] },
    },
  ],
  webServer: [
    ...(process.env.E2E_FRONTEND_ONLY
      ? []
      : [
          {
            command: `dotnet "${apiDll}" --contentRoot "${apiDir}" --environment Development --urls http://localhost:5194`,
            url: 'http://localhost:5194/health',
            reuseExistingServer: true,
            timeout: 120_000,
          },
        ]),
    {
      command: 'npm run dev',
      url: 'http://localhost:5174',
      reuseExistingServer: true,
      timeout: 60_000,
    },
  ],
});
