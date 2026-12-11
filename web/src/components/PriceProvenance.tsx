import type { PriceResult } from '../api/storefrontApi'
import { formatDateTime } from '../lib/format'
import { ErpTag } from './ErpTag'

function clock(iso: string): string {
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return iso
  const pad = (value: number) => String(value).padStart(2, '0')
  return `${pad(date.getHours())}:${pad(date.getMinutes())}`
}

/** Where a price came from and how old it is, in the wording the buyer sees. */
function describeProvenance(source: PriceResult['source'], asOf: string): string {
  switch (source) {
    case 'stale':
      return `Price as of ${clock(asOf)}, confirmed at checkout.`
    case 'cache':
      return `Price as of ${clock(asOf)} (cached)`
    case 'live':
      return `Live price as of ${clock(asOf)}`
    case 'simulated':
      return `As of ${formatDateTime(asOf)} (simulated)`
  }
}

/** Label for a price: its source and time, with the ERP tag beside it unless the price is simulated. */
export function PriceProvenance({ source, asOf }: { source: PriceResult['source']; asOf: string }) {
  return (
    <>
      {describeProvenance(source, asOf)} {source !== 'simulated' && <ErpTag />}
    </>
  )
}
