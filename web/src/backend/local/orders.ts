import type {
  Order,
  OrderSubmitted,
  OrderSummary,
  SubmitOrderRequest,
} from '../../api/storefrontApi'
import type { BackendResponse } from '../Backend'
import { loadCart, presentLine, saveCart } from './cart'
import { forbidden, invalid, invalidField, notFound } from './problems'
import { seed } from './seed'
import { requireCustomer, requireUser } from './session'
import { keys, readJson, writeJson, type LocalContext } from './storage'

const MIN_KEY_LENGTH = 8
const MAX_KEY_LENGTH = 128
const MAX_PO_LENGTH = 20
const MAX_JOB_NAME_LENGTH = 30
const MAX_NOTES_LENGTH = 500
const ORDER_NUMBER = /^P-\d{6}$/
const NO_CUSTOMER = 'Orders belong to a dealer customer; this user has none.'

/** The one timeline message of a simulated order. */
export const SIMULATED_MESSAGE = 'Order kept in this browser; preview mode has no ERP'

interface StoredOrder {
  order: Order
  idempotencyKey: string
}

function loadOrders(ctx: LocalContext, customerId: string): StoredOrder[] {
  return readJson<StoredOrder[]>(ctx.store, keys.orders(customerId)) ?? []
}

function formatOrderNumber(sequence: number): string {
  return `P-${String(sequence).padStart(6, '0')}`
}

function nextSequence(ctx: LocalContext): number {
  const current = Number(ctx.store.getItem(keys.sequence) ?? '0')
  const next = (Number.isInteger(current) && current > 0 ? current : 0) + 1
  ctx.store.setItem(keys.sequence, String(next))
  return next
}

function accepted(order: Order): BackendResponse {
  const body: OrderSubmitted = { webOrderNumber: order.webOrderNumber, status: order.status }
  return { status: 202, body }
}

function validateRequest(
  request: Partial<SubmitOrderRequest>,
  shipToIds: string[],
  cartIsEmpty: boolean,
): Record<string, string[]> {
  const errors: Record<string, string[]> = {}
  const po = typeof request.poNumber === 'string' ? request.poNumber.trim() : ''
  if (po.length === 0) errors.poNumber = ['poNumber is required.']
  else if (po.length > MAX_PO_LENGTH) {
    errors.poNumber = [`poNumber has at most ${MAX_PO_LENGTH} characters.`]
  }
  if (request.jobName !== undefined && request.jobName.length > MAX_JOB_NAME_LENGTH) {
    errors.jobName = [`jobName has at most ${MAX_JOB_NAME_LENGTH} characters.`]
  }
  if (request.notes !== undefined && request.notes.length > MAX_NOTES_LENGTH) {
    errors.notes = [`notes has at most ${MAX_NOTES_LENGTH} characters.`]
  }
  const shipTo = request.shipToId?.trim()
  if (shipTo && !shipToIds.includes(shipTo)) {
    errors.shipToId = [`'${shipTo}' is not a ship-to of this customer.`]
  }
  if (cartIsEmpty) errors.cart = ['The cart is empty.']
  return errors
}

/** `POST orders`: checks the request, stores the order in this browser, and empties the cart. */
export function submitOrder(
  ctx: LocalContext,
  body: unknown,
  headers: Record<string, string> | undefined,
): BackendResponse {
  const customer = requireCustomer(ctx, NO_CUSTOMER)
  const key = new Headers(headers).get('Idempotency-Key')?.trim() ?? ''
  if (key.length < MIN_KEY_LENGTH || key.length > MAX_KEY_LENGTH) {
    throw invalidField(
      'Idempotency-Key',
      `The Idempotency-Key header is required and must have from ${MIN_KEY_LENGTH} to ${MAX_KEY_LENGTH} characters.`,
    )
  }
  const orders = loadOrders(ctx, customer.id)
  const repeated = orders.find((stored) => stored.idempotencyKey === key)
  if (repeated) return accepted(repeated.order)

  const request = (body ?? {}) as Partial<SubmitOrderRequest>
  const cart = loadCart(ctx, customer)
  const errors = validateRequest(
    request,
    customer.shipTos.map((shipTo) => shipTo.id),
    cart.lines.length === 0,
  )
  const unpriced = cart.lines.map(presentLine).filter((line) => line.unitPrice === undefined)
  if (unpriced.length > 0) {
    errors.cart = [
      ...(errors.cart ?? []),
      ...unpriced.map((line) => `${line.productName} has no price.`),
    ]
  }
  if (Object.keys(errors).length > 0) throw invalid(errors)

  const shipToId = request.shipToId?.trim() || cart.shipToId
  const shipTo = customer.shipTos.find((candidate) => candidate.id === shipToId)!
  const lines = cart.lines.map((stored, index) => {
    const line = presentLine(stored)
    return {
      lineNumber: index + 1,
      productId: line.productId,
      productName: line.productName,
      uom: line.uom,
      qty: line.qty,
      unitPrice: line.unitPrice!,
      extendedPrice: line.extendedPrice!,
      ...(line.configuration && { configuration: line.configuration }),
    }
  })
  const now = ctx.now().toISOString()
  const order: Order = {
    webOrderNumber: formatOrderNumber(nextSequence(ctx)),
    status: 'Submitted',
    source: 'web',
    poNumber: request.poNumber!.trim(),
    ...(request.jobName && { jobName: request.jobName }),
    ...(request.notes && { notes: request.notes }),
    customer: { id: customer.id, name: customer.name },
    shipTo: { id: shipTo.id, name: shipTo.name },
    lines,
    total: Math.round(lines.reduce((sum, line) => sum + line.extendedPrice, 0) * 100) / 100,
    currency: 'USD',
    submittedAt: now,
    timeline: [{ at: now, step: 'Simulated', message: SIMULATED_MESSAGE }],
  }
  writeJson(ctx.store, keys.orders(customer.id), [{ order, idempotencyKey: key }, ...orders])
  cart.lines = []
  saveCart(ctx, cart)
  return accepted(order)
}

function visibleOrders(ctx: LocalContext): StoredOrder[] {
  const user = requireUser(ctx)
  if (user.role === 'ops') {
    return seed.customers.flatMap((customer) => loadOrders(ctx, customer.id))
  }
  const customer = requireCustomer(ctx, NO_CUSTOMER)
  return loadOrders(ctx, customer.id)
}

function byNewest(a: StoredOrder, b: StoredOrder): number {
  return a.order.webOrderNumber < b.order.webOrderNumber ? 1 : -1
}

/** `GET orders`: newest first; an ops user sees every customer's orders. */
export function listOrders(ctx: LocalContext): BackendResponse {
  const summaries: OrderSummary[] = visibleOrders(ctx)
    .sort(byNewest)
    .map(({ order }) => ({
      webOrderNumber: order.webOrderNumber,
      status: order.status,
      poNumber: order.poNumber,
      ...(order.jobName && { jobName: order.jobName }),
      source: order.source,
      total: order.total,
      currency: order.currency,
      submittedAt: order.submittedAt,
    }))
  return { status: 200, body: summaries }
}

/** `GET orders/{webOrderNumber}`. */
export function getOrder(ctx: LocalContext, webOrderNumber: string): BackendResponse {
  const user = requireUser(ctx)
  if (!ORDER_NUMBER.test(webOrderNumber)) throw notFound(`No order '${webOrderNumber}'.`)
  const found = seed.customers
    .flatMap((customer) => loadOrders(ctx, customer.id))
    .find((stored) => stored.order.webOrderNumber === webOrderNumber)
  if (!found) throw notFound(`No order '${webOrderNumber}'.`)
  if (user.role !== 'ops' && found.order.customer.id !== user.customerId) {
    throw forbidden('This order belongs to another customer.')
  }
  return { status: 200, body: found.order }
}
