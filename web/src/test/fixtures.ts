import type { Handler } from './renderApp'
import { json } from './renderApp'

export const buyerSession = {
  user: { email: 'pat@example.test', displayName: 'Pat Buyer', role: 'buyer' },
  customer: { id: 'C-100', name: 'Pine Ridge Builders' },
  shipTo: { id: 'S-1', name: 'Pine Ridge Yard' },
}

export const signedInRoutes: Record<string, Handler> = {
  'GET /api/v1/sessions/current': () => json(buyerSession),
}

export const unitEa = { uom: 'EA', label: 'Each', factor: 1 }

export const stockedProduct = {
  id: 'TRIM-PINE-1X4',
  name: 'Pine trim 1x4',
  category: 'trim',
  description: 'Primed pine trim board.',
  baseUom: 'EA',
  units: [unitEa, { uom: 'PK', label: 'Pack of 6', factor: 6 }],
  isConfigurable: false,
  attributes: { length: '8 ft' },
}

export const doorProduct = {
  id: 'ENTRY-DOOR-SYS',
  name: 'Entry Door System',
  category: 'entryDoors',
  description: 'Configurable entry door.',
  baseUom: 'EA',
  units: [unitEa],
  isConfigurable: true,
  configuratorModel: 'entry-door',
  attributes: { family: 'Entry' },
}

export function priceResult(productId: string, unitPrice: number, extra: object = {}) {
  return {
    productId,
    uom: 'EA',
    qty: 1,
    unitPrice,
    extendedPrice: unitPrice,
    currency: 'USD',
    source: 'live',
    asOf: '2026-12-01T12:00:00Z',
    ...extra,
  }
}

export const cartLine = {
  id: '11111111-1111-4111-8111-111111111111',
  productId: 'TRIM-PINE-1X4',
  productName: 'Pine trim 1x4',
  uom: 'EA',
  qty: 2,
  unitPrice: 5,
  extendedPrice: 10,
  priceSource: 'live',
}

export function cartWith(lines: object[], extra: object = {}) {
  return {
    id: '22222222-2222-4222-8222-222222222222',
    customerId: 'C-100',
    shipToId: 'S-1',
    currency: 'USD',
    lines,
    subtotal: 10,
    updatedAt: '2026-12-01T12:00:00Z',
    ...extra,
  }
}
