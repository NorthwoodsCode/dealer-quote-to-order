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

async function opsSend(method: 'PUT' | 'POST', path: string, body: unknown): Promise<unknown> {
  const env = loadEnv()
  const response = await fetch(`${env.apiUrl}${path}`, {
    method,
    headers: {
      Authorization: `Bearer ${env.adminToken}`,
      Accept: 'application/json',
      'Content-Type': 'application/json',
    },
    body: JSON.stringify(body),
  })
  if (!response.ok) {
    throw new Error(
      `${method} ${path} failed with HTTP ${response.status}: ${await response.text()}`,
    )
  }
  return response.json()
}

/** Flips the agent kill switch and the WebMCP flag through PUT /api/v1/ops/agent/settings. */
export async function setAgentSettings(update: {
  toolsEnabled?: boolean
  webMcpEnabled?: boolean
}): Promise<void> {
  await opsSend('PUT', '/api/v1/ops/agent/settings', update)
}

/** Starts a recorded agent run through POST /api/v1/ops/agent/replay. */
export async function startAgentReplay(taskId: string): Promise<void> {
  await opsSend('POST', '/api/v1/ops/agent/replay', { taskId })
}

/** Whether a recorded agent run is in progress, from GET /api/v1/agent/status. */
export async function agentReplayActive(): Promise<boolean> {
  const status = (await opsGet('/api/v1/agent/status')) as { replay: { active: boolean } }
  return status.replay.active
}

/** One row of GET /api/v1/ops/agent/audit, reduced to the fields the suite checks. */
export interface AgentAuditRow {
  channel: string
  tool: string
  outcome: string
  customerId: string | null
}

/** Lists agent audit rows through the ops route, newest first. */
export async function listAgentAudit(filter: { channel?: string } = {}): Promise<AgentAuditRow[]> {
  const query = new URLSearchParams()
  if (filter.channel) query.set('channel', filter.channel)
  return (await opsGet(`/api/v1/ops/agent/audit?${query}`)) as AgentAuditRow[]
}

/** Calls an agent route with a customer's dealer token and returns the HTTP status. */
export async function agentRouteStatus(path: string, customerId: string): Promise<number> {
  const env = loadEnv()
  const tokens = (await opsGet('/api/v1/ops/agent/tokens')) as {
    customerId: string
    token: string
  }[]
  const token = tokens.find((entry) => entry.customerId === customerId)?.token
  if (!token) throw new Error(`no dealer token for ${customerId}`)
  const response = await fetch(`${env.apiUrl}${path}`, {
    headers: { Authorization: `Bearer ${token}`, Accept: 'application/json' },
  })
  return response.status
}
