import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import {
  useGetRealTimePricingQuery,
  useListProductsQuery,
  type PriceResult,
  type Product,
  type ProductCategory,
} from '../api/storefrontApi'
import { ErrorPanel } from '../components/ErrorPanel'
import type { DemoClass } from '../app/demoClass'
import { CategoryGlyph } from '../components/CategoryGlyph'
import shared from '../components/Shared.module.css'
import { Skeleton } from '../components/Skeleton'
import { formatMoney } from '../lib/format'
import { useBuyer } from '../lib/useBuyer'
import { useDebounced } from '../lib/useDebounced'
import styles from './CatalogPage.module.css'

export const demoClass: DemoClass = 'real'

const PAGE_SIZE = 12

const categories: { value: ProductCategory | ''; label: string }[] = [
  { value: '', label: 'All' },
  { value: 'entryDoors', label: 'Entry doors' },
  { value: 'siding', label: 'Siding' },
  { value: 'trim', label: 'Trim' },
  { value: 'accessories', label: 'Accessories' },
]

const categoryLabels = Object.fromEntries(categories.map((c) => [c.value, c.label]))

function parseCategory(value: string | null): ProductCategory | undefined {
  return categories.some((c) => c.value && c.value === value)
    ? (value as ProductCategory)
    : undefined
}

function ProductCard({
  product,
  price,
  signedIn,
  pricingFailed,
}: {
  product: Product
  price: PriceResult | undefined
  signedIn: boolean
  pricingFailed: boolean
}) {
  let priceLine
  if (!signedIn) {
    priceLine = (
      <p>
        <Link to="/sign-in">Sign in to see prices</Link>
      </p>
    )
  } else if (price) {
    priceLine = (
      <p className={styles.price}>
        from {formatMoney(price.unitPrice, price.currency)} per {price.uom}
      </p>
    )
  } else if (pricingFailed) {
    priceLine = <p className={shared.muted}>Price unavailable</p>
  } else {
    priceLine = <p className={shared.muted}>Loading price…</p>
  }
  return (
    <li className={styles.product}>
      <h2>{product.name}</h2>
      <p className={`${shared.muted} ${styles.categoryLine}`}>
        <CategoryGlyph category={product.category} />
        <span>
          {product.id} · {categoryLabels[product.category] ?? product.category}
        </span>
      </p>
      <dl className={styles.attributes}>
        {Object.entries(product.attributes).map(([key, value]) => (
          <div key={key}>
            <dt>{key}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
      <p className={shared.muted}>Units: {product.units.map((u) => u.label).join(', ')}</p>
      {priceLine}
      {product.isConfigurable && product.configuratorModel ? (
        <Link className={shared.linkButton} to={`/configure/${product.configuratorModel}`}>
          Configure
        </Link>
      ) : (
        <Link className={shared.linkButton} to={`/products/${product.id}`}>
          View product
        </Link>
      )}
    </li>
  )
}

export function CatalogPage() {
  const [params, setParams] = useSearchParams()
  const q = params.get('q') ?? ''
  const category = parseCategory(params.get('category'))
  const page = Math.max(1, Number(params.get('page')) || 1)

  const [text, setText] = useState(q)
  const debouncedText = useDebounced(text, 250)
  // setParams changes identity on every URL change, so the effect below runs again when "Clear
  // filters" empties q while the old text is still waiting out the delay. Remembering the last
  // text that was written keeps that run from putting the old text back.
  const applied = useRef(debouncedText)
  useEffect(() => {
    if (debouncedText === applied.current) return
    applied.current = debouncedText
    setParams(
      (current) => {
        const next = new URLSearchParams(current)
        if (debouncedText) next.set('q', debouncedText)
        else next.delete('q')
        next.delete('page')
        return next
      },
      { replace: true },
    )
  }, [debouncedText, setParams])

  function update(changes: Record<string, string | undefined>) {
    setParams((current) => {
      const next = new URLSearchParams(current)
      for (const [key, value] of Object.entries(changes)) {
        if (value) next.set(key, value)
        else next.delete(key)
      }
      return next
    })
  }

  const { signedIn } = useBuyer()
  const { data, isLoading, error } = useListProductsQuery({
    q,
    category,
    page,
    pageSize: PAGE_SIZE,
  })
  const lines = useMemo(
    () => (data?.items ?? []).map((p) => ({ productId: p.id, uom: p.baseUom, qty: 1 })),
    [data],
  )
  const { data: pricing, isError: pricingFailed } = useGetRealTimePricingQuery(
    { lines },
    { skip: !signedIn || lines.length === 0 },
  )
  const prices = new Map(pricing?.results.map((r) => [r.productId, r]))
  const filtered = Boolean(q || text || category)

  function clearFilters() {
    setText('')
    setParams(
      (current) => {
        const next = new URLSearchParams(current)
        for (const key of ['q', 'category', 'page']) next.delete(key)
        return next
      },
      { replace: true },
    )
  }

  const pageCount = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1

  return (
    <>
      <h1>Products</h1>
      <div className={shared.row}>
        <label>
          Search products{' '}
          <input type="search" value={text} onChange={(e) => setText(e.target.value)} />
        </label>
        <div role="group" aria-label="Category" className={styles.chips}>
          {categories.map((c) => (
            <button
              key={c.label}
              type="button"
              className={styles.chip}
              aria-pressed={(category ?? '') === c.value}
              onClick={() => update({ category: c.value || undefined, page: undefined })}
            >
              {c.label}
            </button>
          ))}
        </div>
      </div>
      <div className={shared.row}>
        {data && (
          <p role="status" className={styles.count}>
            {data.total === 1 ? '1 product' : `${data.total} products`}
          </p>
        )}
        {filtered && (
          <button type="button" className={styles.clear} onClick={clearFilters}>
            Clear filters
          </button>
        )}
      </div>
      {error && <ErrorPanel error={error} />}
      {data && data.items.length === 0 && (
        <p className={styles.empty}>No products match. Clear filters or try another word.</p>
      )}
      <div aria-busy={isLoading}>
        {isLoading && (
          <ul className={styles.grid}>
            {Array.from({ length: 6 }, (_, index) => (
              <li key={index} className={styles.product}>
                <Skeleton height="1.4rem" width="70%" />
                <Skeleton height="2.5rem" width="100%" />
                <Skeleton height="1rem" width="50%" />
                <Skeleton height="2.75rem" width="40%" />
              </li>
            ))}
          </ul>
        )}
        {data && (
          <ul className={styles.grid}>
            {data.items.map((product) => (
              <ProductCard
                key={product.id}
                product={product}
                price={prices.get(product.id)}
                signedIn={signedIn}
                pricingFailed={pricingFailed}
              />
            ))}
          </ul>
        )}
      </div>
      {data && data.total > 0 && (
        <nav aria-label="Pages" className={shared.row}>
          <button
            type="button"
            disabled={page <= 1}
            onClick={() => update({ page: String(page - 1) })}
          >
            Previous
          </button>
          <span>
            Page {data.page} of {pageCount}
          </span>
          <button
            type="button"
            disabled={page >= pageCount}
            onClick={() => update({ page: String(page + 1) })}
          >
            Next
          </button>
        </nav>
      )}
    </>
  )
}
