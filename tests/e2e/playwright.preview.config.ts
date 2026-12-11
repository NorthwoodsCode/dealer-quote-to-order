import { defineConfig } from '@playwright/test'
import { fileURLToPath } from 'node:url'

const repoRoot = fileURLToPath(new URL('../..', import.meta.url))
const baseURL = 'http://localhost:4173/dealer-quote-to-order/'
const channel = process.env.E2E_BROWSER_CHANNEL
const inCi = Boolean(process.env.CI)

export default defineConfig({
  testDir: './preview',
  fullyParallel: false,
  workers: 1,
  retries: inCi ? 1 : 0,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL,
    ...(channel ? { channel } : {}),
    serviceWorkers: 'allow',
    trace: 'on-first-retry',
    screenshot: 'only-on-failure',
  },
  projects: [{ name: 'chromium', use: { browserName: 'chromium' } }],
  webServer: {
    command: 'npm --prefix web run preview:serve',
    cwd: repoRoot,
    url: baseURL,
    timeout: 60_000,
    reuseExistingServer: !inCi,
    stdout: 'pipe',
  },
})
