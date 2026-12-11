import { useMemo, useState } from 'react'
import { Link, useParams } from 'react-router'
import {
  describeProblem,
  useAddCartLineMutation,
  useGetConfiguratorSchemaQuery,
  useValidateConfigurationQuery,
  type ConfigurationResult,
  type ConfiguratorSchema,
  type OptionDefinition,
} from '../api/storefrontApi'
import type { DemoClass } from '../app/demoClass'
import { DoorPreview } from '../components/DoorPreview'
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
  if (option.values.length > 3) {
    const id = `option-${option.id}`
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
    <fieldset className={className} role="radiogroup" aria-invalid={invalid}>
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

function Results({ result }: { result: ConfigurationResult }) {
  const price = result.price
  return (
    <>
      {result.violations.length > 0 && (
        <ul role="alert" className={styles.violations}>
          {result.violations.map((v) => (
            <li key={v.ruleId}>{v.message}</li>
          ))}
        </ul>
      )}
      <section aria-labelledby="derived-heading">
        <h2 id="derived-heading">Sizes</h2>
        <table className={shared.table}>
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
      </section>
      <section aria-labelledby="bom-heading">
        <h2 id="bom-heading">Bill of materials</h2>
        <table className={shared.table}>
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
              <tr key={line.sku}>
                <td>{line.sku}</td>
                <td>{line.description}</td>
                <td className={shared.num}>{line.qty}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>
      <p>
        Lead time: <strong>{result.leadTimeDays} days</strong>
      </p>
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

  const invalidOptions = new Set(data?.violations.flatMap((v) => v.optionIds))
  const settled = debounced === selections && !isFetching
  let blocker: string | undefined
  if (!signedIn) blocker = sessionLoading ? 'Checking your session.' : 'Sign in to add to cart.'
  else if (!qtyValid) blocker = 'Enter a whole quantity from 1 to 9999.'
  else if (!data || !settled) blocker = 'Checking your selections.'
  else if (!data.valid) blocker = 'Fix the problems listed above first.'

  return (
    <div className={styles.layout}>
      <div className={styles.options}>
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
      <div className={styles.results}>
        <DoorPreview selections={selections} />
        {error && <p role="alert">{describeProblem(error)}</p>}
        {data && <Results result={data} />}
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
        {addError && <p role="alert">{describeProblem(addError)}</p>}
        {added && (
          <p role="status">
            Added to your cart. <Link to="/cart">Go to cart</Link>
          </p>
        )}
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
      {error && <p role="alert">{describeProblem(error)}</p>}
      {data && <Configurator key={data.model} schema={data} />}
    </>
  )
}
