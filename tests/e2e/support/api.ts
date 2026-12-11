import { loadEnv } from './env'

/** Returns the demo to its seed state through POST /api/v1/ops/reset with the admin bearer token. */
export async function resetDemo(): Promise<void> {
  const env = loadEnv()
  const response = await fetch(`${env.apiUrl}/api/v1/ops/reset`, {
    method: 'POST',
    headers: { Authorization: `Bearer ${env.adminToken}`, Accept: 'application/json' },
  })
  if (!response.ok) {
    throw new Error(`demo reset failed with HTTP ${response.status}: ${await response.text()}`)
  }
}
