import { defineConfig } from '@playwright/test'
import { fileURLToPath } from 'node:url'

const repoRoot = fileURLToPath(new URL('../..', import.meta.url))
const webUrl = process.env.E2E_WEB_URL ?? 'http://localhost:5173'
const channel = process.env.E2E_BROWSER_CHANNEL
const inCi = Boolean(process.env.CI)

export default defineConfig({
  testDir: './specs',
  globalSetup: './support/wait-for-stack.ts',
  fullyParallel: false,
  workers: 1,
  retries: inCi ? 1 : 0,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: webUrl,
    ...(channel ? { channel } : {}),
    trace: 'on-first-retry',
    screenshot: 'only-on-failure',
  },
  projects: [{ name: 'chromium', use: { browserName: 'chromium' } }],
  webServer: {
    command: './dev.sh',
    cwd: repoRoot,
    url: webUrl,
    timeout: 180_000,
    reuseExistingServer: !inCi,
    stdout: 'pipe',
    gracefulShutdown: { signal: 'SIGTERM', timeout: 15_000 },
  },
})
