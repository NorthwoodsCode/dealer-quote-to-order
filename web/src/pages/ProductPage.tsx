import { useState } from 'react'
import { Link, useParams } from 'react-router'
import {
  describeProblem,
  useAddCartLineMutation,
  useGetProductQuery,
  useGetRealTimeInventoryQuery,
  useGetRealTimePricingQuery,
  type Product,
} from '../api/storefrontApi'
import type { DemoClass } from '../app/demoClass'
import { ErpTag } from '../components/ErpTag'
import { PriceProvenance } from '../components/PriceProvenance'
import shared from '../components/Shared.module.css'
import { formatDateTime, formatMoney } from '../lib/format'
import { useBuyer } from '../lib/useBuyer'
import { useDebounced } from '../lib/useDebounced'
import styles from './ProductPage.module.css'

export const demoClass: DemoClass = 'real'

function Availability({ productId }: { productId: string }) {
  const { data, isLoading, isError } = useGetRealTimeInventoryQuery([productId])
  const result = data?.results.find((r) => r.productId === productId)
  return (
    <section aria-labelledby="availability-heading">
      <h2 id="availability-heading">Availability</h2>
      {isLoading && <p>Loading availability…</p>}
      {isError && <p>Availability is unavailable right now.</p>}
      {result && (
        <>
          <table className={shared.table}>
            <thead>
              <tr>
                <th scope="col">Warehouse</th>
                <th scope="col" className={shared.num}>
                  Available
                </th>
              </tr>
            </thead>
            <tbody>
              {result.warehouses.map((w) => (
                <tr key={w.warehouseId}>
                  <td>{w.name}</td>
                  <td className={shared.num}>
                    {w.available === 0 ? 'Out of stock' : `${w.available} ${w.uom}`}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          <p className={shared.muted}>
            As of {formatDateTime(result.asOf)} <ErpTag />
          </p>
        </>
      )}
    </section>
  )
}

function Pricing({ product, uom, qty }: { product: Product; uom: string; qty: number }) {
  const { data, isLoading, isError, error } = useGetRealTimePricingQuery({
    lines: [{ productId: product.id, uom: uom as Product['baseUom'], qty }],
  })
  const result = data?.results[0]
  return (
    <section aria-labelledby="price-heading">
      <h2 id="price-heading">Price</h2>
      {isLoading && <p>Loading price…</p>}
      {isError && <p role="alert">Price unavailable. {describeProblem(error)}</p>}
      {result && (
        <>
          <p className={styles.price}>
            {result.listPrice !== undefined && result.listPrice > result.unitPrice && (
              <span className={shared.struck} aria-label="List price">
                {formatMoney(result.listPrice, result.currency)}
              </span>
            )}{' '}
            <span>
              {formatMoney(result.unitPrice, result.currency)} per {result.uom}
            </span>
          </p>
          <p>
            Extended price for {result.qty}: {formatMoney(result.extendedPrice, result.currency)}
          </p>
          {result.breaks && result.breaks.length > 0 && (
            <table className={shared.table}>
              <caption>Quantity breaks</caption>
              <thead>
                <tr>
                  <th scope="col">Minimum quantity</th>
                  <th scope="col" className={shared.num}>
                    Unit price
                  </th>
                </tr>
              </thead>
              <tbody>
                {result.breaks.map((b) => (
                  <tr key={b.minQty}>
                    <td>{b.minQty}</td>
                    <td className={shared.num}>{formatMoney(b.unitPrice, result.currency)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          <p className={shared.muted}>
            <PriceProvenance source={result.source} asOf={result.asOf} />
          </p>
        </>
      )}
    </section>
  )
}

function ProductDetails({ product }: { product: Product }) {
  const { signedIn, isLoading: sessionLoading } = useBuyer()
  const [uom, setUom] = useState(product.baseUom)
  const [qtyText, setQtyText] = useState('1')
  const qtyNumber = Number(qtyText)
  const qtyValid = Number.isInteger(qtyNumber) && qtyNumber >= 1 && qtyNumber <= 9999
  const debouncedQty = useDebounced(qtyValid ? qtyNumber : 1, 250)
  const [addToCart, { isLoading: adding, isSuccess: added, error: addError, reset: resetAdd }] =
    useAddCartLineMutation()

  return (
    <>
      <h1>{product.name}</h1>
      <p className={shared.muted}>{product.id}</p>
      <p>{product.description}</p>
      <dl className={styles.attributes}>
        {Object.entries(product.attributes).map(([key, value]) => (
          <div key={key}>
            <dt>{key}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
      <div className={shared.row}>
        <label>
          Unit{' '}
          <select
            value={uom}
            onChange={(e) => {
              resetAdd()
              setUom(e.target.value as Product['baseUom'])
            }}
          >
            {product.units.map((u) => (
              <option key={u.uom} value={u.uom}>
                {u.label}
              </option>
            ))}
          </select>
        </label>
        <label>
          Quantity{' '}
          <input
            type="number"
            min={1}
            max={9999}
            step={1}
            value={qtyText}
            aria-invalid={!qtyValid}
            onChange={(e) => {
              resetAdd()
              setQtyText(e.target.value)
            }}
          />
        </label>
      </div>
      {!qtyValid && <p role="alert">Enter a whole quantity from 1 to 9999.</p>}
      <Availability productId={product.id} />
      {signedIn && qtyValid && <Pricing product={product} uom={uom} qty={debouncedQty} />}
      {!signedIn && !sessionLoading && (
        <p>
          <Link to="/sign-in">Sign in to see prices</Link> and add this product to your cart.
        </p>
      )}
      {signedIn &&
        (product.isConfigurable && product.configuratorModel ? (
          <p>
            <Link className={shared.linkButton} to={`/configure/${product.configuratorModel}`}>
              Configure
            </Link>
          </p>
        ) : (
          <p>
            <button
              type="button"
              className={shared.primary}
              disabled={!qtyValid || adding || debouncedQty !== qtyNumber}
              onClick={() => void addToCart({ productId: product.id, uom, qty: qtyNumber })}
            >
              Add to cart
            </button>
          </p>
        ))}
      {addError && <p role="alert">{describeProblem(addError)}</p>}
      {added && (
        <p role="status">
          Added to your cart. <Link to="/cart">Go to cart</Link>
        </p>
      )}
    </>
  )
}

export function ProductPage() {
  const { id = '' } = useParams()
  const { data, isLoading, error } = useGetProductQuery(id)
  return (
    <>
      <p>
        <Link to="/products">Back to products</Link>
      </p>
      {isLoading && <p>Loading product…</p>}
      {error && <p role="alert">{describeProblem(error)}</p>}
      {data && <ProductDetails key={data.id} product={data} />}
    </>
  )
}
