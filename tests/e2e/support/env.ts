import { existsSync, readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'

/** Connection details for the running demo stack. */
export interface DemoEnv {
  apiUrl: string
  mockErpUrl: string
  adminToken: string
  mockErpClientId: string
  mockErpClientSecret: string
  mockErpUser: string
  mockErpPassword: string
}

const secretsPath = fileURLToPath(new URL('../../../.run/secrets.env', import.meta.url))

function readSecrets(): Record<string, string> {
  if (!existsSync(secretsPath)) return {}
  const values: Record<string, string> = {}
  for (const line of readFileSync(secretsPath, 'utf8').split(/\r?\n/)) {
    const match = /^\s*([A-Za-z_][A-Za-z0-9_]*)=(.*)$/.exec(line)
    if (match) values[match[1]] = match[2].replace(/^(["'])(.*)\1$/, '$2')
  }
  return values
}

function required(secrets: Record<string, string>, key: string): string {
  const value = process.env[key] || secrets[key]
  if (!value) {
    throw new Error(`${key} is not set: start the stack with ./dev.sh to create .run/secrets.env`)
  }
  return value
}

/** Reads `.run/secrets.env` (written by dev.sh) and applies the URL defaults; the environment wins. */
export function loadEnv(): DemoEnv {
  const secrets = readSecrets()
  return {
    apiUrl: process.env.API_URL ?? 'http://localhost:5080',
    mockErpUrl: process.env.MOCKERP_URL ?? 'http://localhost:5090',
    adminToken: required(secrets, 'DEMO_ADMIN_TOKEN'),
    mockErpClientId: required(secrets, 'MOCKERP_CLIENT_ID'),
    mockErpClientSecret: required(secrets, 'MOCKERP_CLIENT_SECRET'),
    mockErpUser: required(secrets, 'MOCKERP_SERVICE_USER'),
    mockErpPassword: required(secrets, 'MOCKERP_SERVICE_PASSWORD'),
  }
}
