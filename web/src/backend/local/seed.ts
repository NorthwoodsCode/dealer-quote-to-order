import customersJson from '@seed/customers.json'
import inventoryJson from '@seed/inventory.json'
import productsJson from '@seed/products.json'
import settingsJson from '@seed/settings.json'
import usersJson from '@seed/users.json'
import warehousesJson from '@seed/warehouses.json'
import type { Settings } from '../../api/storefrontApi'

/** A unit of measure in the seed. */
export interface SeedUnit {
  uom: string
  label: string
  factor: number
}

/** A product in the seed; the category is the enum name, such as `EntryDoors`. */
export interface SeedProduct {
  id: string
  name: string
  category: string
  description: string
  baseUom: string
  units: SeedUnit[]
  isConfigurable: boolean
  configuratorModel: string | null
  attributes: Record<string, string>
}

/** A ship-to address of a customer. */
export interface SeedShipTo {
  id: string
  name: string
  isDefault: boolean
}

/** A dealer customer in the seed. */
export interface SeedCustomer {
  id: string
  name: string
  shipTos: SeedShipTo[]
}

/** A demo user in the seed. */
export interface SeedUser {
  email: string
  displayName: string
  role: 'buyer' | 'ops'
  customerId: string | null
}

/** One stock level in the seed. */
export interface SeedStock {
  productId: string
  warehouseId: string
  quantity: number
}

/** A warehouse in the seed. */
export interface SeedWarehouse {
  id: string
  name: string
}

/** The seed data, typed. */
export const seed = {
  settings: settingsJson as unknown as Settings,
  products: productsJson as unknown as SeedProduct[],
  customers: customersJson as unknown as SeedCustomer[],
  users: usersJson as unknown as SeedUser[],
  inventory: inventoryJson as unknown as SeedStock[],
  warehouses: warehousesJson as unknown as SeedWarehouse[],
}

/** Finds a product by id. */
export function findProduct(id: string): SeedProduct | undefined {
  return seed.products.find((product) => product.id === id)
}

/** Finds a customer by id. */
export function findCustomer(id: string): SeedCustomer | undefined {
  return seed.customers.find((customer) => customer.id === id)
}
