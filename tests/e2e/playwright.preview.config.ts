import { defineConfig } from '@playwright/test'
import { fileURLToPath } from 'node:url'

// E2E_PREVIEW_PORT lets a run pick another port when 4173 is taken; the base path is fixed.
const port = Number(process.env.E2E_PREVIEW_PORT ?? 4173)
const baseURL = `http://localhost:${port}/dealer-quote-to-order/`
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
    // Run from web/ so Vite reads web/vite.config.ts and serves dist under the base path.
    command: `npx vite preview --port ${port} --strictPort`,
    env: { ...process.env, VITE_BACKEND: 'local' },
    cwd: fileURLToPath(new URL('../../web/', import.meta.url)),
    url: baseURL,
    timeout: 60_000,
    reuseExistingServer: !inCi,
    stdout: 'pipe',
  },
})
