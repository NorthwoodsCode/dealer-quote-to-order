import type { PricingLine } from '../../api/storefrontApi'
import type { BackendResponse } from '../Backend'
import { invalid, invalidField } from './problems'
import { priceInRuntime } from './rules'
import { findProduct } from './seed'
import { requireCustomer } from './session'
import type { LocalContext } from './storage'

const MAX_LINES = 50
const MAX_QUANTITY = 9999

/** `POST realtimepricing`: validates like the Api, then asks the C# rules for the prices. */
export async function getPricing(ctx: LocalContext, body: unknown): Promise<BackendResponse> {
  const customer = requireCustomer(
    ctx,
    'Pricing is scoped to a dealer customer; this user has none.',
  )
  const raw = (body as { lines?: unknown } | undefined)?.lines
  const lines = (Array.isArray(raw) ? raw : []) as Partial<PricingLine>[]
  if (lines.length < 1 || lines.length > MAX_LINES) {
    throw invalidField('lines', `lines must hold from 1 to ${MAX_LINES} entries.`)
  }

  const errors: Record<string, string[]> = {}
  lines.forEach((line, index) => {
    const product = line.productId ? findProduct(line.productId) : undefined
    if (!product) errors[`lines[${index}].productId`] = [`Unknown product '${line.productId}'.`]
    if (product && !product.units.some((unit) => unit.uom === line.uom)) {
      errors[`lines[${index}].uom`] = [`Product '${product.id}' is not sold in unit '${line.uom}'.`]
    }
    if (!Number.isInteger(line.qty) || line.qty! < 1 || line.qty! > MAX_QUANTITY) {
      errors[`lines[${index}].qty`] = [`qty must be from 1 to ${MAX_QUANTITY}.`]
    }
  })
  if (Object.keys(errors).length > 0) throw invalid(errors)

  const response = await priceInRuntime(ctx, {
    customerId: customer.id,
    asOf: ctx.now().toISOString(),
    lines: lines as PricingLine[],
  })
  return { status: 200, body: response }
}
