import { defineConfig, devices } from '@playwright/test'
import { fileURLToPath } from 'node:url'

// E2E_PREVIEW_URL points the suite at a deployed preview (the Pages URL) and starts no server.
// Otherwise E2E_PREVIEW_PORT lets a run pick another port when 4173 is taken, and VITE_BASE_PATH
// must match the one the build used; its default is the same as in web/vite.config.ts and
// web/scripts/write-sw.mjs.
const liveUrl = process.env.E2E_PREVIEW_URL?.replace(/\/?$/, '/')
const port = Number(process.env.E2E_PREVIEW_PORT ?? 4173)
const basePath = process.env.VITE_BASE_PATH ?? '/dealer-quote-to-order/'
const baseURL = liveUrl ?? `http://localhost:${port}${basePath}`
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
  projects: [
    { name: 'chromium', use: { browserName: 'chromium' } },
    // Gate item: a phone-sized browser completes the order flow, and the guided tour. Two specs, one
    // phone profile.
    {
      name: 'phone',
      use: { ...devices['Pixel 7'] },
      testMatch: /(order-flow|tour)\.spec\.ts$/,
    },
  ],
  webServer: liveUrl
    ? undefined
    : {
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
