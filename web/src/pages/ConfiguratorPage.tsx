import { useLayoutEffect, useMemo, useRef, useState, type RefObject } from 'react'
import { Link, useParams } from 'react-router'
import {
  useAddCartLineMutation,
  useGetConfiguratorSchemaQuery,
  useValidateConfigurationQuery,
  type ConfigurationResult,
  type ConfiguratorSchema,
  type OptionDefinition,
  type Violation,
} from '../api/storefrontApi'
import { ErrorPanel } from '../components/ErrorPanel'
import type { DemoClass } from '../app/demoClass'
import { DoorPreview } from '../components/DoorPreview'
import { ExplodedBom } from '../components/ExplodedBom'
import { NeedBy } from '../components/NeedBy'
import { PriceProvenance } from '../components/PriceProvenance'
import shared from '../components/Shared.module.css'
import { formatMoney } from '../lib/format'
import { useBuyer } from '../lib/useBuyer'
import { useDebounced } from '../lib/useDebounced'
import styles from './ConfiguratorPage.module.css'

export const demoClass: DemoClass = 'real'

const DERIVED_ROWS: { key: string; label: string; format?: (value: string) => string }[] = [
  { key: 'unitLabel', label: 'Unit' },
  { key: 'unitWidthIn', label: 'Unit width', format: (v) => `${v} in` },
  { key: 'unitHeightIn', label: 'Unit height', format: (v) => `${v} in` },
  { key: 'roughOpeningWidthIn', label: 'Rough opening width', format: (v) => `${v} in` },
  { key: 'roughOpeningHeightIn', label: 'Rough opening height', format: (v) => `${v} in` },
  { key: 'slabSku', label: 'Slab SKU' },
]

function OptionControl({
  option,
  value,
  invalid,
  onChange,
}: {
  option: OptionDefinition
  value: string
  invalid: boolean
  onChange: (value: string) => void
}) {
  const className = invalid ? `${styles.option} ${styles.invalid}` : styles.option
  const id = `option-${option.id}`
  if (option.values.length > 3) {
    return (
      <div className={className}>
        <label htmlFor={id}>{option.label}</label>{' '}
        <select
          id={id}
          value={value}
          aria-invalid={invalid}
          onChange={(e) => onChange(e.target.value)}
        >
          {option.values.map((v) => (
            <option key={v.value} value={v.value}>
              {v.label}
            </option>
          ))}
        </select>
      </div>
    )
  }
  return (
    <fieldset id={id} className={className} role="radiogroup" aria-invalid={invalid}>
      <legend>{option.label}</legend>
      {option.values.map((v) => (
        <label key={v.value} className={styles.radio}>
          <input
            type="radio"
            name={option.id}
            value={v.value}
            checked={value === v.value}
            onChange={() => onChange(v.value)}
          />{' '}
          {v.label}
        </label>
      ))}
    </fieldset>
  )
}

/** Moves focus to the control of an option: the select itself or the checked radio. */
function focusOption(optionId: string) {
  const element = document.getElementById(`option-${optionId}`)
  const target =
    element instanceof HTMLFieldSetElement
      ? (element.querySelector<HTMLInputElement>('input:checked') ??
        element.querySelector<HTMLInputElement>('input'))
      : element
  target?.focus()
}

function shortText(message: string): string {
  const trimmed = message.replace(/\.$/, '')
  return trimmed.length > 60 ? `${trimmed.slice(0, 57)}...` : trimmed
}

function Violations({ violations }: { violations: Violation[] }) {
  return (
    <ul role="alert" className={styles.violations} data-tour="violations">
      {violations.map((v) => (
        <li key={v.ruleId} className={styles.violation}>
          <span>{v.message}</span>
          {v.optionIds.length > 0 && (
            <button
              type="button"
              className={styles.fix}
              aria-label={`Fix: ${shortText(v.message)}`}
              onClick={() => focusOption(v.optionIds[0])}
            >
              Fix
            </button>
          )}
        </li>
      ))}
    </ul>
  )
}

function Details({
  result,
  onActiveSku,
}: {
  result: ConfigurationResult
  onActiveSku: (sku: string | null) => void
}) {
  const price = result.price
  return (
    <>
      <details open className={styles.details}>
        <summary className={styles.summaryToggle}>
          <h2 id="derived-heading">Sizes</h2>
        </summary>
        <table className={shared.table} aria-labelledby="derived-heading">
          <tbody>
            {DERIVED_ROWS.filter((row) => result.derived[row.key] !== undefined).map((row) => (
              <tr key={row.key}>
                <th scope="row">{row.label}</th>
                <td>
                  {row.format ? row.format(result.derived[row.key]) : result.derived[row.key]}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </details>
      <details open className={styles.details}>
        <summary className={styles.summaryToggle}>
          <h2 id="bom-heading">Bill of materials</h2>
        </summary>
        <table className={shared.table} aria-labelledby="bom-heading">
          <thead>
            <tr>
              <th scope="col">SKU</th>
              <th scope="col">Description</th>
              <th scope="col" className={shared.num}>
                Qty
              </th>
            </tr>
          </thead>
          <tbody>
            {result.bom.map((line) => (
              <tr
                key={line.sku}
                onMouseEnter={() => onActiveSku(line.sku)}
                onMouseLeave={() => onActiveSku(null)}
              >
                <td>
                  <button
                    type="button"
                    className={styles.skuButton}
                    onFocus={() => onActiveSku(line.sku)}
                    onBlur={() => onActiveSku(null)}
                  >
                    {line.sku}
                  </button>
                </td>
                <td>{line.description}</td>
                <td className={shared.num}>{line.qty}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </details>
      {price && (
        <section aria-labelledby="price-heading">
          <h2 id="price-heading">Price</h2>
          <p className={shared.muted}>
            <PriceProvenance source={price.source} asOf={price.asOf} />
          </p>
          <table className={shared.table}>
            <tbody>
              <tr>
                <th scope="row">Base list price</th>
                <td className={shared.num}>{formatMoney(price.base, price.currency)}</td>
              </tr>
              <tr>
                <th scope="row">Contract adjustment</th>
                <td className={shared.num}>
                  {formatMoney(price.contractAdjustment, price.currency)}
                </td>
              </tr>
              {price.adders.map((adder) => (
                <tr key={adder.ruleId}>
                  <th scope="row">{adder.label}</th>
                  <td className={shared.num}>{formatMoney(adder.amount, price.currency)}</td>
                </tr>
              ))}
              <tr>
                <th scope="row">Total</th>
                <td className={shared.num}>
                  <strong>{formatMoney(price.total, price.currency)}</strong>
                </td>
              </tr>
            </tbody>
          </table>
        </section>
      )}
    </>
  )
}

/**
 * Keeps the page clear of the summary bar on narrow screens: the bar's height becomes bottom
 * padding on the layout and scroll padding on the viewport, so a focused control scrolls into
 * view above the bar instead of under it.
 */
function useSummaryBarInset(bar: RefObject<HTMLElement | null>) {
  useLayoutEffect(() => {
    const element = bar.current
    if (!element || typeof ResizeObserver === 'undefined' || !window.matchMedia) return
    const narrow = window.matchMedia('(max-width: 768px)')
    const root = document.documentElement
    function apply() {
      const height = narrow.matches && element ? element.offsetHeight : 0
      if (height > 0) root.style.setProperty('--summary-bar-height', `${height}px`)
      else root.style.removeProperty('--summary-bar-height')
      // The guided tour's sheet adds its own inset while it is open (index.css).
      root.style.scrollPaddingBottom =
        height > 0 ? `calc(${height + 16}px + var(--tour-inset-bottom, 0px))` : ''
    }
    const observer = new ResizeObserver(apply)
    observer.observe(element)
    narrow.addEventListener('change', apply)
    apply()
    return () => {
      observer.disconnect()
      narrow.removeEventListener('change', apply)
      root.style.removeProperty('--summary-bar-height')
      root.style.scrollPaddingBottom = ''
    }
  }, [bar])
}

function Configurator({ schema }: { schema: ConfiguratorSchema }) {
  const { signedIn, isLoading: sessionLoading } = useBuyer()
  const defaults = useMemo(
    () => Object.fromEntries(schema.options.map((o) => [o.id, o.defaultValue])),
    [schema],
  )
  const [overrides, setOverrides] = useState<Record<string, string>>({})
  const selections = useMemo(() => ({ ...defaults, ...overrides }), [defaults, overrides])
  const debounced = useDebounced(selections, 250)
  const { data, error, isFetching } = useValidateConfigurationQuery({
    model: schema.model,
    selections: debounced,
  })
  const [qtyText, setQtyText] = useState('1')
  const qty = Number(qtyText)
  const qtyValid = Number.isInteger(qty) && qty >= 1 && qty <= 9999
  const [addToCart, { isLoading: adding, isSuccess: added, error: addError, reset: resetAdd }] =
    useAddCartLineMutation()
  const [activeSku, setActiveSku] = useState<string | null>(null)
  const summaryRef = useRef<HTMLElement>(null)
  useSummaryBarInset(summaryRef)

  const invalidOptions = new Set(data?.violations.flatMap((v) => v.optionIds))
  const settled = debounced === selections && !isFetching
  let blocker: string | undefined
  if (!signedIn) blocker = sessionLoading ? 'Checking your session.' : 'Sign in to add to cart.'
  else if (!qtyValid) blocker = 'Enter a whole quantity from 1 to 9999.'
  else if (!data || !settled) blocker = 'Checking your selections.'
  else if (!data.valid) blocker = 'Fix the problems listed above first.'

  return (
    <div className={styles.layout}>
      <div className={styles.main}>
        {error && <ErrorPanel error={error} />}
        {data && data.violations.length > 0 && <Violations violations={data.violations} />}
        <div className={styles.options} data-tour="options">
          {schema.options.map((option) => (
            <OptionControl
              key={option.id}
              option={option}
              value={selections[option.id]}
              invalid={invalidOptions.has(option.id)}
              onChange={(value) => {
                resetAdd()
                setOverrides((current) => ({ ...current, [option.id]: value }))
              }}
            />
          ))}
        </div>
        {data && <Details result={data} onActiveSku={setActiveSku} />}
        {data && <ExplodedBom bom={data.bom} activeSku={activeSku} />}
      </div>
      <div className={styles.side}>
        <DoorPreview selections={selections} />
        <section
          ref={summaryRef}
          className={styles.summary}
          aria-label="Order summary"
          data-tour="summary"
        >
          {data?.price && (
            <p className={styles.total} data-testid="summary-total">
              {`Total ${formatMoney(data.price.total, data.price.currency)}`}
            </p>
          )}
          {data && (
            <p className={styles.lead}>
              Lead time: <strong>{data.leadTimeDays} days</strong>
            </p>
          )}
          {data && <NeedBy leadTimeDays={data.leadTimeDays} id="configurator-need-by" />}
          <div className={shared.row}>
            <label>
              Quantity{' '}
              <input
                type="number"
                min={1}
                max={9999}
                value={qtyText}
                onChange={(e) => {
                  resetAdd()
                  setQtyText(e.target.value)
                }}
              />
            </label>
            <button
              type="button"
              className={shared.primary}
              disabled={blocker !== undefined || adding}
              onClick={() =>
                void addToCart({
                  productId: schema.baseProductId,
                  uom: 'EA',
                  qty,
                  configuration: { model: schema.model, selections },
                })
              }
            >
              Add to cart
            </button>
          </div>
          {blocker && (
            <p className={shared.muted}>
              {blocker} {!signedIn && !sessionLoading && <Link to="/sign-in">Sign in</Link>}
            </p>
          )}
          {addError && <ErrorPanel error={addError} />}
          {added && (
            <p role="status">
              Added to your cart. <Link to="/cart">Go to cart</Link>
            </p>
          )}
        </section>
      </div>
    </div>
  )
}

export function ConfiguratorPage() {
  const { model = '' } = useParams()
  const { data, isLoading, error } = useGetConfiguratorSchemaQuery(model)
  return (
    <>
      <h1>{data ? `Configure: ${data.name}` : 'Configure a door'}</h1>
      {isLoading && <p>Loading options…</p>}
      {error && <ErrorPanel error={error} />}
      {data && <Configurator key={data.model} schema={data} />}
    </>
  )
}
