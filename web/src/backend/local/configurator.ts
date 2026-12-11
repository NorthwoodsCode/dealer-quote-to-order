import type { BackendResponse } from '../Backend'
import { entryDoorSchema } from './entryDoorSchema'
import { invalidField, notFound } from './problems'
import { validateInRuntime } from './rules'
import { currentUser } from './session'
import type { LocalContext } from './storage'

const MAX_QUANTITY = 9999

/** `GET configurator/{model}/schema`. */
export function getSchema(model: string): BackendResponse {
  if (model !== entryDoorSchema.model) throw notFound(`No configurable model '${model}'.`)
  return { status: 200, body: entryDoorSchema }
}

/** `POST configurator/{model}/validate`: the C# rules decide; a signed-in buyer also gets a price. */
export async function validate(
  ctx: LocalContext,
  model: string,
  body: unknown,
): Promise<BackendResponse> {
  if (model !== entryDoorSchema.model) throw notFound(`No configurable model '${model}'.`)
  const request = body as { selections?: Record<string, string>; qty?: number } | undefined
  if (!request?.selections) throw invalidField('selections', 'selections is required.')
  const qty = request.qty ?? 1
  if (!Number.isInteger(qty) || qty < 1 || qty > MAX_QUANTITY) {
    throw invalidField('qty', `qty must be from 1 to ${MAX_QUANTITY}.`)
  }
  const result = await validateInRuntime(ctx, {
    model,
    selections: request.selections,
    qty,
    customerId: currentUser(ctx)?.customerId ?? null,
    asOf: ctx.now().toISOString(),
  })
  return { status: 200, body: result }
}
