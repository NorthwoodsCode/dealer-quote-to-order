import { loadEnv } from './env'

/** One output record of an MI-style execute call. */
export type MiRecord = Record<string, string>

/** A confirmed customer order as listed by GET /_orders. */
export interface ErpOrder {
  orno: string
  cuno: string
  cuor: string | null
}

/** Gets a bearer token from the MockErp password grant. */
async function token(): Promise<string> {
  const env = loadEnv()
  const response = await fetch(`${env.mockErpUrl}/oauth/token`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
    body: new URLSearchParams({
      grant_type: 'password',
      client_id: env.mockErpClientId,
      client_secret: env.mockErpClientSecret,
      username: env.mockErpUser,
      password: env.mockErpPassword,
    }),
  })
  if (!response.ok) throw new Error(`MockErp token request failed with HTTP ${response.status}`)
  const body = (await response.json()) as { access_token: string }
  return body.access_token
}

async function authorizedGet(path: string): Promise<unknown> {
  const env = loadEnv()
  const response = await fetch(`${env.mockErpUrl}${path}`, {
    headers: { Authorization: `Bearer ${await token()}`, Accept: 'application/json' },
  })
  if (!response.ok) throw new Error(`MockErp GET ${path} failed with HTTP ${response.status}`)
  return response.json()
}

/** Calls OIS100MI/GetHead for a customer order number and returns its first record. */
export async function getOrderHead(orno: string): Promise<MiRecord> {
  const body = (await authorizedGet(
    `/M3/m3api-rest/v2/execute/OIS100MI/GetHead?ORNO=${encodeURIComponent(orno)}`,
  )) as { results: { records: MiRecord[]; errorMessage?: string }[] }
  const result = body.results[0]
  if (!result || result.records.length === 0) {
    throw new Error(
      `GetHead returned no record for ${orno}: ${result?.errorMessage ?? 'empty result'}`,
    )
  }
  return result.records[0]
}

/** Lists the confirmed orders held by the mock (GET /_orders). */
export async function listConfirmedOrders(): Promise<ErpOrder[]> {
  const body = (await authorizedGet('/_orders')) as { orders: ErpOrder[] }
  return body.orders
}
