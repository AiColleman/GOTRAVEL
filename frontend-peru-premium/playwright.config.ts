import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { defineConfig, devices } from '@playwright/test';

// Evita que proxies HTTP locales/corporativos intercepten sondas y peticiones E2E a localhost
process.env.NO_PROXY = 'localhost,127.0.0.1,::1';
process.env.no_proxy = 'localhost,127.0.0.1,::1';
delete process.env.HTTP_PROXY;
delete process.env.HTTPS_PROXY;
delete process.env.http_proxy;
delete process.env.https_proxy;

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const apiDir = path.resolve(__dirname, '../src/DMGoTravel.Api');
const apiDll = path.join(apiDir, 'bin', 'Debug', 'net10.0', 'DMGoTravel.Api.dll');

const cleanEnv: Record<string, string> = Object.fromEntries(
  Object.entries(process.env).filter(
    (entry): entry is [string, string] => typeof entry[1] === 'string'
  )
);

export default defineConfig({
  testDir: './e2e',
  timeout: 60_000,
  expect: { timeout: 12_000 },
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
            cwd: apiDir,
            url: 'http://localhost:5194/health',
            reuseExistingServer: !process.env.CI,
            timeout: 120_000,
            env: {
              ...cleanEnv,
              NO_PROXY: 'localhost,127.0.0.1,::1',
              Culqi__SecretKey: process.env.E2E_LIVE_CULQI ? (cleanEnv.Culqi__SecretKey ?? '') : 'sk_test_sample_e2e',
              Resend__ApiKey: process.env.E2E_LIVE_RESEND ? (cleanEnv.Resend__ApiKey ?? '') : 're_sample_e2e',
              RateLimiting__LoginPermitLimit: '120',
              RateLimiting__RegisterPermitLimit: '120',
              RateLimiting__CreateReservationPermitLimit: '120',
              RateLimiting__ForgotPasswordPermitLimit: '5',
            },
          },
        ]),
    {
      command: 'npm run dev',
      cwd: __dirname,
      url: 'http://localhost:5174',
      reuseExistingServer: !process.env.CI,
      timeout: 60_000,
      env: {
        ...cleanEnv,
        NO_PROXY: 'localhost,127.0.0.1,::1',
        VITE_CULQI_PUBLIC_KEY: process.env.E2E_LIVE_CULQI
          ? (cleanEnv.VITE_CULQI_PUBLIC_KEY ?? '')
          : 'sandbox_ac11',
      },
    },
  ],
});
