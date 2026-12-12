import type { AddCartLineRequest, Cart, CartLine, LineConfiguration } from '../../api/storefrontApi'
import type { components } from '../../api/schema'
import type { BackendResponse } from '../Backend'
import { invalid, invalidField, notFound } from './problems'
import { priceInRuntime, validateInRuntime } from './rules'
import { findProduct, type SeedCustomer } from './seed'
import { requireCustomer } from './session'
import { keys, readJson, writeJson, type LocalContext } from './storage'

type PriceBreak = components['schemas']['PriceBreak']
type PriceSource = components['schemas']['PriceSource']

const MAX_QUANTITY = 9999
const CURRENCY = 'USD'
const NO_CUSTOMER = 'Carts belong to a dealer customer; this user has none.'

/**
 * A cart line as kept in `localStorage`. It keeps the quantity breaks it was priced with, so a
 * quantity change and every cart read are answered here, without the WebAssembly runtime.
 */
export interface StoredLine {
  id: string
  productId: string
  productName: string
  uom: string
  qty: number
  /** Contract unit price below the first break, before adders. */
  baseUnitPrice?: number
  adderTotal: number
  breaks: PriceBreak[]
  priceSource?: PriceSource
  asOf?: string
  configuration?: LineConfiguration
}

/** A cart as kept in `localStorage`. */
export interface StoredCart {
  id: string
  customerId: string
  shipToId: string
  lines: StoredLine[]
  updatedAt: string
}

function round2(value: number): number {
  return Math.round(value * 100) / 100
}

/** The unit price at a quantity: the best matching break, plus adders. */
function unitPriceAt(line: StoredLine, qty: number): number | undefined {
  if (line.baseUnitPrice === undefined) return undefined
  const applicable = line.breaks.filter((priceBreak) => priceBreak.minQty <= qty)
  const best = applicable.reduce<number>(
    (price, priceBreak) => Math.min(price, priceBreak.unitPrice),
    line.baseUnitPrice,
  )
  return round2(best + line.adderTotal)
}

/** Shapes a stored line for the wire. */
export function presentLine(line: StoredLine): CartLine {
  const unitPrice = unitPriceAt(line, line.qty)
  const presented: CartLine = {
    id: line.id,
    productId: line.productId,
    productName: line.productName,
    uom: line.uom,
    qty: line.qty,
  }
  if (unitPrice !== undefined) {
    presented.unitPrice = unitPrice
    presented.extendedPrice = round2(unitPrice * line.qty)
    if (line.priceSource) presented.priceSource = line.priceSource
  }
  if (line.configuration) presented.configuration = line.configuration
  return presented
}

/** Loads the customer's cart, or makes and stores an empty one, so its id is stable like the Api's. */
export function loadCart(ctx: LocalContext, customer: SeedCustomer): StoredCart {
  const stored = readJson<StoredCart>(ctx.store, keys.cart(customer.id))
  if (stored) return stored
  const shipTo = customer.shipTos.find((candidate) => candidate.isDefault) ?? customer.shipTos[0]
  const cart: StoredCart = {
    id: ctx.newId(),
    customerId: customer.id,
    shipToId: shipTo.id,
    lines: [],
    updatedAt: ctx.now().toISOString(),
  }
  writeJson(ctx.store, keys.cart(customer.id), cart)
  return cart
}

/** Stores a cart, stamping the update time. */
export function saveCart(ctx: LocalContext, cart: StoredCart): void {
  cart.updatedAt = ctx.now().toISOString()
  writeJson(ctx.store, keys.cart(cart.customerId), cart)
}

/** Shapes a stored cart for the wire. */
export function presentCart(cart: StoredCart): Cart {
  const lines = cart.lines.map(presentLine)
  const presented: Cart = {
    id: cart.id,
    customerId: cart.customerId,
    shipToId: cart.shipToId,
    currency: CURRENCY,
    lines,
    updatedAt: cart.updatedAt,
    agentPrepared: false,
  }
  if (lines.every((line) => line.extendedPrice !== undefined)) {
    presented.subtotal = round2(lines.reduce((sum, line) => sum + line.extendedPrice!, 0))
  }
  const times = cart.lines.flatMap((line) => (line.asOf ? [line.asOf] : []))
  if (times.length > 0) presented.priceAsOf = times.reduce((a, b) => (a < b ? a : b))
  return presented
}

/** `GET carts/current`. */
export function getCart(ctx: LocalContext): BackendResponse {
  const customer = requireCustomer(ctx, NO_CUSTOMER)
  return { status: 200, body: presentCart(loadCart(ctx, customer)) }
}

async function priceNewLine(
  ctx: LocalContext,
  customerId: string,
  request: AddCartLineRequest,
  base: StoredLine,
): Promise<StoredLine> {
  const asOf = ctx.now().toISOString()
  const requested = { productId: request.productId, uom: request.uom, qty: request.qty }
  const lines = request.qty > 1 ? [requested, { ...requested, qty: 1 }] : [requested]
  const { results } = await priceInRuntime(ctx, { customerId, asOf, lines })
  const atQty = results[0]
  const atOne = results[results.length - 1]
  return {
    ...base,
    baseUnitPrice: atOne.unitPrice,
    breaks: atQty.breaks ?? [],
    priceSource: atQty.source,
    asOf: atQty.asOf,
  }
}

/**
 * Runs the rules for a configured line at its current quantity and stores what they answer. The
 * configured price depends on the quantity (the base product's breaks), so this runs when the
 * line is added and again when its quantity changes, as the Api reprices on every read.
 */
async function applyConfiguration(
  ctx: LocalContext,
  customerId: string,
  line: StoredLine,
  model: string,
  selections: Record<string, string>,
): Promise<void> {
  const result = await validateInRuntime(ctx, {
    model,
    selections,
    qty: line.qty,
    customerId,
    asOf: ctx.now().toISOString(),
  })
  if (result.violations.length > 0) {
    throw invalid({ configuration: result.violations.map((violation) => violation.message) })
  }
  const adderTotal = round2(result.price?.adders.reduce((sum, adder) => sum + adder.amount, 0) ?? 0)
  line.adderTotal = adderTotal
  line.configuration = {
    model: result.model,
    selections,
    derived: result.derived,
    adderTotal,
    leadTimeDays: result.leadTimeDays,
  }
  if (result.price) {
    line.baseUnitPrice = round2(result.price.total - adderTotal)
    line.priceSource = result.price.source
    line.asOf = result.price.asOf
  }
}

async function configureLine(
  ctx: LocalContext,
  customerId: string,
  request: AddCartLineRequest,
  base: StoredLine,
): Promise<StoredLine> {
  const configuration = request.configuration!
  const line: StoredLine = { ...base }
  await applyConfiguration(ctx, customerId, line, configuration.model, configuration.selections)
  return line
}

/** The configuration problems of a request, as the Api words them. */
function configurationErrors(
  productId: string,
  request: AddCartLineRequest,
  isConfigurable: boolean,
  model: string | null,
): string[] {
  const claimed = request.configuration
  if (!isConfigurable) {
    return claimed ? [`Product '${productId}' is not configurable.`] : []
  }
  if (!claimed?.model || !claimed.selections) {
    return [`Product '${productId}' needs a configuration with a model and selections.`]
  }
  if (claimed.model !== model) {
    return [`Product '${productId}' is configured with model '${model}', not '${claimed.model}'.`]
  }
  return []
}

/** `POST carts/current/cartlines`. */
export async function addLine(ctx: LocalContext, body: unknown): Promise<BackendResponse> {
  const customer = requireCustomer(ctx, NO_CUSTOMER)
  const request = (body ?? {}) as Partial<AddCartLineRequest>
  if (!request.productId?.trim()) throw invalidField('productId', 'productId is required.')
  const product = findProduct(request.productId)
  if (!product) throw notFound(`No product '${request.productId}'.`)

  const errors: Record<string, string[]> = {}
  if (!request.uom || !product.units.some((unit) => unit.uom === request.uom)) {
    errors.uom = [`Product '${product.id}' is not sold in unit '${request.uom}'.`]
  }
  const qtyValid =
    Number.isInteger(request.qty) && request.qty! >= 1 && request.qty! <= MAX_QUANTITY
  if (!qtyValid) errors.qty = [`qty must be from 1 to ${MAX_QUANTITY}.`]
  const full = request as AddCartLineRequest
  const configProblems = configurationErrors(
    product.id,
    full,
    product.isConfigurable,
    product.configuratorModel,
  )
  if (configProblems.length > 0) errors.configuration = configProblems
  if (Object.keys(errors).length > 0) throw invalid(errors)

  const cart = loadCart(ctx, customer)
  const base: StoredLine = {
    id: ctx.newId(),
    productId: product.id,
    productName: product.name,
    uom: full.uom,
    qty: full.qty,
    adderTotal: 0,
    breaks: [],
  }

  let stored: StoredLine
  if (product.isConfigurable) {
    stored = await configureLine(ctx, customer.id, full, base)
    cart.lines.push(stored)
  } else {
    const existing = cart.lines.find(
      (line) => !line.configuration && line.productId === product.id && line.uom === full.uom,
    )
    if (existing) {
      if (existing.qty + full.qty > MAX_QUANTITY) {
        throw invalidField(
          'qty',
          `Quantity in the cart cannot exceed ${MAX_QUANTITY} for one product and unit.`,
        )
      }
      existing.qty += full.qty
      stored = existing
    } else {
      stored = await priceNewLine(ctx, customer.id, full, base)
      cart.lines.push(stored)
    }
  }
  saveCart(ctx, cart)
  return { status: 201, body: presentLine(stored) }
}

const LINE_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

/** The Api binds `{id}` as a Guid, so anything else is a 400 before the lookup. */
function requireLineId(id: string): void {
  if (!LINE_ID.test(id)) throw invalid({ id: [`'${id}' is not a cart line id.`] })
}

/**
 * `PATCH carts/current/cartlines/{id}`. An unconfigured line picks the matching stored break; a
 * configured line goes back through the rules at the new quantity.
 */
export async function updateLine(
  ctx: LocalContext,
  id: string,
  body: unknown,
): Promise<BackendResponse> {
  const customer = requireCustomer(ctx, NO_CUSTOMER)
  requireLineId(id)
  const qty = (body as { qty?: number } | undefined)?.qty
  if (!Number.isInteger(qty) || qty! < 1 || qty! > MAX_QUANTITY) {
    throw invalidField('qty', `qty must be from 1 to ${MAX_QUANTITY}.`)
  }
  const cart = loadCart(ctx, customer)
  const line = cart.lines.find((candidate) => candidate.id === id)
  if (!line) throw notFound(`No cart line '${id}'.`)
  line.qty = qty!
  if (line.configuration) {
    await applyConfiguration(
      ctx,
      customer.id,
      line,
      line.configuration.model,
      line.configuration.selections,
    )
  }
  saveCart(ctx, cart)
  return { status: 200, body: presentLine(line) }
}

/** `DELETE carts/current/cartlines/{id}`. */
export function removeLine(ctx: LocalContext, id: string): BackendResponse {
  const customer = requireCustomer(ctx, NO_CUSTOMER)
  requireLineId(id)
  const cart = loadCart(ctx, customer)
  if (!cart.lines.some((line) => line.id === id)) throw notFound(`No cart line '${id}'.`)
  cart.lines = cart.lines.filter((line) => line.id !== id)
  saveCart(ctx, cart)
  return { status: 204 }
}
