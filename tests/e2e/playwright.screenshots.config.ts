import { defineConfig } from '@playwright/test'
import { fileURLToPath } from 'node:url'

// Captures the PNGs in docs/screenshots against the full-mode stack: `npm run screenshots`.
const repoRoot = fileURLToPath(new URL('../..', import.meta.url))
const webUrl = process.env.E2E_WEB_URL ?? 'http://localhost:5173'
const channel = process.env.E2E_BROWSER_CHANNEL
const inCi = Boolean(process.env.CI)

export default defineConfig({
  testDir: './screenshots',
  globalSetup: './support/wait-for-stack.ts',
  fullyParallel: false,
  workers: 1,
  retries: 0,
  // One test walks the whole storefront and ops flow and waits for the EDI processor, so it needs
  // more than the default 30 s.
  timeout: 180_000,
  reporter: [['list']],
  use: {
    baseURL: webUrl,
    ...(channel ? { channel } : {}),
    viewport: { width: 1280, height: 800 },
    deviceScaleFactor: 1,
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
