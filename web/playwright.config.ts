import { defineConfig } from '@playwright/test'
export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  workers: 3,
  retries: 0,
  timeout: 120000,
  expect: { timeout: 10000 },
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: 'http://127.0.0.1:5081',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  webServer: {
    command: 'dotnet run --project ../src/SharpMind.Api --no-build --no-launch-profile',
    url: 'http://127.0.0.1:5081/api/health/ready',
    timeout: 60000,
    reuseExistingServer: false,
    env: { ASPNETCORE_URLS: 'http://127.0.0.1:5081', ASPNETCORE_ENVIRONMENT: 'Testing' },
  },
})
