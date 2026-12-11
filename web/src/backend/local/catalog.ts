import type { Product, ProductCategory, ProductPage } from '../../api/storefrontApi'
import type { BackendResponse } from '../Backend'
import { invalid, notFound } from './problems'
import { findProduct, seed, type SeedProduct } from './seed'

const DEFAULT_PAGE_SIZE = 24
const MAX_PAGE_SIZE = 100
const MAX_QUERY_LENGTH = 100

/** The category names the contract accepts, in enum order. */
const CATEGORIES: ProductCategory[] = ['entryDoors', 'siding', 'trim', 'accessories']

function wire(category: string): ProductCategory {
  return (category.charAt(0).toLowerCase() + category.slice(1)) as ProductCategory
}

/** Shapes a seed product for the wire. */
export function toProduct(product: SeedProduct): Product {
  const result: Product = {
    id: product.id,
    name: product.name,
    category: wire(product.category),
    description: product.description,
    baseUom: product.baseUom as Product['baseUom'],
    units: product.units as Product['units'],
    isConfigurable: product.isConfigurable,
    attributes: product.attributes,
  }
  if (product.configuratorModel) result.configuratorModel = product.configuratorModel
  return result
}

function ordinal(a: string, b: string): number {
  return a < b ? -1 : a > b ? 1 : 0
}

function wholeNumber(text: string | null, fallback: number): number {
  if (text === null) return fallback
  return /^-?\d+$/.test(text) ? Number(text) : Number.NaN
}

/** `GET products`: the same search, filter, order and paging as the Api. */
export function listProducts(query: URLSearchParams): BackendResponse {
  const errors: Record<string, string[]> = {}
  const page = wholeNumber(query.get('page'), 1)
  const pageSize = wholeNumber(query.get('pageSize'), DEFAULT_PAGE_SIZE)
  const q = query.get('q')
  const category = query.get('category')

  if (!(page >= 1)) errors.page = ['page must be at least 1.']
  if (!(pageSize >= 1 && pageSize <= MAX_PAGE_SIZE)) {
    errors.pageSize = [`pageSize must be from 1 to ${MAX_PAGE_SIZE}.`]
  }
  if (q !== null && q.length > MAX_QUERY_LENGTH) {
    errors.q = [`q must be at most ${MAX_QUERY_LENGTH} characters.`]
  }
  let wanted: ProductCategory | undefined
  if (category) {
    wanted = CATEGORIES.find((name) => name.toLowerCase() === category.toLowerCase())
    if (!wanted) errors.category = [`category must be one of ${CATEGORIES.join(', ')}.`]
  }
  if (Object.keys(errors).length > 0) throw invalid(errors)

  const needle = q?.trim().toLowerCase() ?? ''
  const matches = seed.products
    .filter((product) => !wanted || wire(product.category) === wanted)
    .filter(
      (product) =>
        needle === '' ||
        product.id.toLowerCase().includes(needle) ||
        product.name.toLowerCase().includes(needle) ||
        product.description.toLowerCase().includes(needle),
    )
    .sort((a, b) => ordinal(a.name, b.name) || ordinal(a.id, b.id))
  const body: ProductPage = {
    items: matches.slice((page - 1) * pageSize, page * pageSize).map(toProduct),
    page,
    pageSize,
    total: matches.length,
  }
  return { status: 200, body }
}

/** `GET products/{id}`. */
export function getProduct(id: string): BackendResponse {
  const product = findProduct(id)
  if (!product) throw notFound(`No product '${id}'.`)
  return { status: 200, body: toProduct(product) }
}
