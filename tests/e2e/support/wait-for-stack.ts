import { loadEnv } from './env'

const deadlineMs = 120_000

async function answers(url: string): Promise<boolean> {
  try {
    const response = await fetch(url, { signal: AbortSignal.timeout(2_000) })
    return response.status < 500
  } catch {
    return false
  }
}

/**
 * Global setup: dev.sh brings the web app up before the Api is ready, so the web server URL alone
 * is not enough. Waits until MockErp, the Api and the web app all answer.
 */
export default async function waitForStack(): Promise<void> {
  const env = loadEnv()
  const webUrl = process.env.E2E_WEB_URL ?? 'http://localhost:5173'
  const targets = [`${env.mockErpUrl}/health`, `${env.apiUrl}/health`, webUrl]
  const deadline = Date.now() + deadlineMs
  for (const url of targets) {
    while (!(await answers(url))) {
      if (Date.now() > deadline)
        throw new Error(`${url} did not answer within ${deadlineMs / 1000}s`)
      await new Promise((resolve) => setTimeout(resolve, 500))
    }
  }
}
