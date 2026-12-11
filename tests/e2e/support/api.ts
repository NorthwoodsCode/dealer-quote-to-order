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

/** One row of GET /api/v1/ops/integration-log, reduced to the fields the suite checks. */
export interface IntegrationLogRow {
  id: number
  transaction: string
  outcome: string
  traceId: string
  webOrderNumber: string | null
}

async function opsGet(path: string): Promise<unknown> {
  const env = loadEnv()
  const response = await fetch(`${env.apiUrl}${path}`, {
    headers: { Authorization: `Bearer ${env.adminToken}`, Accept: 'application/json' },
  })
  if (!response.ok) {
    throw new Error(`GET ${path} failed with HTTP ${response.status}: ${await response.text()}`)
  }
  return response.json()
}

/** Lists integration log rows through the ops route, newest first, filtered by trace id or web order number. */
export async function listIntegrationLog(filter: {
  traceId?: string
  webOrderNumber?: string
}): Promise<IntegrationLogRow[]> {
  const query = new URLSearchParams()
  if (filter.traceId) query.set('traceId', filter.traceId)
  if (filter.webOrderNumber) query.set('webOrderNumber', filter.webOrderNumber)
  return (await opsGet(`/api/v1/ops/integration-log?${query}`)) as IntegrationLogRow[]
}
