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

/** One EDI document of GET /api/v1/ops/edi/documents, reduced to the fields the suite checks. */
export interface EdiDocumentRow {
  id: number
  partnerId: string
  direction: string
  type: string
  status: string
  poNumber: string | null
  webOrderNumber: string | null
}

/** Lists EDI documents through the ops route, newest first, filtered by order or type. */
export async function listEdiDocuments(filter: {
  webOrderNumber?: string
  type?: string
}): Promise<EdiDocumentRow[]> {
  const query = new URLSearchParams()
  if (filter.webOrderNumber) query.set('webOrderNumber', filter.webOrderNumber)
  if (filter.type) query.set('type', filter.type)
  return (await opsGet(`/api/v1/ops/edi/documents?${query}`)) as EdiDocumentRow[]
}
