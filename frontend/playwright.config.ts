import { defineConfig, devices } from '@playwright/test'

// Runs against an app that is already up. By default that is the one from `docker compose up`.
export default defineConfig({
  testDir: 'e2e',
  forbidOnly: !!process.env.CI,
  reporter: 'list',
  use: {
    ...devices['Desktop Chrome'],
    baseURL: process.env.PPI_URL ?? 'http://localhost:8080',
    trace: 'retain-on-failure',
  },
})
