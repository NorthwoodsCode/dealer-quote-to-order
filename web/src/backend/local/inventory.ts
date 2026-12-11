import type { InventoryResponse, InventoryResult } from '../../api/storefrontApi'
import type { BackendResponse } from '../Backend'
import { invalid, invalidField } from './problems'
import { findProduct, seed } from './seed'
import type { LocalContext } from './storage'

const MAX_LINES = 50

/** `POST realtimeinventory`: stock per warehouse from the seed, in the base unit. */
export function getInventory(ctx: LocalContext, body: unknown): BackendResponse {
  const raw = (body as { productIds?: unknown } | undefined)?.productIds
  const ids: unknown[] = Array.isArray(raw) ? raw : []
  if (ids.length < 1 || ids.length > MAX_LINES) {
    throw invalidField('productIds', `productIds must hold from 1 to ${MAX_LINES} entries.`)
  }
  const errors: Record<string, string[]> = {}
  ids.forEach((id, index) => {
    if (typeof id !== 'string' || !findProduct(id)) {
      errors[`productIds[${index}]`] = [`Unknown product '${String(id)}'.`]
    }
  })
  if (Object.keys(errors).length > 0) throw invalid(errors)

  const asOf = ctx.now().toISOString()
  const results: InventoryResult[] = (ids as string[]).map((productId) => {
    const product = findProduct(productId)!
    return {
      productId,
      warehouses: seed.warehouses.flatMap((warehouse) => {
        const stock = seed.inventory.find(
          (level) => level.productId === productId && level.warehouseId === warehouse.id,
        )
        return stock
          ? [
              {
                warehouseId: warehouse.id,
                name: warehouse.name,
                available: stock.quantity,
                uom: product.baseUom,
              },
            ]
          : []
      }),
      source: 'simulated',
      asOf,
    }
  })
  const response: InventoryResponse = { results }
  return { status: 200, body: response }
}
