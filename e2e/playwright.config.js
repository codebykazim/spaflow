const { randomBytes } = require('node:crypto');
const { defineConfig, devices } = require('@playwright/test');

// A separate database and ports, so a test run never touches development data.
const server =
  process.env.SPAFLOW_TEST_SQL ?? 'Server=localhost;Integrated Security=True;TrustServerCertificate=True';
const API = 'http://localhost:5081';
const WEB = 'http://localhost:5174';

// Fresh secrets for every run. Worker processes inherit the first value.
process.env.SPAFLOW_SEED_PASSWORD ??= `E2e-${randomBytes(12).toString('hex')}`;

module.exports = defineConfig({
  testDir: './tests',
  forbidOnly: !!process.env.CI,
  workers: 1,
  use: { baseURL: WEB, trace: 'retain-on-failure' },
  projects: [
    // Uses the installed Google Chrome, so no browser download is needed.
    { name: 'chrome', use: { ...devices['Desktop Chrome'], channel: 'chrome' } },
  ],
  webServer: [
    {
      command: `dotnet run --project ../backend/SpaFlow.Database -- seed && dotnet run --project ../backend/SpaFlow.Api --no-launch-profile --urls ${API}`,
      url: `${API}/health/live`,
      timeout: 180_000,
      env: {
        ASPNETCORE_ENVIRONMENT: 'Development',
        ConnectionStrings__SpaFlow: `${server};Database=SpaFlow_E2E`,
        SPAFLOW_SEED_PASSWORD: process.env.SPAFLOW_SEED_PASSWORD,
        Jwt__SigningKey: randomBytes(48).toString('base64'),
        Auth__LoginsPerMinute: '200',
        App__AllowedOrigins__0: WEB,
      },
    },
    {
      command: 'npm --prefix ../frontend run dev -- --port 5174 --strictPort',
      url: WEB,
      env: { API_PROXY_TARGET: API },
    },
  ],
});
