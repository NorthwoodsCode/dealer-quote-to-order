import type { EdiLineStatus } from '../api/storefrontApi'

const ACK_CODES: Record<EdiLineStatus, string> = {
  accepted: 'IA',
  'price-changed': 'IP',
  'quantity-changed': 'IQ',
  rejected: 'IR',
}

/** The ACK01 code the 855 carries for a mapped line status. */
export function ackCode(status: EdiLineStatus): string {
  return ACK_CODES[status]
}

/** A variance percentage with its sign and two decimals: `+6.39%`. */
export function formatPercent(value: number): string {
  const text = `${value.toFixed(2)}%`
  return value > 0 ? `+${text}` : text
}
