import type { Handler } from './renderApp'
import { json } from './renderApp'

export const opsSession = {
  user: { email: 'ops@example.test', displayName: 'Northwoods Ops', role: 'ops' },
}

export const partner = {
  id: 'BIGBOX',
  name: 'BigBox Home Centers',
  customerId: 'BIGBOX',
  version: '004010',
  interchangeQualifier: 'ZZ',
  interchangeId: 'BIGBOXDEMO',
  priceTolerancePercent: 2,
  priceVarianceAction: 'accept-at-contract',
  gs1CompanyPrefix: '9999990',
}

export const fixture = {
  name: 'price-variance',
  partnerId: 'BIGBOX',
  scenario: 'price-variance',
  title: 'Price variance: one line beyond the tolerance',
  content: 'ISA*00*SAMPLE~\nIEA*1*000000101~\n',
}

export const cleanFixture = {
  name: 'clean',
  partnerId: 'BIGBOX',
  scenario: 'clean',
  title: 'Clean order',
  content: 'ISA*00*CLEAN~\nIEA*1*000000101~\n',
}

export const segments = [
  { position: 1, id: 'ISA', elements: ['00', 'BIGBOXDEMO'] },
  { position: 2, id: 'ST', elements: ['850', '0001'] },
]

export const envelope = {
  status: 'accepted',
  interchangeControlNumber: '000000101',
  senderId: 'BIGBOXDEMO',
  receiverId: 'NWDEMOSUPPLY',
  errors: [],
}

export const purchaseOrder = {
  poNumber: '4500012348',
  purpose: '00',
  orderType: 'SA',
  poDate: '20261210',
  shipToLocationCode: '0007',
  lines: [
    {
      lineNumber: '1',
      qty: 60,
      uom: 'EA',
      unitPrice: 15.64,
      productIds: { BP: 'BB-1', VP: 'LAP-8-PINE' },
      description: 'Lap siding',
    },
  ],
  lineCountDeclared: 1,
}

export const mapping = {
  customerId: 'BIGBOX',
  shipToId: 'BIGBOX-DC07',
  hold: false,
  acknowledgmentType: 'AC',
  lines: [
    {
      poLineNumber: '1',
      buyerPartNumber: 'BB-1',
      productId: 'LAP-8-PINE',
      productName: 'Lap siding 8in pine',
      uom: 'EA',
      qty: 60,
      poUnitPrice: 15.64,
      contractUnitPrice: 14.7,
      unitPrice: 14.7,
      status: 'price-changed',
      reason: 'price variance',
      variancePercent: 6.39,
      dollarImpact: 56.4,
      withinTolerance: false,
    },
  ],
}

export const playgroundResult = {
  partnerId: 'BIGBOX',
  segments,
  envelope,
  document: purchaseOrder,
  mapping,
  ack997: 'ST*997*0001~\n',
  ack855: 'ST*855*0001~\n',
}

export const ediRoutes: Record<string, Handler> = {
  'GET /api/v1/sessions/current': () => json(opsSession),
  'GET /api/v1/edi/partners': () => json([partner]),
  'GET /api/v1/edi/fixtures': () => json([cleanFixture, fixture]),
}

export function documentSummary(extra: object = {}) {
  return {
    id: 4,
    partnerId: 'BIGBOX',
    direction: 'inbound',
    type: '850',
    status: 'Ordered',
    fileName: 'price-variance.850.edi',
    at: '2026-12-10T09:30:00Z',
    poNumber: '4500012348',
    webOrderNumber: 'W-000001',
    summary: '3 lines, 2 price changed',
    hasVariance: true,
    ...extra,
  }
}
