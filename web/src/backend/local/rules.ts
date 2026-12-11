import type { ConfigurationResult, PricingLine, PricingResponse } from '../../api/storefrontApi'
import { invalidField, notFound, rulesUnavailable } from './problems'
import type { LocalContext } from './storage'

/** The input of `ValidateConfiguration`. */
export interface ValidateInput {
  model: string
  selections: Record<string, string>
  qty: number
  customerId: string | null
  asOf: string
}

/** The input of `PriceLines`. */
export interface PriceInput {
  customerId: string
  asOf: string
  lines: PricingLine[]
}

interface RuntimeError {
  error: { status: number; field?: string; message: string }
}

function asRuntimeError(value: unknown): RuntimeError | undefined {
  if (typeof value === 'object' && value !== null && 'error' in value) return value as RuntimeError
  return undefined
}

async function call(
  ctx: LocalContext,
  name: 'validateConfiguration' | 'priceLines',
  input: ValidateInput | PriceInput,
): Promise<unknown> {
  let answer: string
  try {
    const runtime = await ctx.loadRuntime()
    answer = runtime[name](JSON.stringify(input))
  } catch (cause) {
    throw rulesUnavailable(
      `The in-browser rules could not run: ${cause instanceof Error ? cause.message : String(cause)}`,
    )
  }
  const parsed: unknown = JSON.parse(answer)
  const failure = asRuntimeError(parsed)
  if (failure) {
    if (failure.error.status === 404) throw notFound(failure.error.message)
    throw invalidField(failure.error.field ?? 'request', failure.error.message)
  }
  return parsed
}

/** Validates (and, with a customer, prices) a configuration in the C# rules. */
export async function validateInRuntime(
  ctx: LocalContext,
  input: ValidateInput,
): Promise<ConfigurationResult> {
  return (await call(ctx, 'validateConfiguration', input)) as ConfigurationResult
}

/** Prices lines in the C# rules. */
export async function priceInRuntime(
  ctx: LocalContext,
  input: PriceInput,
): Promise<PricingResponse> {
  return (await call(ctx, 'priceLines', input)) as PricingResponse
}
